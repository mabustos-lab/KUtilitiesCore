using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.Interface;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;
using static KUtilitiesCore.GitHubUpdaterTests.TestDoubles.GitHubJson;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    /// <summary>
    /// Verifica que ni el token ni su texto cifrado aparecen en mensajes, <c>Exception.ToString()</c>,
    /// <c>UpdateCheckResult</c>, eventos de progreso ni en la salida de <c>Trace</c>.
    /// </summary>
    [TestClass]
    [DoNotParallelize] // Captura Trace, cuyos escuchas son globales.
    public sealed class TokenLeakTests
    {
        private const string Sentinel = "ghp_SENTINEL_0123456789";
        private const string ForeignCipher = "CIPHER-TEXT-FROM-ANOTHER-USER";
        private const string SumsUrl = "https://api.github.com/repos/o/r/releases/assets/2";
        private const string InstallerUrl = "https://api.github.com/repos/o/r/releases/assets/1";
        private static readonly byte[] Installer = System.Text.Encoding.UTF8.GetBytes("instalador");

        private static void AssertClean(string where, string? text)
        {
            if (text == null) return;
            Assert.DoesNotContain(Sentinel, text, $"El token apareció en: {where}");
            Assert.DoesNotContain(PrefixEncryptionService.Prefix + Sentinel, text, $"El texto cifrado apareció en: {where}");
            Assert.DoesNotContain(ForeignCipher, text, $"El texto cifrado ajeno apareció en: {where}");
        }

        private static void AssertException(string where, Exception? ex)
        {
            while (ex != null)
            {
                AssertClean(where + " (Message)", ex.Message);
                AssertClean(where + " (ToString)", ex.ToString());
                ex = ex.InnerException;
            }
        }

        private static GitHubRelease Release() => new()
        {
            TagName = "v2.0.0",
            Assets = new List<GitHubAsset>
            {
                new() { Id = 1, Name = "Setup.msi", Url = InstallerUrl },
                new() { Id = 2, Name = "SHA256SUMS.txt", Url = SumsUrl }
            }
        };

        private static HttpResponseMessage Status(HttpStatusCode code, bool rateLimit = false)
        {
            var response = FakeHttpMessageHandler.Respond(code, "{\"message\":\"x\"}");
            if (rateLimit) response.Headers.TryAddWithoutValidation("x-ratelimit-remaining", "0");
            return response;
        }

        public static IEnumerable<object[]> Failures => new[]
        {
            new object[] { 401, false },
            new object[] { 403, false },
            new object[] { 403, true },
            new object[] { 404, false },
            new object[] { 429, true },
            new object[] { 500, false },
        };

        [TestMethod]
        [DynamicData(nameof(Failures))]
        public async Task HttpFailures_NeverLeakTheToken_AcrossQueriesAndDownloads(int status, bool rateLimit)
        {
            using var capture = new TraceCapture();
            using var dir = new TempDirectory();
            string path = dir.Combine("Setup.msi").EnsureDirectory();
            var provider = new InMemoryTokenProvider(Sentinel);
            var events = new ConcurrentQueue<DownloadProgressEventArgs>();

            // Consulta con TryCheck.
            var h1 = new FakeHttpMessageHandler().WithFallback(_ => Status((HttpStatusCode)status, rateLimit));
            var info = ManagerFactory.CreateInfo("1.0.0");
            var manager = ManagerFactory.Create(h1, info, new GitHubUpdateOptions { RequireChecksum = true }, provider);
            manager.DownloadProgress += (_, e) => events.Enqueue(e);
            var result = await manager.TryCheckForUpdatesAsync();
            Assert.AreEqual(UpdateCheckStatus.Failed, result.Status);
            AssertException("TryCheck.Error", result.Error);
            AssertClean("TryCheck.Result", result.FailureReason + " " + result.StatusCode);

            // Consulta que lanza.
            var ex1 = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await manager.FindUpdateAsync());
            AssertException("FindUpdateAsync", ex1);

            // Descarga que lanza (con integridad exigida: falla al leer SHA256SUMS.txt).
            var ex2 = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await manager.DownloadReleaseAssetAsync(Release(), path));
            AssertException("DownloadReleaseAssetAsync", ex2);

            // Descarga directa por la API.
            var downloader = new GitHubAssetDownloader(provider, h1);
            downloader.DownloadProgress += (_, e) => events.Enqueue(e);
            var ex3 = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await downloader.DownloadAssetAsync(Release().Assets![0], path));
            AssertException("DownloadAssetAsync", ex3);

            // Ruta heredada: informa por evento.
            await manager.DownloadUpdateAsync(Release(), path);

            foreach (var e in events)
                AssertException("DownloadProgress", e.Exception);
            AssertClean("Trace", capture.Output);
        }

        [TestMethod]
        public async Task NetworkFailure_NeverLeaksTheToken()
        {
            using var capture = new TraceCapture();
            var handler = new FakeHttpMessageHandler().WithFallback(_ => throw new HttpRequestException("sin red"));
            var manager = ManagerFactory.Create(handler, ManagerFactory.CreateInfo("1.0.0"), provider: new InMemoryTokenProvider(Sentinel));

            var result = await manager.TryCheckForUpdatesAsync();

            Assert.AreEqual(GitHubUpdateFailureReason.Network, result.FailureReason);
            AssertException("TryCheck.Error", result.Error);
            AssertClean("Trace", capture.Output);
        }

        [TestMethod]
        public async Task IntegrityFailure_NeverLeaksTheToken()
        {
            using var capture = new TraceCapture();
            using var dir = new TempDirectory();
            string path = dir.Combine("Setup.msi").EnsureDirectory();
            var handler = new FakeHttpMessageHandler()
                .When(SumsUrl, _ => FakeHttpMessageHandler.Respond(HttpStatusCode.OK, new string('0', 64) + "  Setup.msi\n", "text/plain"))
                .When(InstallerUrl, _ => FakeHttpMessageHandler.RespondBytes(Installer));
            var events = new ConcurrentQueue<DownloadProgressEventArgs>();
            var manager = ManagerFactory.Create(handler, ManagerFactory.CreateInfo("1.0.0", pattern: "*.msi"),
                new GitHubUpdateOptions { RequireChecksum = true }, new InMemoryTokenProvider(Sentinel));
            manager.DownloadProgress += (_, e) => events.Enqueue(e);

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await manager.DownloadReleaseAssetAsync(Release(), path));

            Assert.AreEqual(GitHubUpdateFailureReason.IntegrityFailure, ex.Reason);
            AssertException("IntegrityFailure", ex);
            foreach (var e in events) AssertException("DownloadProgress", e.Exception);
            AssertClean("Trace", capture.Output);
        }

        [TestMethod]
        public async Task ProviderFailures_NeverLeakTheTokenNorTheCipherText()
        {
            using var capture = new TraceCapture();
            using var dir = new TempDirectory();

            // 1) El proveedor lanza una excepción.
            var failing = new CountingTokenProvider(new InvalidOperationException("servicio caído"));
            var m1 = ManagerFactory.Create(new FakeHttpMessageHandler(), ManagerFactory.CreateInfo("1.0.0"), provider: failing);
            var r1 = await m1.TryCheckForUpdatesAsync();
            Assert.AreEqual(GitHubUpdateFailureReason.TokenUnavailable, r1.FailureReason);
            AssertException("provider throws", r1.Error);

            // 2) El archivo cifrado no se puede descifrar (lo cifró otro usuario).
            string tokenFile = dir.Combine("token.bin");
            Directory.CreateDirectory(dir.Path);
            File.WriteAllText(tokenFile, ForeignCipher);
            var undecryptable = new EncryptedFileTokenProvider(new PrefixEncryptionService(), tokenFile);
            var m2 = ManagerFactory.Create(new FakeHttpMessageHandler(), ManagerFactory.CreateInfo("1.0.0"), provider: undecryptable);
            var r2 = await m2.TryCheckForUpdatesAsync();
            Assert.AreEqual(GitHubUpdateFailureReason.TokenUnavailable, r2.FailureReason);
            AssertException("undecryptable token", r2.Error);

            // 3) Un token válido guardado cifrado: la consulta funciona y nada se filtra.
            var good = new EncryptedFileTokenProvider(new PrefixEncryptionService(), dir.Combine("ok.bin"));
            good.SetToken(Sentinel);
            var h3 = new FakeHttpMessageHandler().WithFallback(_ => Status(HttpStatusCode.Unauthorized));
            var r3 = await ManagerFactory.Create(h3, ManagerFactory.CreateInfo("1.0.0"), provider: good).TryCheckForUpdatesAsync();
            Assert.AreEqual(GitHubUpdateFailureReason.Unauthorized, r3.FailureReason);
            Assert.AreEqual("token " + Sentinel, h3.Requests.Single().Authorization);
            AssertException("encrypted provider", r3.Error);

            AssertClean("Trace", capture.Output);
        }

        [TestMethod]
        public async Task ProviderThatLeaksIntoItsOwnMessage_IsNotOurResponsibility_ButLibraryMessageStaysClean()
        {
            // La biblioteca nunca añade el token a sus mensajes, aunque el proveedor falle.
            var provider = new CountingTokenProvider(new HttpRequestException("proveedor"));
            var service = new GitHubUpdateService(ManagerFactory.CreateInfo(), provider, new FakeHttpMessageHandler());

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await service.GetReleasesAsync());

            Assert.DoesNotContain("token " + Sentinel, ex.Message);
            Assert.AreEqual("No se pudo obtener el token de GitHub del proveedor configurado.", ex.Message);
        }

        [TestMethod]
        public void ConfigurationJson_NeverContainsTheToken()
        {
            using var dir = new TempDirectory();
            var info = new AppUpdateInfo(dir.Combine("config.json"));
            info.GitHub.Owner = "o";
            info.SaveChanges();

            string json = File.ReadAllText(dir.Combine("config.json"));

            AssertClean("config.json", json);
            Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal static class FakeHandlerExtensions
    {
        /// <summary>Define la respuesta por omisión de cualquier solicitud.</summary>
        public static FakeHttpMessageHandler WithFallback(this FakeHttpMessageHandler handler, Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            handler.Fallback = (r, _) => Task.FromResult(responder(r));
            return handler;
        }
    }
}
