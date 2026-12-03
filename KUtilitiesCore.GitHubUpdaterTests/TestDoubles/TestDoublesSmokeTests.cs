using System.Net;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    /// <summary>Pruebas de humo de los dobles de prueba compartidos.</summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class TestDoublesSmokeTests
    {
        [TestMethod]
        public async Task FakeHttpMessageHandler_RespondsByUrlAndQueue_AndRecordsRequests()
        {
            var handler = new FakeHttpMessageHandler()
                .When("https://x.test/a", _ => FakeHttpMessageHandler.Respond(HttpStatusCode.OK, "A"))
                .Enqueue(HttpStatusCode.Accepted, "Q");
            using var client = new HttpClient(handler, disposeHandler: false);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ua/1");
            client.DefaultRequestHeaders.Authorization = new("token", "t1");

            var a = await client.GetAsync("https://x.test/a");
            var q = await client.GetAsync("https://x.test/b");
            var missing = await client.GetAsync("https://x.test/c");

            Assert.AreEqual("A", await a.Content.ReadAsStringAsync());
            Assert.AreEqual(HttpStatusCode.Accepted, q.StatusCode);
            Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.HasCount(3, handler.Requests);
            Assert.AreEqual("token t1", handler.Requests[0].Authorization);
            Assert.AreEqual("ua/1", handler.Requests[0].UserAgent);
        }

        [TestMethod]
        public void TraceCapture_CapturesWhileAlive_AndStopsAfterDispose()
        {
            string output;
            using (var capture = new TraceCapture())
            {
                System.Diagnostics.Trace.WriteLine("hola-captura");
                output = capture.Output;
            }
            System.Diagnostics.Trace.WriteLine("despues");

            StringAssert.Contains(output, "hola-captura");
            Assert.DoesNotContain("despues", output);
        }

        [TestMethod]
        public async Task CountingTokenProvider_ReturnsSequenceAndCounts()
        {
            var provider = new CountingTokenProvider("a", "b");

            Assert.AreEqual("a", await provider.GetTokenAsync());
            Assert.AreEqual("b", await provider.GetTokenAsync());
            Assert.AreEqual("b", await provider.GetTokenAsync());
            Assert.AreEqual(3, provider.Calls);
        }

        [TestMethod]
        public void CountingTokenProvider_WithException_Throws()
        {
            var provider = new CountingTokenProvider(new InvalidOperationException("x"));

            Assert.Throws<InvalidOperationException>(() => provider.GetTokenAsync());
            Assert.AreEqual(1, provider.Calls);
        }

        [TestMethod]
        public void PrefixEncryptionService_RoundTrip_AndFailsWithoutPrefix()
        {
            var service = new PrefixEncryptionService();

            Assert.AreEqual("ENC:abc", service.Encrypt("abc"));
            Assert.AreEqual("abc", service.Decrypt("ENC:abc"));
            Assert.Throws<System.Security.Cryptography.CryptographicException>(() => service.Decrypt("abc"));
        }
    }
}
