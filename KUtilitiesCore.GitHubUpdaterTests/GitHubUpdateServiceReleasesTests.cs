using System.Net;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.Interface;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    public sealed class GitHubUpdateServiceReleasesTests
    {
        private const string Sentinel = "ghp_SENTINEL_0123456789";

        private static AppUpdateInfo CreateInfo()
        {
            var info = new AppUpdateInfo { AppVersion = "1.0.0" };
            info.GitHub.Owner = "o";
            info.GitHub.Repository = "r";
            return info;
        }

        private static GitHubUpdateService CreateService(FakeHttpMessageHandler handler, IGitHubTokenProvider provider)
            => new(CreateInfo(), provider, handler);

        [TestMethod]
        public async Task GetReleasesAsync_SendsExpectedRequest()
        {
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, GitHubJson.List(GitHubJson.Release("v1.0.0")));
            var service = CreateService(handler, new InMemoryTokenProvider("tok"));

            var releases = await service.GetReleasesAsync();

            Assert.HasCount(1, releases);
            var request = handler.Requests.Single();
            Assert.AreEqual(HttpMethod.Get, request.Method);
            Assert.AreEqual("https://api.github.com/repos/o/r/releases?per_page=100", request.Uri.AbsoluteUri);
            Assert.AreEqual("token tok", request.Authorization);
            StringAssert.Contains(request.Accept, "application/vnd.github+json");
            Assert.IsFalse(string.IsNullOrWhiteSpace(request.UserAgent));
        }

        [TestMethod]
        public async Task GetReleasesAsync_UsesCustomApiUrl()
        {
            var info = CreateInfo();
            info.GitHub.API_URL = "https://ghe.example.com/api/v3/";
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, "[]");
            var service = new GitHubUpdateService(info, new InMemoryTokenProvider(null), handler);

            await service.GetReleasesAsync();

            Assert.AreEqual("https://ghe.example.com/api/v3/repos/o/r/releases?per_page=100", handler.Requests.Single().Uri.AbsoluteUri);
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("   ")]
        public async Task GetReleasesAsync_NoToken_SendsWithoutAuthorization(string? token)
        {
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, "[]");
            var service = CreateService(handler, new InMemoryTokenProvider(token));

            await service.GetReleasesAsync();

            Assert.IsNull(handler.Requests.Single().Authorization);
        }

        [TestMethod]
        public async Task GetReleasesAsync_ProviderIsAskedOncePerOperation_AndRotatedTokenIsUsedNext()
        {
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, "[]").Enqueue(HttpStatusCode.OK, "[]");
            var provider = new CountingTokenProvider("token-a", "token-b");
            var service = CreateService(handler, provider);

            await service.GetReleasesAsync();
            Assert.AreEqual(1, provider.Calls);
            await service.GetReleasesAsync();

            Assert.AreEqual(2, provider.Calls);
            Assert.AreEqual("token token-a", handler.Requests[0].Authorization);
            Assert.AreEqual("token token-b", handler.Requests[1].Authorization);
        }

        [TestMethod]
        public async Task GetReleasesAsync_EmptyList_ReturnsEmpty()
        {
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, "[]");

            var releases = await CreateService(handler, new InMemoryTokenProvider(null)).GetReleasesAsync();

            Assert.IsEmpty(releases);
        }

        [TestMethod]
        public async Task GetReleasesAsync_100Releases_AreAllDeserialized()
        {
            string json = GitHubJson.List(Enumerable.Range(1, 100).Select(i => GitHubJson.Release($"v1.{i}.0")).ToArray());
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, json);

            var releases = await CreateService(handler, new InMemoryTokenProvider(null)).GetReleasesAsync();

            Assert.HasCount(100, releases);
        }

        [TestMethod]
        [DataRow(401, null, GitHubUpdateFailureReason.Unauthorized, "401")]
        [DataRow(403, null, GitHubUpdateFailureReason.Forbidden, "403")]
        [DataRow(403, "x-ratelimit-remaining:0", GitHubUpdateFailureReason.RateLimited, "límite")]
        [DataRow(403, "retry-after:60", GitHubUpdateFailureReason.RateLimited, "límite")]
        [DataRow(429, "x-ratelimit-remaining:0", GitHubUpdateFailureReason.RateLimited, "límite")]
        [DataRow(429, "retry-after:60", GitHubUpdateFailureReason.RateLimited, "límite")]
        [DataRow(404, null, GitHubUpdateFailureReason.NotFound, "404")]
        [DataRow(500, null, GitHubUpdateFailureReason.InvalidResponse, "500")]
        [DataRow(502, null, GitHubUpdateFailureReason.InvalidResponse, "502")]
        public async Task GetReleasesAsync_HttpErrors_MapToReason(int status, string? header, GitHubUpdateFailureReason reason, string messagePart)
        {
            var handler = new FakeHttpMessageHandler().Enqueue(_ =>
            {
                var response = FakeHttpMessageHandler.Respond((HttpStatusCode)status, "{\"message\":\"x\"}");
                if (header != null)
                {
                    var parts = header.Split(':');
                    response.Headers.TryAddWithoutValidation(parts[0], parts[1]);
                }
                return response;
            });
            var service = CreateService(handler, new InMemoryTokenProvider(Sentinel));

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await service.GetReleasesAsync());

            Assert.AreEqual(reason, ex.Reason);
            Assert.AreEqual((HttpStatusCode)status, ex.StatusCode);
            StringAssert.Contains(ex.Message, messagePart);
            Assert.DoesNotContain(Sentinel, ex.ToString());
        }

        [TestMethod]
        [DataRow("esto no es json")]
        [DataRow("{\"message\":\"no es una lista\"}")]
        [DataRow("null")]
        public async Task GetReleasesAsync_InvalidBody_IsInvalidResponse(string body)
        {
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, body);

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await CreateService(handler, new InMemoryTokenProvider(null)).GetReleasesAsync());

            Assert.AreEqual(GitHubUpdateFailureReason.InvalidResponse, ex.Reason);
            StringAssert.Contains(ex.Message, "lista de releases");
        }

        [TestMethod]
        public async Task GetReleasesAsync_HttpRequestException_IsNetworkWithInnerException()
        {
            var inner = new HttpRequestException("sin red");
            var handler = new FakeHttpMessageHandler().EnqueueThrow(inner);

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await CreateService(handler, new InMemoryTokenProvider(null)).GetReleasesAsync());

            Assert.AreEqual(GitHubUpdateFailureReason.Network, ex.Reason);
            Assert.AreSame(inner, ex.InnerException);
            Assert.IsNull(ex.StatusCode);
        }

        [TestMethod]
        public async Task GetReleasesAsync_TimeoutNotCausedByCaller_IsTimeout()
        {
            var handler = new FakeHttpMessageHandler().EnqueueThrow(new TaskCanceledException("agotado", new TimeoutException()));

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await CreateService(handler, new InMemoryTokenProvider(null)).GetReleasesAsync());

            Assert.AreEqual(GitHubUpdateFailureReason.Timeout, ex.Reason);
        }

        [TestMethod]
        public async Task GetReleasesAsync_ProviderThrows_IsTokenUnavailableAndSendsNothing()
        {
            var inner = new HttpRequestException("servicio de tokens caído");
            var handler = new FakeHttpMessageHandler();
            var service = CreateService(handler, new CountingTokenProvider(inner));

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await service.GetReleasesAsync());

            Assert.AreEqual(GitHubUpdateFailureReason.TokenUnavailable, ex.Reason);
            Assert.AreSame(inner, ex.InnerException);
            StringAssert.Contains(ex.Message, "token");
            Assert.IsEmpty(handler.Requests);
        }

        [TestMethod]
        public async Task GetReleasesAsync_CallerAlreadyCanceled_ThrowsOperationCanceled()
        {
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, "[]");
            using var cts = new CancellationTokenSource();
            await cts.CancelAsync();

            await Assert.ThrowsAsync<OperationCanceledException>(
                async () => await CreateService(handler, new InMemoryTokenProvider(null)).GetReleasesAsync(cts.Token));
        }

        [TestMethod]
        public async Task GetReleasesAsync_CallerCancelsWhileSending_ThrowsOperationCanceledUnwrapped()
        {
            var started = new TaskCompletionSource();
            var handler = new FakeHttpMessageHandler().WhenAsync("https://api.github.com/repos/o/r/releases?per_page=100", async (_, ct) =>
            {
                started.SetResult();
                await Task.Delay(Timeout.Infinite, ct);
                return FakeHttpMessageHandler.Respond(HttpStatusCode.OK, "[]");
            });
            using var cts = new CancellationTokenSource();
            var task = CreateService(handler, new InMemoryTokenProvider(null)).GetReleasesAsync(cts.Token);
            await started.Task;

            await cts.CancelAsync();

            await Assert.ThrowsAsync<OperationCanceledException>(async () => await task);
        }

        [TestMethod]
        public async Task GetReleasesAsync_ProviderCanceledByCaller_PropagatesOperationCanceled()
        {
            using var cts = new CancellationTokenSource();
            await cts.CancelAsync();
            var provider = new CountingTokenProvider(new OperationCanceledException(cts.Token));
            var service = CreateService(new FakeHttpMessageHandler(), provider);

            await Assert.ThrowsAsync<OperationCanceledException>(async () => await service.GetReleasesAsync(cts.Token));
        }

        [TestMethod]
        public async Task GetReleasesAsync_InjectedHandlerIsNotDisposed()
        {
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, "[]").Enqueue(HttpStatusCode.OK, "[]");
            var service = CreateService(handler, new InMemoryTokenProvider(null));

            await service.GetReleasesAsync();
            await service.GetReleasesAsync();

            Assert.IsFalse(handler.Disposed);
            Assert.HasCount(2, handler.Requests);
        }

        [TestMethod]
        public async Task GetReleasesAsync_BlankOwnerOrInvalidApiUrl_IsInvalidConfigurationWithoutRequest()
        {
            var handler = new FakeHttpMessageHandler();
            var info = CreateInfo();
            info.GitHub.Owner = "";

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await new GitHubUpdateService(info, new InMemoryTokenProvider(null), handler).GetReleasesAsync());

            Assert.AreEqual(GitHubUpdateFailureReason.InvalidConfiguration, ex.Reason);
            Assert.IsEmpty(handler.Requests);
        }
    }
}
