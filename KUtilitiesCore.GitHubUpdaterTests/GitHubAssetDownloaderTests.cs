using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.Interface;
using KUtilitiesCore.GitHubUpdaterTests.TestDoubles;

namespace KUtilitiesCore.GitHubUpdaterTests
{
    [TestClass]
    public sealed class GitHubAssetDownloaderTests
    {
        private const string ApiUrl = "https://api.github.com/repos/o/r/releases/assets/42";
        private const string SignedUrl = "https://objects.githubusercontent.com/signed/abc?sig=xyz";
        private static readonly byte[] Content = System.Text.Encoding.UTF8.GetBytes("contenido-del-instalador");

        private static GitHubAsset Asset(string? url = ApiUrl) => new() { Id = 42, Name = "Setup.msi", Url = url };

        private static GitHubAssetDownloader Create(FakeHttpMessageHandler handler, IGitHubTokenProvider? provider = null)
            => new(provider ?? new InMemoryTokenProvider("tok"), handler);

        private static ConcurrentQueue<DownloadProgressEventArgs> Subscribe(GitHubAssetDownloader downloader)
        {
            var events = new ConcurrentQueue<DownloadProgressEventArgs>();
            downloader.DownloadProgress += (_, e) => events.Enqueue(e);
            return events;
        }

        // ---------- Solicitud a la API ----------

        [TestMethod]
        public async Task DownloadAssetAsync_FirstRequestGoesToApiUrlWithOctetStreamAndToken_AndSavesDirectContent()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("Setup.msi");
            Directory.CreateDirectory(dir.Path);
            File.WriteAllText(path, "contenido anterior más largo que el nuevo contenido descargado");
            var handler = new FakeHttpMessageHandler().Enqueue(_ => FakeHttpMessageHandler.RespondBytes(Content));

            await Create(handler).DownloadAssetAsync(Asset(), path);

            var request = handler.Requests.Single();
            Assert.AreEqual(ApiUrl, request.Uri.AbsoluteUri);
            Assert.AreEqual(HttpMethod.Get, request.Method);
            Assert.AreEqual("token tok", request.Authorization);
            StringAssert.Contains(request.Accept, "application/octet-stream");
            Assert.IsFalse(string.IsNullOrWhiteSpace(request.UserAgent));
            CollectionAssert.AreEqual(Content, File.ReadAllBytes(path));
            Assert.IsFalse(handler.Disposed);
        }

        [TestMethod]
        public async Task DownloadAssetAsync_NoToken_SendsWithoutAuthorization()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().Enqueue(_ => FakeHttpMessageHandler.RespondBytes(Content));

            await Create(handler, new InMemoryTokenProvider(null)).DownloadAssetAsync(Asset(), dir.Combine("a.bin").EnsureDirectory());

            Assert.IsNull(handler.Requests.Single().Authorization);
        }

        // ---------- Redirección ----------

        [TestMethod]
        public async Task DownloadAssetAsync_RedirectToOtherHost_FollowsWithoutAuthorization_AndAsksProviderOnce()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("Setup.msi").EnsureDirectory();
            var handler = new FakeHttpMessageHandler()
                .When(ApiUrl, _ => FakeHttpMessageHandler.Redirect(SignedUrl))
                .When(SignedUrl, _ => FakeHttpMessageHandler.RespondBytes(Content));
            var provider = new CountingTokenProvider("tok");

            await Create(handler, provider).DownloadAssetAsync(Asset(), path);

            Assert.HasCount(2, handler.Requests);
            Assert.AreEqual("token tok", handler.Requests[0].Authorization);
            Assert.AreEqual(SignedUrl, handler.Requests[1].Uri.AbsoluteUri);
            Assert.IsNull(handler.Requests[1].Authorization);
            Assert.AreEqual(1, provider.Calls);
            CollectionAssert.AreEqual(Content, File.ReadAllBytes(path));
        }

        [TestMethod]
        [DataRow(HttpStatusCode.MovedPermanently)]
        [DataRow(HttpStatusCode.Found)]
        [DataRow(HttpStatusCode.SeeOther)]
        [DataRow(HttpStatusCode.TemporaryRedirect)]
        [DataRow(HttpStatusCode.PermanentRedirect)]
        public async Task DownloadAssetAsync_AllRedirectCodes_AreFollowed(HttpStatusCode code)
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("a.bin").EnsureDirectory();
            var handler = new FakeHttpMessageHandler()
                .When(ApiUrl, _ => FakeHttpMessageHandler.Redirect(SignedUrl, code))
                .When(SignedUrl, _ => FakeHttpMessageHandler.RespondBytes(Content));

            await Create(handler).DownloadAssetAsync(Asset(), path);

            CollectionAssert.AreEqual(Content, File.ReadAllBytes(path));
        }

        [TestMethod]
        public async Task DownloadAssetAsync_RelativeLocation_IsResolvedAgainstPreviousUrlWithoutAuthorization()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("a.bin").EnsureDirectory();
            var handler = new FakeHttpMessageHandler()
                .When(ApiUrl, _ => FakeHttpMessageHandler.Redirect("/download/42/file"))
                .When("https://api.github.com/download/42/file", _ => FakeHttpMessageHandler.RespondBytes(Content));

            await Create(handler).DownloadAssetAsync(Asset(), path);

            Assert.AreEqual("https://api.github.com/download/42/file", handler.Requests[1].Uri.AbsoluteUri);
            Assert.IsNull(handler.Requests[1].Authorization);
        }

        [TestMethod]
        public async Task DownloadAssetAsync_InsecureRedirect_IsInvalidResponseWithoutRequestingIt()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().When(ApiUrl, _ => FakeHttpMessageHandler.Redirect("http://objects.example.com/x"));
            var events = Subscribe(out var downloader, handler);

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await downloader.DownloadAssetAsync(Asset(), dir.Combine("a.bin").EnsureDirectory()));

            Assert.AreEqual(GitHubUpdateFailureReason.InvalidResponse, ex.Reason);
            StringAssert.Contains(ex.Message, "Redirección");
            Assert.HasCount(1, handler.Requests);
            Assert.AreEqual(DownloadStatus.Failed, events.Last().Status);
        }

        [TestMethod]
        public async Task DownloadAssetAsync_RedirectWithoutLocation_IsInvalidResponse()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().When(ApiUrl, _ => new HttpResponseMessage(HttpStatusCode.Found));

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await Create(handler).DownloadAssetAsync(Asset(), dir.Combine("a.bin").EnsureDirectory()));

            Assert.AreEqual(GitHubUpdateFailureReason.InvalidResponse, ex.Reason);
        }

        [TestMethod]
        public async Task DownloadAssetAsync_FiveRedirects_AreAccepted_SixAreRejected()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("a.bin").EnsureDirectory();
            FakeHttpMessageHandler Chain(int redirects)
            {
                var h = new FakeHttpMessageHandler();
                string current = ApiUrl;
                for (int i = 1; i <= redirects; i++)
                {
                    string next = $"https://cdn{i}.example.com/f";
                    h.When(current, _ => FakeHttpMessageHandler.Redirect(next));
                    current = next;
                }
                h.When(current, _ => FakeHttpMessageHandler.RespondBytes(Content));
                return h;
            }

            await Create(Chain(5)).DownloadAssetAsync(Asset(), path);
            CollectionAssert.AreEqual(Content, File.ReadAllBytes(path));

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await Create(Chain(6)).DownloadAssetAsync(Asset(), path));
            Assert.AreEqual(GitHubUpdateFailureReason.InvalidResponse, ex.Reason);
        }

        // ---------- Argumentos ----------

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("   ")]
        [DataRow("/repos/o/r/releases/assets/42")]
        [DataRow("http://api.github.com/repos/o/r/releases/assets/42")]
        public async Task DownloadAssetAsync_AssetWithoutApiUrl_ThrowsArgumentExceptionWithoutRequests(string? url)
        {
            var handler = new FakeHttpMessageHandler();

            var ex = await Assert.ThrowsAsync<ArgumentException>(
                async () => await Create(handler).DownloadAssetAsync(Asset(url), "x.bin"));

            StringAssert.Contains(ex.Message, "URL de la API");
            Assert.IsEmpty(handler.Requests);
        }

        [TestMethod]
        public async Task DownloadAssetAsync_NullAssetOrBlankDestination_Throw()
        {
            var downloader = Create(new FakeHttpMessageHandler());

            await Assert.ThrowsAsync<ArgumentNullException>(async () => await downloader.DownloadAssetAsync(null!, "x.bin"));
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await downloader.DownloadAssetAsync(Asset(), null!));
            await Assert.ThrowsAsync<ArgumentException>(async () => await downloader.DownloadAssetAsync(Asset(), ""));
        }

        // ---------- Errores ----------

        [TestMethod]
        [DataRow(401, GitHubUpdateFailureReason.Unauthorized)]
        [DataRow(403, GitHubUpdateFailureReason.Forbidden)]
        [DataRow(404, GitHubUpdateFailureReason.NotFound)]
        [DataRow(429, GitHubUpdateFailureReason.RateLimited)]
        [DataRow(500, GitHubUpdateFailureReason.InvalidResponse)]
        public async Task DownloadAssetAsync_HttpErrors_MapToReason_EmitFailedAndLeaveNoFile(int status, GitHubUpdateFailureReason reason)
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("a.bin").EnsureDirectory();
            var handler = new FakeHttpMessageHandler().Enqueue((HttpStatusCode)status, "{}");
            var events = Subscribe(out var downloader, handler);

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await downloader.DownloadAssetAsync(Asset(), path));

            Assert.AreEqual(reason, ex.Reason);
            Assert.AreEqual((HttpStatusCode)status, ex.StatusCode);
            var failed = events.Last();
            Assert.AreEqual(DownloadStatus.Failed, failed.Status);
            Assert.AreSame(ex, failed.Exception);
            Assert.IsFalse(File.Exists(path));
        }

        [TestMethod]
        public async Task DownloadAssetAsync_ProviderThrows_IsTokenUnavailableWithoutRequests()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler();
            var downloader = Create(handler, new CountingTokenProvider(new InvalidOperationException("sin token")));

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await downloader.DownloadAssetAsync(Asset(), dir.Combine("a.bin").EnsureDirectory()));

            Assert.AreEqual(GitHubUpdateFailureReason.TokenUnavailable, ex.Reason);
            Assert.IsEmpty(handler.Requests);
        }

        [TestMethod]
        public async Task DownloadAssetAsync_NetworkException_IsNetwork()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().EnqueueThrow(new HttpRequestException("sin red"));

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(
                async () => await Create(handler).DownloadAssetAsync(Asset(), dir.Combine("a.bin").EnsureDirectory()));

            Assert.AreEqual(GitHubUpdateFailureReason.Network, ex.Reason);
        }

        [TestMethod]
        public async Task DownloadAssetAsync_ConnectionCutMidway_IsNetworkAndPartialFileIsDeleted()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("a.bin").EnsureDirectory();
            var handler = new FakeHttpMessageHandler().Enqueue(_ => StreamResponse(new CutStream(new byte[100_000], cutAfter: 40_000)));
            var events = Subscribe(out var downloader, handler);

            var ex = await Assert.ThrowsAsync<GitHubUpdateException>(async () => await downloader.DownloadAssetAsync(Asset(), path));

            Assert.AreEqual(GitHubUpdateFailureReason.Network, ex.Reason);
            Assert.IsInstanceOfType<IOException>(ex.InnerException);
            Assert.IsFalse(File.Exists(path), "El archivo parcial debe borrarse antes de propagar el error.");
            Assert.AreEqual(DownloadStatus.Failed, events.Last().Status);
        }

        [TestMethod]
        public async Task DownloadAssetAsync_CanceledWhileReading_EmitsFailed_DeletesFile_AndThrowsOperationCanceled()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("a.bin").EnsureDirectory();
            var blocked = new TaskCompletionSource();
            var handler = new FakeHttpMessageHandler().Enqueue(_ => StreamResponse(new BlockingStream(new byte[10_000], blocked)));
            var events = Subscribe(out var downloader, handler);
            using var cts = new CancellationTokenSource();

            var task = downloader.DownloadAssetAsync(Asset(), path, cts.Token);
            await blocked.Task;
            await cts.CancelAsync();

            await Assert.ThrowsAsync<OperationCanceledException>(async () => await task);
            Assert.AreEqual(DownloadStatus.Failed, events.Last().Status);
            Assert.IsFalse(File.Exists(path));
        }

        [TestMethod]
        public async Task DownloadAssetAsync_DestinationFolderMissing_PropagatesFileSystemExceptionUnwrapped()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().Enqueue(_ => FakeHttpMessageHandler.RespondBytes(Content));
            var events = Subscribe(out var downloader, handler);

            await Assert.ThrowsAsync<DirectoryNotFoundException>(
                async () => await downloader.DownloadAssetAsync(Asset(), dir.Combine("no-existe", "a.bin")));

            Assert.AreEqual(DownloadStatus.Failed, events.Last().Status);
        }

        // ---------- Eventos, volumen y concurrencia ----------

        [TestMethod]
        public async Task DownloadAssetAsync_EmitsWaitDownloadingDownloadedInOrder()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().Enqueue(_ => FakeHttpMessageHandler.RespondBytes(Content));
            var events = Subscribe(out var downloader, handler);

            await downloader.DownloadAssetAsync(Asset(), dir.Combine("a.bin").EnsureDirectory());

            var statuses = events.Select(e => e.Status).ToList();
            Assert.AreEqual(DownloadStatus.Wait, statuses.First());
            Assert.AreEqual(DownloadStatus.Downloaded, statuses.Last());
            Assert.AreEqual(100, events.Last().Progress);
            Assert.IsTrue(statuses.Skip(1).Take(statuses.Count - 2).All(s => s == DownloadStatus.Downloading));
        }

        [TestMethod]
        public async Task DownloadAssetAsync_50MB_IsIdenticalAndProgressNeverDecreases()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("big.bin").EnsureDirectory();
            var big = new byte[50 * 1024 * 1024];
            new Random(42).NextBytes(big);
            var handler = new FakeHttpMessageHandler().Enqueue(_ => FakeHttpMessageHandler.RespondBytes(big));
            var events = Subscribe(out var downloader, handler);

            await downloader.DownloadAssetAsync(Asset(), path);

            CollectionAssert.AreEqual(SHA256.HashData(big), SHA256.HashData(File.ReadAllBytes(path)));
            int last = -1;
            foreach (var e in events.Where(e => e.Status == DownloadStatus.Downloading))
            {
                Assert.IsGreaterThanOrEqualTo(last, e.Progress);
                last = e.Progress;
            }
            Assert.AreEqual(DownloadStatus.Downloaded, events.Last().Status);
        }

        [TestMethod]
        public async Task DownloadAssetAsync_TwoParallelDownloads_EachFileHasItsContent()
        {
            using var dir = new TempDirectory();
            Directory.CreateDirectory(dir.Path);
            string urlA = "https://api.github.com/repos/o/r/releases/assets/1";
            string urlB = "https://api.github.com/repos/o/r/releases/assets/2";
            byte[] a = Enumerable.Repeat((byte)'A', 300_000).ToArray();
            byte[] b = Enumerable.Repeat((byte)'B', 200_000).ToArray();
            var handler = new FakeHttpMessageHandler()
                .WhenAsync(urlA, async (_, _) => { await Task.Delay(30); return FakeHttpMessageHandler.RespondBytes(a); })
                .WhenAsync(urlB, async (_, _) => { await Task.Delay(10); return FakeHttpMessageHandler.RespondBytes(b); });
            var downloader = Create(handler);

            await Task.WhenAll(
                downloader.DownloadAssetAsync(Asset(urlA), dir.Combine("a.bin")),
                downloader.DownloadAssetAsync(Asset(urlB), dir.Combine("b.bin")));

            CollectionAssert.AreEqual(a, File.ReadAllBytes(dir.Combine("a.bin")));
            CollectionAssert.AreEqual(b, File.ReadAllBytes(dir.Combine("b.bin")));
        }

        // ---------- Ruta heredada ----------

        [TestMethod]
        public async Task DownloadAsync_Legacy_SendsTokenOnFirstRequestOnly_AndFollowsRedirect()
        {
            using var dir = new TempDirectory();
            string path = dir.Combine("a.bin").EnsureDirectory();
            const string browser = "https://github.com/o/r/releases/download/v1/Setup.msi";
            var handler = new FakeHttpMessageHandler()
                .When(browser, _ => FakeHttpMessageHandler.Redirect(SignedUrl))
                .When(SignedUrl, _ => FakeHttpMessageHandler.RespondBytes(Content));

            await Create(handler).DownloadAsync(browser, path);

            Assert.AreEqual("token tok", handler.Requests[0].Authorization);
            Assert.IsNull(handler.Requests[1].Authorization);
            CollectionAssert.AreEqual(Content, File.ReadAllBytes(path));
        }

        [TestMethod]
        public async Task DownloadAsync_Legacy_NoToken_OmitsAuthorization()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().Enqueue(_ => FakeHttpMessageHandler.RespondBytes(Content));

            await Create(handler, new InMemoryTokenProvider(null)).DownloadAsync(
                "https://github.com/o/r/releases/download/v1/Setup.msi", dir.Combine("a.bin").EnsureDirectory());

            Assert.IsNull(handler.Requests.Single().Authorization);
        }

        [TestMethod]
        public async Task DownloadAsync_Legacy_FailureIsReportedByEventAndDoesNotThrow()
        {
            using var dir = new TempDirectory();
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.Unauthorized, "{}");
            var events = Subscribe(out var downloader, handler);

            await downloader.DownloadAsync("https://github.com/o/r/releases/download/v1/Setup.msi", dir.Combine("a.bin").EnsureDirectory());

            Assert.AreEqual(DownloadStatus.Failed, events.Last().Status);
            Assert.IsNotNull(events.Last().Exception);
        }

        // ---------- GitHubAsset.Url ----------

        [TestMethod]
        public async Task GitHubAsset_Url_IsDeserializedFromRealApiJson()
        {
            const string json = """
            [{
              "id": 1, "tag_name": "v1.0.0", "name": "v1.0.0", "draft": false, "prerelease": false,
              "created_at": "2026-11-01T00:00:00Z", "published_at": "2026-11-01T00:00:00Z",
              "assets": [{
                "url": "https://api.github.com/repos/o/r/releases/assets/42",
                "id": 42, "name": "Setup.msi", "content_type": "application/octet-stream", "size": 1234,
                "browser_download_url": "https://github.com/o/r/releases/download/v1.0.0/Setup.msi"
              }]
            }]
            """;
            var info = new AppUpdateInfo();
            info.GitHub.Owner = "o";
            info.GitHub.Repository = "r";
            var handler = new FakeHttpMessageHandler().Enqueue(HttpStatusCode.OK, json);

            var releases = await new GitHubUpdateService(info, new InMemoryTokenProvider(null), handler).GetReleasesAsync();

            var asset = releases.Single().Assets!.Single();
            Assert.AreEqual("https://api.github.com/repos/o/r/releases/assets/42", asset.Url);
            Assert.AreEqual("https://github.com/o/r/releases/download/v1.0.0/Setup.msi", asset.BrowserDownloadUrl);
            Assert.AreEqual(42, asset.Id);
        }

        // ---------- Utilidades de prueba ----------

        private static ConcurrentQueue<DownloadProgressEventArgs> Subscribe(out GitHubAssetDownloader downloader, FakeHttpMessageHandler handler)
        {
            downloader = Create(handler);
            return Subscribe(downloader);
        }

        private static HttpResponseMessage StreamResponse(Stream stream)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return response;
        }

        /// <summary>Entrega <c>cutAfter</c> bytes y luego lanza <see cref="IOException"/> (corte de conexión).</summary>
        private sealed class CutStream : Stream
        {
            private readonly byte[] _data;
            private readonly int _cutAfter;
            private int _position;

            public CutStream(byte[] data, int cutAfter) { _data = data; _cutAfter = cutAfter; }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            public override int Read(byte[] buffer, int offset, int count) => ReadCore(buffer.AsSpan(offset, count));

            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
                => new(ReadCore(buffer.Span));

            private int ReadCore(Span<byte> destination)
            {
                if (_position >= _cutAfter)
                    throw new IOException("Conexión cortada.");
                int n = Math.Min(Math.Min(destination.Length, 8192), _cutAfter - _position);
                _data.AsSpan(_position, n).CopyTo(destination);
                _position += n;
                return n;
            }
        }

        /// <summary>Entrega un bloque y luego espera indefinidamente hasta que se cancele.</summary>
        private sealed class BlockingStream : Stream
        {
            private readonly byte[] _data;
            private readonly TaskCompletionSource _blocked;
            private bool _first = true;

            public BlockingStream(byte[] data, TaskCompletionSource blocked) { _data = data; _blocked = blocked; }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                if (_first)
                {
                    _first = false;
                    int n = Math.Min(buffer.Length, _data.Length);
                    _data.AsMemory(0, n).CopyTo(buffer);
                    return n;
                }

                _blocked.TrySetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return 0;
            }
        }
    }

    internal static class PathTestExtensions
    {
        /// <summary>Crea la carpeta contenedora de la ruta y devuelve la misma ruta.</summary>
        public static string EnsureDirectory(this string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return path;
        }
    }
}
