using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.Interface;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;
using static KUtilitiesCore.GitHubUpdaterTests.TestDoubles.GitHubJson;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    public sealed class GitHubUpdateManagerDownloadTests
    {
        private const string InstallerUrl = "https://api.github.com/repos/o/r/releases/assets/1";
        private const string SumsUrl = "https://api.github.com/repos/o/r/releases/assets/2";
        private static readonly byte[] Installer = Encoding.UTF8.GetBytes("contenido-del-instalador-msi");
        private static readonly string InstallerHash = Convert.ToHexString(SHA256.HashData(Installer)).ToLowerInvariant();

        private static GitHubRelease CreateRelease(bool withSums = true, bool sumsFirst = false)
        {
            var setup = new GitHubAsset { Id = 1, Name = "Setup.msi", Url = InstallerUrl };
            var sums = new GitHubAsset { Id = 2, Name = "SHA256SUMS.txt", Url = SumsUrl };
            var assets = new List<GitHubAsset>();
            if (withSums && sumsFirst) assets.Add(sums);
            assets.Add(setup);
            if (withSums && !sumsFirst) assets.Add(sums);
            return new GitHubRelease { TagName = "v2.0.0", Assets = assets };
        }

        private static FakeHttpMessageHandler Handler(string? sumsContent)
        {
            var handler = new FakeHttpMessageHandler().When(InstallerUrl, _ => FakeHttpMessageHandler.RespondBytes(Installer));
            if (sumsContent != null)
                handler.When(SumsUrl, _ => FakeHttpMessageHandler.Respond(HttpStatusCode.OK, sumsContent, "text/plain"));
            return handler;
        }

        private static GitHubUpdateManager Manager(FakeHttpMessageHandler handler, bool requireChecksum = true, string pattern = "*.msi", IGitHubTokenProvider? p = null)
            => ManagerFactory.Create(handler, ManagerFactory.CreateInfo("1.0.0", pattern: pattern), new GitHubUpdateOptions { RequireChecksum = requireChecksum }, p);

        // ---------- Integridad ----------

        [TestMethod]
        public async Task CorrectChecksum_KeepsFileAndReturnsAsset_AndReadsSumsBeforeInstaller()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("Setup.msi").EnsureDirectory();
            var handler = Handler($"{InstallerHash}  Setup.msi\n");

            var asset = await Manager(handler).DownloadReleaseAssetAsync(CreateRelease(), path);

            Assert.AreEqual("Setup.msi", asset.Name);
            CollectionAssert.AreEqual(Installer, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(new[] { SumsUrl, InstallerUrl }, handler.Requests.Select(r => r.Uri.AbsoluteUri).ToArray());
        }

        [TestMethod]
        public async Task ChecksumComparison_IgnoresCase()
        {
            using var dir = new TempDirectory();
            var handler = Handler($"{InstallerHash.ToUpperInvariant()} *Setup.msi\n");

            await Manager(handler).DownloadReleaseAssetAsync(CreateRelease(), dir.Combine("Setup.msi").EnsureDirectory());
        }

        [TestMethod]
        public async Task WrongChecksum_DeletesFile_EmitsFailed_AndThrowsIntegrityFailureWithBothHashes()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("Setup.msi").EnsureDirectory();
            string wrong = new('0', 64);
            var manager = Manager(Handler($"{wrong}  Setup.msi\n"));
            var events = new ConcurrentQueue<DownloadProgressEventArgs>();
            manager.DownloadProgress += (_, e) => events.Enqueue(e);

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await manager.DownloadReleaseAssetAsync(CreateRelease(), path));

            Assert.AreEqual(GitHubUpdateFailureReason.IntegrityFailure, ex.Reason);
            StringAssert.Contains(ex.Message, "Setup.msi");
            StringAssert.Contains(ex.Message, wrong);
            StringAssert.Contains(ex.Message, InstallerHash);
            Assert.IsFalse(File.Exists(path));
            Assert.AreEqual(DownloadStatus.Failed, events.Last().Status);
            Assert.AreSame(ex, events.Last().Exception);
        }

        [TestMethod]
        public async Task MissingSumsAsset_IsIntegrityFailureWithoutRequestingInstaller()
        {
            using var dir = new TempDirectory();
            var handler = Handler(null);

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await Manager(handler).DownloadReleaseAssetAsync(CreateRelease(withSums: false), dir.Combine("Setup.msi").EnsureDirectory()));

            Assert.AreEqual(GitHubUpdateFailureReason.IntegrityFailure, ex.Reason);
            StringAssert.Contains(ex.Message, "SHA256SUMS.txt");
            Assert.IsEmpty(handler.Requests);
        }

        [TestMethod]
        public async Task AssetNotListedInSums_IsIntegrityFailureWithoutRequestingInstaller()
        {
            using var dir = new TempDirectory();
            var handler = Handler($"{InstallerHash}  Otro.msi\n");

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await Manager(handler).DownloadReleaseAssetAsync(CreateRelease(), dir.Combine("Setup.msi").EnsureDirectory()));

            Assert.AreEqual(GitHubUpdateFailureReason.IntegrityFailure, ex.Reason);
            StringAssert.Contains(ex.Message, "no está listado");
            Assert.HasCount(1, handler.Requests);
            Assert.AreEqual(SumsUrl, handler.Requests[0].Uri.AbsoluteUri);
        }

        [TestMethod]
        public async Task SumsLargerThan1MB_IsInvalidResponse()
        {
            using var dir = new TempDirectory();
            var handler = Handler(new string('x', 1_100_000));

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await Manager(handler).DownloadReleaseAssetAsync(CreateRelease(), dir.Combine("Setup.msi").EnsureDirectory()));

            Assert.AreEqual(GitHubUpdateFailureReason.InvalidResponse, ex.Reason);
        }

        [TestMethod]
        public async Task ChecksumNotRequired_DoesNotRequestSums()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("Setup.msi").EnsureDirectory();
            var handler = Handler(null);

            await Manager(handler, requireChecksum: false).DownloadReleaseAssetAsync(CreateRelease(withSums: false), path);

            Assert.AreEqual(InstallerUrl, handler.Requests.Single().Uri.AbsoluteUri);
            CollectionAssert.AreEqual(Installer, File.ReadAllBytes(path));
        }

        [TestMethod]
        public async Task WildcardPattern_NeverPicksSumsFileAsInstaller()
        {
            using var dir = new TempDirectory();
            var handler = Handler($"{InstallerHash}  Setup.msi\n");

            var asset = await Manager(handler, pattern: "*").DownloadReleaseAssetAsync(CreateRelease(sumsFirst: true), dir.Combine("Setup.msi").EnsureDirectory());

            Assert.AreEqual("Setup.msi", asset.Name);
        }

        [TestMethod]
        public async Task ProviderIsAskedOncePerOperation_SumsAndInstallerAreTwoOperations()
        {
            using var dir = new TempDirectory();
            var provider = new CountingTokenProvider("tok");

            await Manager(Handler($"{InstallerHash}  Setup.msi\n"), p: provider).DownloadReleaseAssetAsync(CreateRelease(), dir.Combine("Setup.msi").EnsureDirectory());

            Assert.AreEqual(2, provider.Calls);
        }

        // ---------- Selección y argumentos ----------

        [TestMethod]
        public async Task NoMatchingAsset_IsInvalidConfigurationWithPattern()
        {
            using var dir = new TempDirectory();

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await Manager(Handler(null), pattern: "*.exe").DownloadReleaseAssetAsync(CreateRelease(), dir.Combine("x").EnsureDirectory()));

            Assert.AreEqual(GitHubUpdateFailureReason.InvalidConfiguration, ex.Reason);
            StringAssert.Contains(ex.Message, "*.exe");
        }

        [TestMethod]
        public async Task ReleaseWithoutAssets_IsInvalidConfiguration()
        {
            using var dir = new TempDirectory();

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await Manager(Handler(null)).DownloadReleaseAssetAsync(new GitHubRelease { TagName = "v2.0.0" }, dir.Combine("x").EnsureDirectory()));

            Assert.AreEqual(GitHubUpdateFailureReason.InvalidConfiguration, ex.Reason);
        }

        [TestMethod]
        public async Task InvalidArguments_Throw()
        {
            var manager = Manager(Handler(null));

            await Assert.ThrowsAsync<ArgumentNullException>(async () => await manager.DownloadReleaseAssetAsync(null!, "x"));
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await manager.DownloadReleaseAssetAsync(CreateRelease(), null!));
            await Assert.ThrowsAsync<ArgumentException>(async () => await manager.DownloadReleaseAssetAsync(CreateRelease(), ""));
        }

        [TestMethod]
        public async Task Canceled_ThrowsOperationCanceled()
        {
            using var dir = new TempDirectory();
            using var cts = new CancellationTokenSource();
            await cts.CancelAsync();

            await Assert.ThrowsAsync<OperationCanceledException>(
                async () => await Manager(Handler($"{InstallerHash}  Setup.msi\n"))
                    .DownloadReleaseAssetAsync(CreateRelease(), dir.Combine("Setup.msi").EnsureDirectory(), cts.Token));
        }
    }
}
