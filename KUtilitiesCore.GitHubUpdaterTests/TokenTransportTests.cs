using System.Collections.Concurrent;
using System.Net;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.Interface;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    /// <summary>El token solo viaja en solicitudes <c>https</c>; con otro esquema la solicitud es anónima.</summary>
    [TestClass]
    public sealed class TokenTransportTests
    {
        private const string HttpUrl = "http://github.example.com/o/r/releases/download/v1/Setup.msi";
        private const string HttpsUrl = "https://github.com/o/r/releases/download/v1/Setup.msi";
        private static readonly byte[] Content = System.Text.Encoding.UTF8.GetBytes("instalador");

        private static GitHubAssetDownloader Downloader(
            FakeHttpMessageHandler handler,
            out ConcurrentQueue<DownloadProgressEventArgs> events,
            IGitHubTokenProvider? provider = null)
        {
            var downloader = new GitHubAssetDownloader(provider ?? new InMemoryTokenProvider("tok"), handler);
            var recorded = new ConcurrentQueue<DownloadProgressEventArgs>();
            downloader.DownloadProgress += (_, e) => recorded.Enqueue(e);
            events = recorded;
            return downloader;
        }

        private static GitHubRelease Release(string? url, string browser)
            => new() { TagName = "v2.0.0", Assets = new List<GitHubAsset> { new() { Id = 1, Name = "Setup.msi", Url = url, BrowserDownloadUrl = browser } } };

        private static GitHubUpdateManager Manager(FakeHttpMessageHandler handler)
            => ManagerFactory.Create(handler, ManagerFactory.CreateInfo("1.0.0", pattern: "*.msi"));

        [TestMethod]
        [DataRow(HttpUrl)]
        [DataRow("ws://github.example.com/o/r/releases/download/v1/Setup.msi")]
        public async Task DownloadAsync_NonHttpsUrlWithToken_SendsAnonymousRequestAndSavesFile(string url)
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("a.bin").EnsureDirectory();
            var handler = new FakeHttpMessageHandler().When(url, _ => FakeHttpMessageHandler.RespondBytes(Content));
            var downloader = Downloader(handler, out var events);

            await downloader.DownloadAsync(url, path);

            Assert.IsNull(handler.Requests.Single().Authorization);
            CollectionAssert.AreEqual(Content, File.ReadAllBytes(path));
            Assert.AreEqual(DownloadStatus.Downloaded, events.Last().Status);
        }

        [TestMethod]
        public async Task DownloadAsync_HttpUrlNotFound_ReportsNotFoundWithoutSendingToken()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().When(HttpUrl, _ => FakeHttpMessageHandler.Respond(HttpStatusCode.NotFound, "{}"));
            var downloader = Downloader(handler, out var events);

            await downloader.DownloadAsync(HttpUrl, dir.Combine("a.bin").EnsureDirectory());

            Assert.IsNull(handler.Requests.Single().Authorization);
            Assert.AreEqual(DownloadStatus.Failed, events.Last().Status);
            Assert.AreEqual(GitHubUpdateFailureReason.NotFound, (events.Last().Exception as GitHubUpdateException)?.Reason);
        }

        [TestMethod]
        public async Task DownloadAsync_HttpRedirectingToHttps_NeverSendsToken()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler()
                .When(HttpUrl, _ => FakeHttpMessageHandler.Redirect(HttpsUrl))
                .When(HttpsUrl, _ => FakeHttpMessageHandler.RespondBytes(Content));
            var downloader = Downloader(handler, out var events);
            string path = dir.Combine("a.bin").EnsureDirectory();

            await downloader.DownloadAsync(HttpUrl, path);

            Assert.HasCount(2, handler.Requests);
            Assert.IsTrue(handler.Requests.All(r => r.Authorization == null));
            CollectionAssert.AreEqual(Content, File.ReadAllBytes(path));
            Assert.AreEqual(DownloadStatus.Downloaded, events.Last().Status);
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("http://github.example.com/api/v3/repos/o/r/releases/assets/1")]
        public async Task DownloadUpdateAsync_HttpFallbackWithToken_SendsAnonymousRequest(string? apiAssetUrl)
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().When(HttpUrl, _ => FakeHttpMessageHandler.RespondBytes(Content));
            var manager = Manager(handler);
            var events = new ConcurrentQueue<DownloadProgressEventArgs>();
            manager.DownloadProgress += (_, e) => events.Enqueue(e);

            await manager.DownloadUpdateAsync(Release(apiAssetUrl, HttpUrl), dir.Combine("Setup.msi").EnsureDirectory());

            var request = handler.Requests.Single();
            Assert.AreEqual(HttpUrl, request.Uri.AbsoluteUri);
            Assert.IsNull(request.Authorization);
            Assert.AreEqual(DownloadStatus.Downloaded, events.Last().Status);
        }

        [TestMethod]
        public async Task CheckAndDownload_HttpApiUrl_NeverSendsToken()
        {
            using var dir = new TempDirectory();
            const string releases = "http://ghe.example.com/api/v3/repos/o/r/releases";
            string json = GitHubJson.List(GitHubJson.Release("v2.0.0", assets: new GitHubJson.AssetSpec(
                "Setup.msi", Url: "http://ghe.example.com/api/v3/repos/o/r/releases/assets/1", BrowserDownloadUrl: HttpUrl)));
            var handler = new FakeHttpMessageHandler()
                .When(releases, _ => FakeHttpMessageHandler.Respond(HttpStatusCode.OK, json))
                .When(HttpUrl, _ => FakeHttpMessageHandler.RespondBytes(Content));
            var info = ManagerFactory.CreateInfo("1.0.0", pattern: "*.msi");
            info.GitHub.API_URL = "http://ghe.example.com/api/v3";
            var manager = ManagerFactory.Create(handler, info);

            GitHubRelease? release = await manager.CheckForUpdatesAsync();
            Assert.IsNotNull(release);
            await manager.DownloadUpdateAsync(release, dir.Combine("Setup.msi").EnsureDirectory());

            Assert.HasCount(2, handler.Requests);
            Assert.IsTrue(handler.Requests.All(r => r.Authorization == null));
        }

        [TestMethod]
        public async Task DownloadAsync_UppercaseHttpsScheme_SendsToken()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().When(HttpsUrl, _ => FakeHttpMessageHandler.RespondBytes(Content));
            var downloader = Downloader(handler, out _);

            await downloader.DownloadAsync("HTTPS://github.com/o/r/releases/download/v1/Setup.msi", dir.Combine("a.bin").EnsureDirectory());

            Assert.AreEqual("token tok", handler.Requests.Single().Authorization);
        }

        [TestMethod]
        public async Task DownloadUpdateAsync_HttpsFallbackWithToken_KeepsSendingToken()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().When(HttpsUrl, _ => FakeHttpMessageHandler.RespondBytes(Content));

            await Manager(handler).DownloadUpdateAsync(Release(null, HttpsUrl), dir.Combine("Setup.msi").EnsureDirectory());

            Assert.AreEqual("token tok", handler.Requests.Single().Authorization);
        }

        [TestMethod]
        public async Task DownloadAsync_HttpUrlWithFailingProvider_ReportsTokenUnavailableWithoutRequests()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler();
            var downloader = Downloader(handler, out var events, new CountingTokenProvider(new InvalidOperationException("sin token")));

            await downloader.DownloadAsync(HttpUrl, dir.Combine("a.bin").EnsureDirectory());

            Assert.IsEmpty(handler.Requests);
            Assert.AreEqual(GitHubUpdateFailureReason.TokenUnavailable, (events.Last().Exception as GitHubUpdateException)?.Reason);
        }
    }
}
