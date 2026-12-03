using System.Net;
using KUtilitiesCore.GitHubUpdater;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    public sealed class GitHubUpdateExceptionTests
    {
        [TestMethod]
        public void Constructor_ExposesReasonMessageStatusCodeAndInnerException()
        {
            var inner = new HttpRequestException("boom");

            var ex = new GitHubUpdateException(GitHubUpdateFailureReason.Network, "mensaje", HttpStatusCode.BadGateway, inner);

            Assert.AreEqual(GitHubUpdateFailureReason.Network, ex.Reason);
            Assert.AreEqual("mensaje", ex.Message);
            Assert.AreEqual(HttpStatusCode.BadGateway, ex.StatusCode);
            Assert.AreSame(inner, ex.InnerException);
        }

        [TestMethod]
        public void Constructor_Defaults_HaveNoStatusCodeNorInnerException()
        {
            var ex = new GitHubUpdateException(GitHubUpdateFailureReason.TokenUnavailable, "sin token");

            Assert.IsNull(ex.StatusCode);
            Assert.IsNull(ex.InnerException);
        }

        [TestMethod]
        public void FailureReason_UnknownIsTheDefaultValue()
        {
            Assert.AreEqual(0, (int)GitHubUpdateFailureReason.Unknown);
            Assert.AreEqual(default(GitHubUpdateFailureReason), (GitHubUpdateFailureReason)Convert.ToInt32("0"));
        }

        [TestMethod]
        public void Exception_HasNoSerializationConstructor()
        {
            var ctor = typeof(GitHubUpdateException).GetConstructor(
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance,
                new[] { typeof(System.Runtime.Serialization.SerializationInfo), typeof(System.Runtime.Serialization.StreamingContext) });

            Assert.IsNull(ctor);
        }

        [TestMethod]
        public void Options_HaveSafeDefaults()
        {
            var options = new GitHubUpdateOptions();

            Assert.AreEqual(ReleaseChannel.Stable, options.Channel);
            Assert.IsFalse(options.RequireChecksum);
            Assert.AreEqual("SHA256SUMS.txt", GitHubUpdateOptions.ChecksumAssetName);
            Assert.AreEqual(0, (int)ReleaseChannel.Stable);
            Assert.AreEqual(1, (int)ReleaseChannel.PreRelease);
        }
    }
}
