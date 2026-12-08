using System.Net;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.Helpers;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    public sealed class UpdateCheckResultTests
    {
        [TestMethod]
        public void UpToDate_HasNoReleaseNorFailure()
        {
            var result = UpdateCheckResult.UpToDate();

            Assert.AreEqual(UpdateCheckStatus.UpToDate, result.Status);
            Assert.IsNull(result.Release);
            Assert.IsNull(result.AvailableVersion);
            Assert.IsNull(result.FailureReason);
            Assert.IsNull(result.StatusCode);
            Assert.IsNull(result.Error);
        }

        [TestMethod]
        public void UpdateAvailable_CarriesReleaseAndVersion()
        {
            var release = new GitHubRelease { TagName = "v1.2.3" };
            var version = SemanticVersion.Parse("1.2.3");

            var result = UpdateCheckResult.UpdateAvailable(release, version);

            Assert.AreEqual(UpdateCheckStatus.UpdateAvailable, result.Status);
            Assert.AreSame(release, result.Release);
            Assert.AreEqual(version, result.AvailableVersion);
            Assert.IsNull(result.FailureReason);
        }

        [TestMethod]
        public void UpdateAvailable_NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => UpdateCheckResult.UpdateAvailable(null!, SemanticVersion.Parse("1.0.0")));
            Assert.Throws<ArgumentNullException>(() => UpdateCheckResult.UpdateAvailable(new GitHubRelease(), null!));
        }

        [TestMethod]
        public void Failed_WithGitHubUpdateException_CopiesStatusCodeAndKeepsError()
        {
            var error = new GitHubUpdateException(GitHubUpdateFailureReason.Unauthorized, "rechazado", HttpStatusCode.Unauthorized);

            var result = UpdateCheckResult.Failed(GitHubUpdateFailureReason.Unauthorized, error);

            Assert.AreEqual(UpdateCheckStatus.Failed, result.Status);
            Assert.AreEqual(GitHubUpdateFailureReason.Unauthorized, result.FailureReason);
            Assert.AreEqual(HttpStatusCode.Unauthorized, result.StatusCode);
            Assert.AreSame(error, result.Error);
            Assert.IsNull(result.Release);
        }

        [TestMethod]
        public void Failed_WithOtherException_HasNoStatusCode()
        {
            var error = new InvalidOperationException("x");

            var result = UpdateCheckResult.Failed(GitHubUpdateFailureReason.Unknown, error);

            Assert.IsNull(result.StatusCode);
            Assert.AreSame(error, result.Error);
        }

        [TestMethod]
        public void Failed_NullError_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => UpdateCheckResult.Failed(GitHubUpdateFailureReason.Unknown, null!));
        }
    }
}
