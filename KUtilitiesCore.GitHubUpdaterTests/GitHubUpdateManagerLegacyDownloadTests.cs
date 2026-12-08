using System.Collections.Concurrent;
using System.Net;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.Interface;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    /// <summary>Ruta heredada <c>DownloadUpdateAsync</c>: usa la API con token, conserva su contrato de no lanzar y no verifica integridad.</summary>
    [TestClass]
    public sealed class GitHubUpdateManagerLegacyDownloadTests
    {
        private const string ApiUrl = "https://api.github.com/repos/o/r/releases/assets/1";
        private const string Browser = "https://github.com/o/r/releases/download/v2.0.0/Setup.msi";
        private const string Signed = "https://objects.githubusercontent.com/signed/abc?sig=xyz";
        private static readonly byte[] Content = System.Text.Encoding.UTF8.GetBytes("instalador");

        private static GitHubRelease Release(string? url = ApiUrl, string? browser = Browser)
            => new() { TagName = "v2.0.0", Assets = new List<GitHubAsset> { new() { Id = 1, Name = "Setup.msi", Url = url, BrowserDownloadUrl = browser } } };

        private static GitHubUpdateManager Manager(FakeHttpMessageHandler handler, IGitHubTokenProvider? provider = null, string pattern = "*.msi")
            => ManagerFactory.Create(handler, ManagerFactory.CreateInfo("1.0.0", pattern: pattern), provider: provider);

        [TestMethod]
        public async Task WithToken_DownloadsByApi_AndDoesNotForwardAuthorizationAfterRedirect()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("Setup.msi").EnsureDirectory();
            var handler = new FakeHttpMessageHandler()
                .When(ApiUrl, _ => FakeHttpMessageHandler.Redirect(Signed))
                .When(Signed, _ => FakeHttpMessageHandler.RespondBytes(Content));

            await Manager(handler).DownloadUpdateAsync(Release(), path);

            Assert.HasCount(2, handler.Requests);
            Assert.AreEqual(ApiUrl, handler.Requests[0].Uri.AbsoluteUri);
            Assert.AreEqual("token tok", handler.Requests[0].Authorization);
            StringAssert.Contains(handler.Requests[0].Accept, "application/octet-stream");
            Assert.IsNull(handler.Requests[1].Authorization);
            CollectionAssert.AreEqual(Content, File.ReadAllBytes(path));
        }

        [TestMethod]
        public async Task ProviderIsAskedOnce()
        {
            using var dir = new TempDirectory();
            var provider = new CountingTokenProvider("tok");
            var handler = new FakeHttpMessageHandler().When(ApiUrl, _ => FakeHttpMessageHandler.RespondBytes(Content));

            await Manager(handler, provider).DownloadUpdateAsync(Release(), dir.Combine("Setup.msi").EnsureDirectory());

            Assert.AreEqual(1, provider.Calls);
        }

        [TestMethod]
        public async Task Http401_EmitsFailedAndDoesNotThrow()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().When(ApiUrl, _ => FakeHttpMessageHandler.Respond(HttpStatusCode.Unauthorized, "{}"));
            var manager = Manager(handler);
            var events = new ConcurrentQueue<DownloadProgressEventArgs>();
            manager.DownloadProgress += (_, e) => events.Enqueue(e);

            await manager.DownloadUpdateAsync(Release(), dir.Combine("Setup.msi").EnsureDirectory());

            Assert.AreEqual(DownloadStatus.Failed, events.Last().Status);
            var ex = events.Last().Exception as GitHubUpdateException;
            Assert.AreEqual(GitHubUpdateFailureReason.Unauthorized, ex?.Reason);
        }

        [TestMethod]
        public async Task ProviderThrows_EmitsFailedAndDoesNotThrow()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler();
            var manager = Manager(handler, new CountingTokenProvider(new InvalidOperationException("sin token")));
            var events = new ConcurrentQueue<DownloadProgressEventArgs>();
            manager.DownloadProgress += (_, e) => events.Enqueue(e);

            await manager.DownloadUpdateAsync(Release(), dir.Combine("Setup.msi").EnsureDirectory());

            Assert.AreEqual(DownloadStatus.Failed, events.Last().Status);
            Assert.IsEmpty(handler.Requests);
        }

        [TestMethod]
        public async Task WithoutToken_UsesBrowserDownloadUrlWithoutAuthorization()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("Setup.msi").EnsureDirectory();
            var handler = new FakeHttpMessageHandler().When(Browser, _ => FakeHttpMessageHandler.RespondBytes(Content));

            await Manager(handler, new InMemoryTokenProvider(null)).DownloadUpdateAsync(Release(), path);

            Assert.AreEqual(Browser, handler.Requests.Single().Uri.AbsoluteUri);
            Assert.IsNull(handler.Requests.Single().Authorization);
            CollectionAssert.AreEqual(Content, File.ReadAllBytes(path));
        }

        [TestMethod]
        public async Task WithTokenButNoApiUrl_FallsBackToBrowserDownloadUrl()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().When(Browser, _ => FakeHttpMessageHandler.RespondBytes(Content));

            await Manager(handler).DownloadUpdateAsync(Release(url: null), dir.Combine("Setup.msi").EnsureDirectory());

            Assert.AreEqual(Browser, handler.Requests.Single().Uri.AbsoluteUri);
        }

        [TestMethod]
        public async Task ReleaseWithoutAssets_ThrowsInvalidOperationException()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                async () => await Manager(new FakeHttpMessageHandler()).DownloadUpdateAsync(new GitHubRelease { TagName = "v2.0.0" }, "x"));
        }

        [TestMethod]
        public async Task NoMatchingAsset_ThrowsInvalidOperationException()
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                async () => await Manager(new FakeHttpMessageHandler(), pattern: "*.exe").DownloadUpdateAsync(Release(), "x"));
        }

        [TestMethod]
        public async Task DoesNotVerifyIntegrity_EvenWhenOptionsRequireIt()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().When(ApiUrl, _ => FakeHttpMessageHandler.RespondBytes(Content));
            var manager = ManagerFactory.Create(handler, ManagerFactory.CreateInfo("1.0.0", pattern: "*.msi"),
                new GitHubUpdateOptions { RequireChecksum = true });

            await manager.DownloadUpdateAsync(Release(), dir.Combine("Setup.msi").EnsureDirectory());

            Assert.HasCount(1, handler.Requests);
        }
    }
}
