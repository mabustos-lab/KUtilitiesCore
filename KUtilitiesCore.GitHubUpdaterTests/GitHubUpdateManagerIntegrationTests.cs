using Microsoft.VisualStudio.TestTools.UnitTesting;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.Interface;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using System.Threading;

namespace KUtilitiesCore.GitHubUpdater.Tests
{
    [TestClass]
    public class GitHubUpdateManagerIntegrationTests
    {
        private class MockAppUpdateInfo : IAppUpdateInfo
        {
            public string AppVersion { get; set; } = "1.0.0";
            public IGitHubRepositoryInfo GitHub { get; } = new GitHubRepositoryInfo();
            public string UpdateChannel { get; set; } = "";
            public string AssetPattern { get; set; } = "*";
            public void LoadJson(string json) { }
            public void SaveChanges() { }
        }

        [TestMethod]
        public async Task CheckForUpdatesAsync_NewVersionAvailable_ReturnsRelease()
        {
            // Arrange: el servicio consulta un manejador falso que devuelve una release con versión superior.
            var info = new MockAppUpdateInfo { AppVersion = "1.0.0" };
            info.GitHub.Owner = "o";
            info.GitHub.Repository = "r";
            string json = GitHubJson.List(GitHubJson.Release("v2.0.0"), GitHubJson.Release("v0.9.0"));
            var handler = new FakeHttpMessageHandler()
                .When("https://api.github.com/repos/o/r/releases", _ => FakeHttpMessageHandler.Respond(HttpStatusCode.OK, json));
            var provider = new InMemoryTokenProvider(null);
            var service = new GitHubUpdateService(info, provider, handler);
            var downloader = new GitHubAssetDownloader(provider, handler);
            var manager = new GitHubUpdateManager(info, service, downloader, new DefaultVersionParser(), new WildcardAssetSelector());

            // Act
            var release = await manager.CheckForUpdatesAsync();

            // Assert
            Assert.IsNotNull(release);
            Assert.AreEqual("v2.0.0", release.TagName);
            Assert.HasCount(1, handler.Requests);
        }

        [TestMethod]
        public async Task CheckForUpdatesAsync_AlreadyUpToDate_ReturnsNull()
        {
            var info = new MockAppUpdateInfo { AppVersion = "2.0.0" };
            info.GitHub.Owner = "o";
            info.GitHub.Repository = "r";
            var handler = new FakeHttpMessageHandler()
                .When("https://api.github.com/repos/o/r/releases", _ => FakeHttpMessageHandler.Respond(HttpStatusCode.OK, GitHubJson.List(GitHubJson.Release("v2.0.0"))));
            var provider = new InMemoryTokenProvider(null);
            var manager = new GitHubUpdateManager(
                info, new GitHubUpdateService(info, provider, handler), new GitHubAssetDownloader(provider, handler),
                new DefaultVersionParser(), new WildcardAssetSelector());

            Assert.IsNull(await manager.CheckForUpdatesAsync());
        }

        [TestMethod]
        public void DefaultVersionParser_ShouldParseCorrectly()
        {
            var parser = new DefaultVersionParser();
            Assert.AreEqual(new Version(1, 2, 3), parser.Parse("v1.2.3-qa"));
            Assert.AreEqual(new Version(2, 0, 0), parser.Parse("2.0.0"));
            Assert.AreEqual("qa", parser.GetChannel("v1.2.3-qa"));
        }

        [TestMethod]
        public void WildcardAssetSelector_ShouldSelectCorrectAsset()
        {
            var selector = new WildcardAssetSelector();
            var assets = new List<GitHubAsset>
            {
                new GitHubAsset { Name = "Setup.exe" },
                new GitHubAsset { Name = "Notes.txt" }
            };

            var selected = selector.Select(assets, "*.exe");
            Assert.IsNotNull(selected);
            Assert.AreEqual("Setup.exe", selected.Name);
        }
    }
}
