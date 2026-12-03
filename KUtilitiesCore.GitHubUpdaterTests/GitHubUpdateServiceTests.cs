using Microsoft.VisualStudio.TestTools.UnitTesting;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;


namespace KUtilitiesCore.GitHubUpdater.Tests
{
    /// <summary>
    /// Prueba de integración opcional contra un repositorio real. Sin las variables
    /// <c>KUTILS_IT_GITHUB_TOKEN</c>, <c>KUTILS_IT_OWNER</c> y <c>KUTILS_IT_REPO</c> (entorno o <c>.env</c>)
    /// el resultado es no concluyente en lugar de fallar con 401.
    /// </summary>
    [TestClass()]
    public class GitHubUpdateServiceTests
    {
        [TestMethod()]
        public void GitHubUpdateServiceTest()
        {
            string token = IntegrationEnvironment.Require("KUTILS_IT_GITHUB_TOKEN");
            string owner = IntegrationEnvironment.Require("KUTILS_IT_OWNER");
            string repo = IntegrationEnvironment.Require("KUTILS_IT_REPO");

            AppUpdateInfo appUpdateInfo = new AppUpdateInfo();
            appUpdateInfo.AppVersion = "0.0.0";
            appUpdateInfo.UpdateChannel = IntegrationEnvironment.Get("UpdateChannel") ?? string.Empty;
            appUpdateInfo.GitHub.Owner = owner;
            appUpdateInfo.GitHub.Repository = repo;

            var provider = new InMemoryTokenProvider(token);
            var service = new GitHubUpdateService(appUpdateInfo, provider);
            var asset = new GitHubAssetDownloader(provider);
            var parser = new DefaultVersionParser();
            var selector = new WildcardAssetSelector();
            var manager = new GitHubUpdateManager(appUpdateInfo, service, asset, parser, selector);

            var release = manager.CheckForUpdatesAsync().GetAwaiter().GetResult();

            Assert.IsNotNull(release);
        }
    }
}
