using System.Net;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.Interface;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;
using static KUtilitiesCore.GitHubUpdaterTests.TestDoubles.GitHubJson;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    public sealed class GitHubUpdateManagerTryCheckTests
    {
        private static IGitHubReleaseUpdater Create(FakeHttpMessageHandler handler, string version = "1.0.0", IGitHubTokenProvider? provider = null)
            => ManagerFactory.Create(handler, ManagerFactory.CreateInfo(version), provider: provider);

        [TestMethod]
        public async Task UpdateAvailable_CarriesReleaseAndVersion()
        {
            var updater = Create(ManagerFactory.HandlerWithReleases(Release("v1.2.0"), Release("v1.1.0")));

            var result = await updater.TryCheckForUpdatesAsync();

            Assert.AreEqual(UpdateCheckStatus.UpdateAvailable, result.Status);
            Assert.AreEqual("v1.2.0", result.Release?.TagName);
            Assert.AreEqual("1.2.0", result.AvailableVersion?.ToString());
        }

        [TestMethod]
        public async Task UpToDate_WhenNothingNewer()
        {
            var result = await Create(ManagerFactory.HandlerWithReleases(Release("v1.0.0")), "1.0.0").TryCheckForUpdatesAsync();

            Assert.AreEqual(UpdateCheckStatus.UpToDate, result.Status);
            Assert.IsNull(result.Release);
        }

        [TestMethod]
        [DataRow(401, null, GitHubUpdateFailureReason.Unauthorized)]
        [DataRow(403, null, GitHubUpdateFailureReason.Forbidden)]
        [DataRow(403, "x-ratelimit-remaining:0", GitHubUpdateFailureReason.RateLimited)]
        [DataRow(404, null, GitHubUpdateFailureReason.NotFound)]
        [DataRow(429, "retry-after:30", GitHubUpdateFailureReason.RateLimited)]
        [DataRow(500, null, GitHubUpdateFailureReason.InvalidResponse)]
        public async Task HttpFailures_AreDistinguishableAndNeverUpToDate(int status, string? header, GitHubUpdateFailureReason reason)
        {
            var handler = new FakeHttpMessageHandler().Enqueue(_ =>
            {
                var response = FakeHttpMessageHandler.Respond((HttpStatusCode)status, "{}");
                if (header != null)
                {
                    var parts = header.Split(':');
                    response.Headers.TryAddWithoutValidation(parts[0], parts[1]);
                }
                return response;
            });

            var result = await Create(handler).TryCheckForUpdatesAsync();

            Assert.AreEqual(UpdateCheckStatus.Failed, result.Status);
            Assert.AreEqual(reason, result.FailureReason);
            Assert.AreEqual((HttpStatusCode)status, result.StatusCode);
            Assert.IsInstanceOfType<GitHubUpdateException>(result.Error);
        }

        [TestMethod]
        public async Task Timeout_IsFailedWithTimeout()
        {
            var handler = new FakeHttpMessageHandler().EnqueueThrow(new TaskCanceledException("agotado", new TimeoutException()));

            var result = await Create(handler).TryCheckForUpdatesAsync();

            Assert.AreEqual(GitHubUpdateFailureReason.Timeout, result.FailureReason);
        }

        [TestMethod]
        public async Task CallerCancellation_IsFailedWithCanceledAndDoesNotThrow()
        {
            using var cts = new CancellationTokenSource();
            await cts.CancelAsync();

            var result = await Create(ManagerFactory.HandlerWithReleases(Release("v9.0.0"))).TryCheckForUpdatesAsync(cts.Token);

            Assert.AreEqual(UpdateCheckStatus.Failed, result.Status);
            Assert.AreEqual(GitHubUpdateFailureReason.Canceled, result.FailureReason);
            StringAssert.Contains(result.Error!.Message, "cancelada");
        }

        [TestMethod]
        public async Task ProviderThrows_IsFailedWithTokenUnavailable()
        {
            var handler = new FakeHttpMessageHandler();
            var provider = new CountingTokenProvider(new InvalidOperationException("sin token"));

            var result = await Create(handler, provider: provider).TryCheckForUpdatesAsync();

            Assert.AreEqual(GitHubUpdateFailureReason.TokenUnavailable, result.FailureReason);
            Assert.IsEmpty(handler.Requests);
        }

        [TestMethod]
        public async Task InvalidCurrentVersion_IsFailedWithInvalidConfiguration()
        {
            var result = await Create(new FakeHttpMessageHandler(), "1.2.3.0").TryCheckForUpdatesAsync();

            Assert.AreEqual(GitHubUpdateFailureReason.InvalidConfiguration, result.FailureReason);
        }

        [TestMethod]
        public async Task UnexpectedException_IsFailedWithUnknown()
        {
            var handler = new FakeHttpMessageHandler().EnqueueThrow(new InvalidOperationException("algo raro"));

            var result = await Create(handler).TryCheckForUpdatesAsync();

            Assert.AreEqual(UpdateCheckStatus.Failed, result.Status);
            Assert.AreEqual(GitHubUpdateFailureReason.Unknown, result.FailureReason);
            Assert.AreEqual("algo raro", result.Error!.Message);
        }

        [TestMethod]
        public async Task TenParallelCalls_ReturnTheSameStateWithoutExceptions()
        {
            var handler = new FakeHttpMessageHandler().WhenAsync(ManagerFactory.ReleasesUrl, async (_, _) =>
            {
                await Task.Delay(5);
                return FakeHttpMessageHandler.Respond(HttpStatusCode.OK, GitHubJson.List(Release("v1.5.0")));
            });
            var updater = Create(handler);

            var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => updater.TryCheckForUpdatesAsync()));

            Assert.IsTrue(results.All(r => r.Status == UpdateCheckStatus.UpdateAvailable && r.Release?.TagName == "v1.5.0"));
            Assert.HasCount(10, handler.Requests);
        }
    }
}
