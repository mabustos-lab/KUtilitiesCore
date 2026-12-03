using System.Reflection;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.Interface;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    public sealed class AppUpdateInfoConfigurationTests
    {
        [TestMethod]
        public void SaveChanges_WritesJsonWithoutAnyTokenProperty()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("config", "GitHubRepositoryInfo.json");
            var info = new AppUpdateInfo(path)
            {
                AppVersion = "1.2.3",
                UpdateChannel = "prod",
                AssetPattern = "*.msi"
            };
            info.GitHub.Owner = "mabustos-lab";
            info.GitHub.Repository = "repo";

            info.SaveChanges();
            string json = File.ReadAllText(path);

            Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
            StringAssert.Contains(json, "mabustos-lab");
        }

        [TestMethod]
        public void LoadJson_Legacy2xWithEncryptedToken_IgnoresTokenAndRestoresEverythingElse()
        {
            var info = new AppUpdateInfo();
            const string json = """
            {
              "appVersion": "2.0.0",
              "assetPattern": "*.msi",
              "updateChannel": "QA",
              "gitHub": {
                "encryptedToken": "TEXTO-CIFRADO-HEREDADO",
                "apiUrl": "https://ghe.example.com/api/v3",
                "owner": "o",
                "repository": "r",
                "issueLabels": ["x"]
              }
            }
            """;

            info.LoadJson(json);

            Assert.AreEqual("https://ghe.example.com/api/v3", info.GitHub.API_URL);
            Assert.AreEqual("o", info.GitHub.Owner);
            Assert.AreEqual("r", info.GitHub.Repository);
            Assert.AreEqual("2.0.0", info.AppVersion);
            Assert.AreEqual("*.msi", info.AssetPattern);
            Assert.AreEqual("QA", info.UpdateChannel);
            CollectionAssert.AreEqual(new[] { "x" }, info.GitHub.IssueLabels);
        }

        [TestMethod]
        public void SaveChanges_ThenLoadJson_RoundTripRestoresApiUrl()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("config.json");
            var saved = new AppUpdateInfo(path);
            saved.GitHub.API_URL = "https://ghe.example.com/api/v3";
            saved.GitHub.Owner = "o";
            saved.SaveChanges();

            var loaded = new AppUpdateInfo();
            loaded.LoadJson(File.ReadAllText(path));

            Assert.AreEqual("https://ghe.example.com/api/v3", loaded.GitHub.API_URL);
            Assert.AreEqual("o", loaded.GitHub.Owner);
        }

        [TestMethod]
        public void LoadJson_WithoutApiUrl_KeepsDefaultApiUrl()
        {
            var info = new AppUpdateInfo();

            info.LoadJson("{\"gitHub\":{\"owner\":\"o\",\"repository\":\"r\"}}");

            Assert.AreEqual("https://api.github.com", info.GitHub.API_URL);
        }

        [TestMethod]
        public void Contracts_DoNotExposeTokenMembers()
        {
            Assert.IsNull(typeof(IAppUpdateInfo).GetMethod("GetToken"));
            Assert.IsNull(typeof(IAppUpdateInfo).GetMethod("SetPlaintextToken"));
            Assert.IsNull(typeof(IGitHubRepositoryInfo).GetProperty("EncryptedToken"));
            Assert.IsNull(typeof(GitHubRepositoryInfo).GetProperty("EncryptedToken", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));
            Assert.IsNull(typeof(AppUpdateInfo).GetMethod("GetToken"));
            Assert.IsNull(typeof(AppUpdateInfo).GetMethod("SetPlaintextToken"));
        }
    }
}
