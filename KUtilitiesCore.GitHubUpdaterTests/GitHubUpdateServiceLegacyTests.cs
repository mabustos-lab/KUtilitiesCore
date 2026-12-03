using System.Net;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    /// <summary>Ruta heredada (<c>GetLatestReleaseAsync</c>): conserva su contrato de devolver <c>null</c> ante cualquier error.</summary>
    [TestClass]
    public sealed class GitHubUpdateServiceLegacyTests
    {
        private static AppUpdateInfo CreateInfo(string channel = "")
        {
            var info = new AppUpdateInfo { UpdateChannel = channel };
            info.GitHub.Owner = "o";
            info.GitHub.Repository = "r";
            return info;
        }

        [TestMethod]
        public async Task GetLatestReleaseAsync_ProviderThrows_ReturnsNullWithoutRequest()
        {
            var handler = new FakeHttpMessageHandler();
            var service = new GitHubUpdateService(CreateInfo(), new CountingTokenProvider(new InvalidOperationException("caído")), handler);

            var release = await service.GetLatestReleaseAsync();

            Assert.IsNull(release);
            Assert.IsEmpty(handler.Requests);
        }

        [TestMethod]
        public async Task GetLatestReleaseAsync_Http401_ReturnsNullWithoutThrowing()
        {
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.Unauthorized, "{}");
            var service = new GitHubUpdateService(CreateInfo(), new InMemoryTokenProvider("t"), handler);

            Assert.IsNull(await service.GetLatestReleaseAsync());
        }

        [TestMethod]
        public async Task GetLatestReleaseAsync_SendsProviderTokenAndKeepsDateOrderAndTextFilter()
        {
            string json = GitHubJson.List(
                GitHubJson.Release("v1.0.0-qa", published: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)),
                GitHubJson.Release("v1.1.0-qa", published: new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc)),
                GitHubJson.Release("v9.0.0-prod", published: new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc)));
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, json);
            var service = new GitHubUpdateService(CreateInfo("qa"), new InMemoryTokenProvider("tok"), handler);

            var release = await service.GetLatestReleaseAsync();

            Assert.IsNotNull(release);
            Assert.AreEqual("v1.1.0-qa", release.TagName);
            Assert.AreEqual("token tok", handler.Requests[0].Authorization);
            Assert.IsFalse(handler.Disposed);
        }

        [TestMethod]
        public async Task GetLatestReleaseAsync_NullTokenProvider_SendsNoAuthorization()
        {
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, GitHubJson.List(GitHubJson.Release("v1.0.0")));
            var service = new GitHubUpdateService(CreateInfo(), new InMemoryTokenProvider(null), handler);

            var release = await service.GetLatestReleaseAsync();

            Assert.IsNotNull(release);
            Assert.IsNull(handler.Requests[0].Authorization);
        }

        [TestMethod]
        public async Task SingleParameterConstructor_IsAnonymous()
        {
            // Sin manejador inyectado el servicio usa uno propio (red real), así que se comprueba el proveedor interno.
            var service = new GitHubUpdateService(CreateInfo());
            var field = typeof(GitHubUpdateService).GetField(
                "_tokenProvider", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            var provider = (KUtilitiesCore.GitHubUpdater.Interface.IGitHubTokenProvider)field!.GetValue(service)!;

            Assert.IsNull(await provider.GetTokenAsync());
        }

        [TestMethod]
        public void Constructors_RejectNullProviderAndAutoRedirectHandler()
        {
            var info = CreateInfo();
            using var redirecting = new HttpClientHandler { AllowAutoRedirect = true };

            Assert.Throws<ArgumentNullException>(() => new GitHubUpdateService(info, null!));
            Assert.Throws<ArgumentNullException>(() => new GitHubAssetDownloader(null!));
            Assert.Throws<ArgumentException>(() => new GitHubUpdateService(info, new InMemoryTokenProvider("t"), redirecting));
            Assert.Throws<ArgumentException>(() => new GitHubAssetDownloader(new InMemoryTokenProvider("t"), redirecting));
            Assert.Throws<ArgumentException>(() => new GitHubIssueReporter(info, new InMemoryTokenProvider("t"), redirecting));
        }
    }
}
