using System.Net;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    public sealed class GitHubIssueReporterTests
    {
        private static AppUpdateInfo CreateInfo()
        {
            var info = new AppUpdateInfo();
            info.GitHub.Owner = "o";
            info.GitHub.Repository = "r";
            return info;
        }

        [TestMethod]
        public async Task CreateIssueAsync_SendsProviderTokenInAuthorization()
        {
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.Created, "{}");
            var provider = new CountingTokenProvider("t1");
            var reporter = new GitHubIssueReporter(CreateInfo(), provider, handler);

            await reporter.CreateIssueAsync("titulo", "cuerpo");

            Assert.HasCount(1, handler.Requests);
            Assert.AreEqual(HttpMethod.Post, handler.Requests[0].Method);
            Assert.AreEqual("token t1", handler.Requests[0].Authorization);
            StringAssert.EndsWith(handler.Requests[0].Uri.AbsoluteUri, "/repos/o/r/issues");
            Assert.AreEqual(Uri.UriSchemeHttps, handler.Requests[0].Uri.Scheme);
            Assert.AreEqual(1, provider.Calls);
            Assert.IsFalse(handler.Disposed);
        }

        [TestMethod]
        public async Task CreateIssueAsync_ProviderReturnsNull_SendsWithoutAuthorization()
        {
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.Created, "{}");
            var reporter = new GitHubIssueReporter(CreateInfo(), new InMemoryTokenProvider(null), handler);

            await reporter.CreateIssueAsync("titulo", "cuerpo");

            Assert.IsNull(handler.Requests[0].Authorization);
        }

        [TestMethod]
        public void Constructor_NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new GitHubIssueReporter(null!, new InMemoryTokenProvider("t")));
            Assert.Throws<ArgumentNullException>(() => new GitHubIssueReporter(CreateInfo(), null!));
        }
    }
}
