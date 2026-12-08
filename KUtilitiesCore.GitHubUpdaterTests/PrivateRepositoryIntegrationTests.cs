using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    /// <summary>
    /// Prueba de integración <b>opcional</b> contra un repositorio privado real. Lee del entorno o de un
    /// <c>.env</c> local (ignorado por git): <c>KUTILS_IT_GITHUB_TOKEN</c>, <c>KUTILS_IT_OWNER</c>,
    /// <c>KUTILS_IT_REPO</c> y <c>KUTILS_IT_ASSET_PATTERN</c>. Si falta alguna, el resultado es no concluyente.
    /// La release debe publicar <c>SHA256SUMS.txt</c>.
    /// </summary>
    [TestClass]
    public sealed class PrivateRepositoryIntegrationTests
    {
        [TestMethod]
        public async Task PrivateRepository_CheckAndDownloadWithChecksum()
        {
            string token = IntegrationEnvironment.Require("KUTILS_IT_GITHUB_TOKEN");
            string owner = IntegrationEnvironment.Require("KUTILS_IT_OWNER");
            string repo = IntegrationEnvironment.Require("KUTILS_IT_REPO");
            string pattern = IntegrationEnvironment.Require("KUTILS_IT_ASSET_PATTERN");

            using var dir = new TempDirectory();
            Directory.CreateDirectory(dir.Path);
            var info = new AppUpdateInfo { AppVersion = "0.0.0", AssetPattern = pattern };
            info.GitHub.Owner = owner;
            info.GitHub.Repository = repo;
            var provider = new InMemoryTokenProvider(token);
            var manager = new GitHubUpdateManager(
                info,
                new GitHubUpdateService(info, provider),
                new GitHubAssetDownloader(provider),
                new DefaultVersionParser(),
                new WildcardAssetSelector(),
                new GitHubUpdateOptions { Channel = ReleaseChannel.PreRelease, RequireChecksum = true });

            var result = await manager.TryCheckForUpdatesAsync();

            Assert.AreEqual(UpdateCheckStatus.UpdateAvailable, result.Status,
                $"La comprobación falló: {result.FailureReason} {result.StatusCode}");

            string destination = dir.Combine("asset.bin");
            var asset = await manager.DownloadReleaseAssetAsync(result.Release!, destination);

            Assert.IsTrue(File.Exists(destination));
            Assert.IsGreaterThan(0, new FileInfo(destination).Length);
            Assert.IsNotNull(asset.Name);
        }
    }
}
