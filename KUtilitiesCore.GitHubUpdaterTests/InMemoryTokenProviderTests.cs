using KUtilitiesCore.GitHubUpdater;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    public sealed class InMemoryTokenProviderTests
    {
        [TestMethod]
        public async Task GetTokenAsync_ReturnsSameValueOnEveryCall()
        {
            var provider = new InMemoryTokenProvider("abc");

            Assert.AreEqual("abc", await provider.GetTokenAsync());
            Assert.AreEqual("abc", await provider.GetTokenAsync());
            Assert.AreEqual("abc", await provider.GetTokenAsync(CancellationToken.None));
        }

        [TestMethod]
        public async Task GetTokenAsync_WithNull_ReturnsNullForAnonymousAccess()
        {
            var provider = new InMemoryTokenProvider(null);

            Assert.IsNull(await provider.GetTokenAsync());
        }
    }
}
