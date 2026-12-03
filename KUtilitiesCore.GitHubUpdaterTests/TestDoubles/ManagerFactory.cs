using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.Interface;

namespace KUtilitiesCore.GitHubUpdaterTests.TestDoubles
{
    /// <summary>
    /// Arma un <see cref="GitHubUpdateManager"/> sobre un manejador HTTP falso, con el servicio y el descargador
    /// compartiendo el mismo proveedor de token.
    /// </summary>
    public static class ManagerFactory
    {
        public const string ReleasesUrl = "https://api.github.com/repos/o/r/releases?per_page=100";

        public static AppUpdateInfo CreateInfo(string appVersion = "1.0.0", string channel = "", string pattern = "*")
        {
            var info = new AppUpdateInfo { AppVersion = appVersion, UpdateChannel = channel, AssetPattern = pattern };
            info.GitHub.Owner = "o";
            info.GitHub.Repository = "r";
            return info;
        }

        public static GitHubUpdateManager Create(
            FakeHttpMessageHandler handler,
            AppUpdateInfo info,
            GitHubUpdateOptions? options = null,
            IGitHubTokenProvider? provider = null)
        {
            provider ??= new InMemoryTokenProvider("tok");
            var service = new GitHubUpdateService(info, provider, handler);
            var downloader = new GitHubAssetDownloader(provider, handler);
            return new GitHubUpdateManager(
                info, service, downloader, new DefaultVersionParser(), new WildcardAssetSelector(), options ?? new GitHubUpdateOptions());
        }

        /// <summary>Un manejador que responde la lista de releases indicada.</summary>
        public static FakeHttpMessageHandler HandlerWithReleases(params string[] releases)
            => new FakeHttpMessageHandler().When(ReleasesUrl, _ => FakeHttpMessageHandler.Respond(System.Net.HttpStatusCode.OK, GitHubJson.List(releases)));
    }
}
