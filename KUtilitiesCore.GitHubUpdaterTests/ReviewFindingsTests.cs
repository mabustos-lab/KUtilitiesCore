using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;
using static KUtilitiesCore.GitHubUpdaterTests.TestDoubles.GitHubJson;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    /// <summary>Pruebas de los hallazgos de la revisión adversarial (M1, m1, m2, m5 y m7).</summary>
    [TestClass]
    public sealed class ReviewFindingsTests
    {
        private const string InstallerUrl = "https://api.github.com/repos/o/r/releases/assets/1";
        private const string SumsUrl = "https://api.github.com/repos/o/r/releases/assets/2";
        private static readonly byte[] Installer = Encoding.UTF8.GetBytes("instalador-verificable");
        private static readonly string InstallerHash = Convert.ToHexString(SHA256.HashData(Installer)).ToLowerInvariant();

        private static GitHubRelease CreateRelease() => new()
        {
            TagName = "v2.0.0",
            Assets = new List<GitHubAsset>
            {
                new() { Id = 1, Name = "Setup.msi", Url = InstallerUrl },
                new() { Id = 2, Name = "SHA256SUMS.txt", Url = SumsUrl }
            }
        };

        private static GitHubUpdateManager CreateManager(string hash, Func<HttpRequestMessage, HttpResponseMessage>? installer = null)
        {
            var handler = new FakeHttpMessageHandler()
                .When(SumsUrl, _ => FakeHttpMessageHandler.Respond(HttpStatusCode.OK, $"{hash}  Setup.msi\n", "text/plain"))
                .When(InstallerUrl, installer ?? (_ => FakeHttpMessageHandler.RespondBytes(Installer)));
            return ManagerFactory.Create(handler, ManagerFactory.CreateInfo("1.0.0", pattern: "*.msi"),
                new GitHubUpdateOptions { RequireChecksum = true });
        }

        // ---------- M1: Downloaded significa verificado ----------

        [TestMethod]
        public async Task WrongChecksum_NeverEmitsDownloaded_AndKeepsPreviousFileUntouched()
        {
            using var dir = new TempDirectory();
            Directory.CreateDirectory(dir.Path);
            string destination = dir.Combine("Setup.msi");
            File.WriteAllText(destination, "instalador-anterior");
            var manager = CreateManager(new string('0', 64));
            var statuses = new ConcurrentQueue<DownloadStatus>();
            manager.DownloadProgress += (_, e) => statuses.Enqueue(e.Status);

            await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await manager.DownloadReleaseAssetAsync(CreateRelease(), destination));

            Assert.IsFalse(statuses.Contains(DownloadStatus.Downloaded), "Downloaded no debe emitirse sin verificar.");
            Assert.AreEqual(DownloadStatus.Failed, statuses.Last());
            Assert.AreEqual("instalador-anterior", File.ReadAllText(destination));
            Assert.HasCount(1, Directory.GetFiles(dir.Path));
        }

        [TestMethod]
        public async Task CorrectChecksum_WhenDownloadedArrives_DestinationIsCompleteAndNoTemporaryRemains()
        {
            using var dir = new TempDirectory();
            Directory.CreateDirectory(dir.Path);
            string destination = dir.Combine("Setup.msi");
            var manager = CreateManager(InstallerHash);
            string[]? filesAtDownloaded = null;
            bool destinationSeenWhileDownloading = false;
            var statuses = new ConcurrentQueue<DownloadStatus>();
            manager.DownloadProgress += (_, e) =>
            {
                statuses.Enqueue(e.Status);
                if (e.Status == DownloadStatus.Downloading && File.Exists(destination)) destinationSeenWhileDownloading = true;
                if (e.Status == DownloadStatus.Downloaded) filesAtDownloaded = Directory.GetFiles(dir.Path);
            };

            await manager.DownloadReleaseAssetAsync(CreateRelease(), destination);

            Assert.IsFalse(destinationSeenWhileDownloading, "El destino no debe contener un archivo sin verificar.");
            CollectionAssert.AreEqual(new[] { destination }, filesAtDownloaded);
            Assert.AreEqual(DownloadStatus.Downloaded, statuses.Last());
            CollectionAssert.AreEqual(Installer, File.ReadAllBytes(destination));
        }

        [TestMethod]
        public async Task CorrectChecksum_ReplacesPreviousInstaller()
        {
            using var dir = new TempDirectory();
            Directory.CreateDirectory(dir.Path);
            string destination = dir.Combine("Setup.msi");
            File.WriteAllText(destination, "instalador-anterior");

            await CreateManager(InstallerHash).DownloadReleaseAssetAsync(CreateRelease(), destination);

            CollectionAssert.AreEqual(Installer, File.ReadAllBytes(destination));
            Assert.HasCount(1, Directory.GetFiles(dir.Path));
        }

        [TestMethod]
        public async Task CanceledAtLastProgress_LeavesNothingBehind_AndEmitsFailed()
        {
            using var dir = new TempDirectory();
            Directory.CreateDirectory(dir.Path);
            var manager = CreateManager(InstallerHash);
            using var cts = new CancellationTokenSource();
            var statuses = new ConcurrentQueue<DownloadStatus>();
            manager.DownloadProgress += (_, e) =>
            {
                statuses.Enqueue(e.Status);
                if (e.Status == DownloadStatus.Downloading && e.Progress == 100) cts.Cancel();
            };

            await Assert.ThrowsAsync<OperationCanceledException>(
                async () => await manager.DownloadReleaseAssetAsync(CreateRelease(), dir.Combine("Setup.msi"), cts.Token));

            Assert.IsEmpty(Directory.GetFiles(dir.Path));
            Assert.AreEqual(DownloadStatus.Failed, statuses.Last());
            Assert.IsFalse(statuses.Contains(DownloadStatus.Downloaded));
        }

        [TestMethod]
        public async Task DestinationCannotBeReplaced_PropagatesFileSystemError_AndRemovesTemporary()
        {
            using var dir = new TempDirectory();
            string destination = dir.Combine("soy-una-carpeta");
            Directory.CreateDirectory(destination);
            var manager = CreateManager(InstallerHash);

            Exception? error = null;
            try { await manager.DownloadReleaseAssetAsync(CreateRelease(), destination); }
            catch (Exception ex) { error = ex; }

            Assert.IsTrue(error is IOException or UnauthorizedAccessException, $"Excepción inesperada: {error}");
            Assert.IsEmpty(Directory.GetFiles(dir.Path));
        }

        // ---------- m1: redirección automática oculta ----------

        private sealed class PassThroughHandler : DelegatingHandler
        {
            public PassThroughHandler(HttpMessageHandler inner) : base(inner) { }
        }

        [TestMethod]
        public void DelegatingHandlerChain_WithAutoRedirect_IsRejected()
        {
            var info = ManagerFactory.CreateInfo();
            var provider = new InMemoryTokenProvider("t");
            using var client = new PassThroughHandler(new PassThroughHandler(new HttpClientHandler { AllowAutoRedirect = true }));
            using var sockets = new PassThroughHandler(new SocketsHttpHandler());

            Assert.Throws<ArgumentException>(() => new GitHubUpdateService(info, provider, client));
            Assert.Throws<ArgumentException>(() => new GitHubAssetDownloader(provider, sockets));
            Assert.Throws<ArgumentException>(() => new GitHubIssueReporter(info, provider, sockets));
        }

        [TestMethod]
        public void DelegatingHandlerChain_WithoutAutoRedirect_IsAccepted()
        {
            var provider = new InMemoryTokenProvider("t");
            using var safe = new PassThroughHandler(new HttpClientHandler { AllowAutoRedirect = false });
            using var fake = new PassThroughHandler(new FakeHttpMessageHandler());

            Assert.IsNotNull(new GitHubAssetDownloader(provider, safe));
            Assert.IsNotNull(new GitHubAssetDownloader(provider, fake));
        }

        // ---------- m2: canal de texto en blanco ----------

        [TestMethod]
        [DataRow("   ")]
        [DataRow("\t")]
        public async Task BlankUpdateChannel_DoesNotFilter(string channel)
        {
            var handler = ManagerFactory.HandlerWithReleases(Release("v2.0.0"));
            var manager = ManagerFactory.Create(handler, ManagerFactory.CreateInfo("1.0.0", channel));

            var found = await manager.FindUpdateAsync();

            Assert.AreEqual("v2.0.0", found?.TagName);
        }

        // ---------- m7: token solo por https ----------

        [TestMethod]
        [DataRow("http://ghe.example.com/api/v3")]
        [DataRow("ws://ghe.example.com/api/v3")]
        public async Task GetReleasesAsync_NonHttpsApiUrl_IsInvalidConfigurationWithoutProviderNorRequest(string apiUrl)
        {
            var info = ManagerFactory.CreateInfo();
            info.GitHub.API_URL = apiUrl;
            var handler = new FakeHttpMessageHandler();
            var provider = new CountingTokenProvider("t");

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await new GitHubUpdateService(info, provider, handler).GetReleasesAsync());

            Assert.AreEqual(GitHubUpdateFailureReason.InvalidConfiguration, ex.Reason);
            StringAssert.Contains(ex.Message, "https");
            Assert.IsEmpty(handler.Requests);
            Assert.AreEqual(0, provider.Calls);
        }

        [TestMethod]
        [DataRow("http://ghe.example.com/api/v3")]
        [DataRow("ws://ghe.example.com/api/v3")]
        public async Task LegacyGetLatestRelease_NonHttpsApiUrl_SendsAnonymously(string apiUrl)
        {
            var info = ManagerFactory.CreateInfo();
            info.GitHub.API_URL = apiUrl;
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, GitHubJson.List(Release("v1.0.0")));

            var release = await new GitHubUpdateService(info, new InMemoryTokenProvider("secreto"), handler).GetLatestReleaseAsync();

            Assert.IsNotNull(release);
            Assert.IsNull(handler.Requests.Single().Authorization);
        }

        // ---------- m5: falla del proveedor al crear un issue ----------

        [TestMethod]
        public async Task CreateIssueAsync_ProviderThrows_IsTokenUnavailableWithoutRequest()
        {
            var inner = new InvalidOperationException("sin token");
            var handler = new FakeHttpMessageHandler();
            var reporter = new GitHubIssueReporter(ManagerFactory.CreateInfo(), new CountingTokenProvider(inner), handler);

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await reporter.CreateIssueAsync("t", "c"));

            Assert.AreEqual(GitHubUpdateFailureReason.TokenUnavailable, ex.Reason);
            Assert.AreSame(inner, ex.InnerException);
            Assert.IsEmpty(handler.Requests);
        }
    }
}
