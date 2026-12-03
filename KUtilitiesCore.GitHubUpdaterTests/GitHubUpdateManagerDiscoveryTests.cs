using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;
using static KUtilitiesCore.GitHubUpdaterTests.TestDoubles.GitHubJson;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    [DoNotParallelize] // Captura Trace, cuyos escuchas son globales.
    public sealed class GitHubUpdateManagerDiscoveryTests
    {
        private static async Task<GitHubRelease?> Find(
            string appVersion,
            ReleaseChannel channel,
            string textChannel,
            params string[] releases)
        {
            var handler = ManagerFactory.HandlerWithReleases(releases);
            var manager = ManagerFactory.Create(handler, ManagerFactory.CreateInfo(appVersion, textChannel), new GitHubUpdateOptions { Channel = channel });
            return await manager.FindUpdateAsync();
        }

        private static Task<GitHubRelease?> FindStable(string appVersion, params string[] releases)
            => Find(appVersion, ReleaseChannel.Stable, "", releases);

        private static Task<GitHubRelease?> FindPre(string appVersion, params string[] releases)
            => Find(appVersion, ReleaseChannel.PreRelease, "", releases);

        // ---------- Canal estable ----------

        [TestMethod]
        public async Task Stable_IgnoresPreReleasesAndDrafts()
        {
            var found = await FindStable("1.0.0",
                Release("v1.2.3"),
                Release("v1.3.0-rc.1", prerelease: true),
                Release("v1.4.0", draft: true));

            Assert.AreEqual("v1.2.3", found?.TagName);
        }

        [TestMethod]
        public async Task Stable_ExcludesPreReleaseTagEvenIfNotMarkedPrerelease()
        {
            Assert.IsNull(await FindStable("1.0.0", Release("v2.0.0-rc.1", prerelease: false)));
        }

        [TestMethod]
        public async Task Stable_IsTheDefaultChannel()
        {
            var handler = ManagerFactory.HandlerWithReleases(Release("v1.3.0-rc.1", prerelease: true));
            var manager = ManagerFactory.Create(handler, ManagerFactory.CreateInfo("1.0.0"));

            Assert.IsNull(await manager.FindUpdateAsync());
        }

        // ---------- Canal de prelanzamientos ----------

        [TestMethod]
        public async Task PreRelease_OffersNewerPreRelease()
        {
            var found = await FindPre("1.2.3", Release("v1.2.3"), Release("v1.3.0-rc.1", prerelease: true));

            Assert.AreEqual("v1.3.0-rc.1", found?.TagName);
        }

        [TestMethod]
        public async Task PreRelease_GoesFromReleaseCandidateToFinal()
        {
            var found = await FindPre("1.3.0-rc.2", Release("v1.3.0-rc.2", prerelease: true), Release("v1.3.0"));

            Assert.AreEqual("v1.3.0", found?.TagName);
        }

        [TestMethod]
        public async Task PreRelease_NeverOffersDrafts()
        {
            Assert.IsNull(await FindPre("1.0.0", Release("v9.0.0", draft: true)));
        }

        // ---------- Filtro heredado por texto ----------

        [TestMethod]
        public async Task TextChannel_IsCombinedWithStableChannel()
        {
            var found = await Find("1.0.0", ReleaseChannel.Stable, "prod", Release("v1.1.0+prod"), Release("v1.2.0+qa"));

            Assert.AreEqual("v1.1.0+prod", found?.TagName);
        }

        [TestMethod]
        public async Task TextChannel_IsCaseInsensitive()
        {
            var found = await Find("1.0.0", ReleaseChannel.Stable, "PROD", Release("v1.1.0+prod"));

            Assert.AreEqual("v1.1.0+prod", found?.TagName);
        }

        [TestMethod]
        public async Task LegacySuffixChannel_IsExcludedFromStable_ButAvailableInPreReleaseChannel()
        {
            Assert.IsNull(await Find("1.0.0", ReleaseChannel.Stable, "qa", Release("v1.1.0-qa", prerelease: false)));

            var found = await Find("1.0.0", ReleaseChannel.PreRelease, "qa", Release("v1.1.0-qa", prerelease: false));
            Assert.AreEqual("v1.1.0-qa", found?.TagName);
        }

        // ---------- Elección por versión ----------

        [TestMethod]
        public async Task HighestVersionWins_EvenIfOlderLineWasPublishedLater()
        {
            var found = await FindStable("1.9.0",
                Release("v2.0.0", published: new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc)),
                Release("v1.9.5", published: new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc)));

            Assert.AreEqual("v2.0.0", found?.TagName);
        }

        [TestMethod]
        [DataRow("1.2.3")]
        [DataRow("1.3.0")]
        [DataRow("v1.2.3")]
        public async Task AlreadyUpToDate_ReturnsNull(string current)
        {
            Assert.IsNull(await FindStable(current, Release("v1.2.3")));
        }

        [TestMethod]
        public async Task EmptyList_ReturnsNullWithoutError()
        {
            Assert.IsNull(await FindStable("1.0.0"));
        }

        [TestMethod]
        public async Task HundredReleasesInRandomOrder_PicksTheHighestEligible()
        {
            var versions = Enumerable.Range(1, 100).OrderBy(_ => Guid.NewGuid()).ToList();
            string[] releases = versions.Select(i => Release($"v1.{i}.0")).ToArray();
            releases = releases.Append(Release("v2.0.0-rc.1", prerelease: true)).Append(Release("v3.0.0", draft: true)).ToArray();

            var found = await FindStable("1.0.0", releases);

            Assert.AreEqual("v1.100.0", found?.TagName);
        }

        // ---------- Tags inválidos ----------

        [TestMethod]
        public async Task InvalidTag_IsIgnoredWithTraceWarning()
        {
            using var capture = new TraceCapture();

            var found = await FindStable("0.9.0", Release("v1.0.0"), Release("nightly-2026-11-30"));

            Assert.AreEqual("v1.0.0", found?.TagName);
            StringAssert.Contains(capture.Output, "nightly-2026-11-30");
        }

        [TestMethod]
        public async Task OnlyInvalidTags_MeansNoUpdateNotError()
        {
            using var capture = new TraceCapture();

            Assert.IsNull(await FindStable("0.1.0", Release("nightly-1"), Release("latest")));
        }

        // ---------- Versión actual inválida ----------

        [TestMethod]
        [DataRow("1.2.3.0")]
        [DataRow("")]
        [DataRow("abc")]
        public async Task InvalidCurrentVersion_IsInvalidConfigurationWithoutRequests(string current)
        {
            var handler = ManagerFactory.HandlerWithReleases(Release("v9.0.0"));
            var manager = ManagerFactory.Create(handler, ManagerFactory.CreateInfo(current));

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await manager.FindUpdateAsync());

            Assert.AreEqual(GitHubUpdateFailureReason.InvalidConfiguration, ex.Reason);
            StringAssert.Contains(ex.Message, current);
            Assert.IsEmpty(handler.Requests);
        }

        // ---------- Proveedor de token ----------

        [TestMethod]
        public async Task TokenServiceDown_FindUpdateThrowsTokenUnavailableWithoutRequests()
        {
            var inner = new HttpRequestException("servicio de tokens caído");
            var handler = ManagerFactory.HandlerWithReleases(Release("v9.0.0"));
            var manager = ManagerFactory.Create(handler, ManagerFactory.CreateInfo("1.0.0"), provider: new CountingTokenProvider(inner));

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await manager.FindUpdateAsync());

            Assert.AreEqual(GitHubUpdateFailureReason.TokenUnavailable, ex.Reason);
            Assert.AreSame(inner, ex.InnerException);
            Assert.IsEmpty(handler.Requests);
        }

        // ---------- Cancelación ----------

        [TestMethod]
        public async Task Canceled_ThrowsOperationCanceledException()
        {
            var handler = ManagerFactory.HandlerWithReleases(Release("v1.0.0"));
            var manager = ManagerFactory.Create(handler, ManagerFactory.CreateInfo("0.1.0"));
            using var cts = new CancellationTokenSource();
            await cts.CancelAsync();

            await Assert.ThrowsAsync<OperationCanceledException>(async () => await manager.FindUpdateAsync(cts.Token));
        }

        // ---------- Ruta heredada intacta ----------

        [TestMethod]
        public async Task LegacyCheckForUpdates_StillUsesVersionParserAndDateOrder()
        {
            // La ruta heredada consulta /releases sin per_page.
            string json = GitHubJson.List(
                Release("v1.1.0", published: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)),
                Release("v2.0.0-qa", published: new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc)));
            var handler = new FakeHttpMessageHandler().When(
                "https://api.github.com/repos/o/r/releases",
                _ => FakeHttpMessageHandler.Respond(System.Net.HttpStatusCode.OK, json));
            var manager = ManagerFactory.Create(handler, ManagerFactory.CreateInfo("1.0.0"));

            var release = await manager.CheckForUpdatesAsync();

            Assert.AreEqual("v2.0.0-qa", release?.TagName);
        }
    }
}
