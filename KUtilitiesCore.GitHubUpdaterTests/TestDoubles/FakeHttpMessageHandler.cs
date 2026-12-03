using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;

namespace KUtilitiesCore.GitHubUpdaterTests.TestDoubles
{
    /// <summary>
    /// Registro inmutable de una solicitud recibida por <see cref="FakeHttpMessageHandler"/>.
    /// </summary>
    public sealed record RecordedRequest(
        HttpMethod Method,
        Uri Uri,
        string? Authorization,
        string? Accept,
        string? UserAgent);

    /// <summary>
    /// Manejador HTTP falso: responde por URL o por cola y registra cada solicitud, sin salir a la red.
    /// </summary>
    public sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly ConcurrentQueue<Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> _queue = new();
        private readonly ConcurrentDictionary<string, Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> _byUrl = new();
        private readonly ConcurrentQueue<RecordedRequest> _requests = new();

        /// <summary>Solicitudes recibidas, en orden de llegada.</summary>
        public IReadOnlyList<RecordedRequest> Requests => _requests.ToArray();

        /// <summary>Indica si se llamó a <see cref="HttpMessageHandler.Dispose()"/>.</summary>
        public bool Disposed { get; private set; }

        /// <summary>Respuesta cuando no hay cola ni URL registrada. Por omisión: 404.</summary>
        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Fallback { get; set; }

        /// <summary>Registra una respuesta para una URL absoluta (se compara con <see cref="Uri.AbsoluteUri"/>).</summary>
        public FakeHttpMessageHandler When(string absoluteUrl, Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _byUrl[new Uri(absoluteUrl).AbsoluteUri] = (r, _) => Task.FromResult(responder(r));
            return this;
        }

        /// <summary>Registra una respuesta asíncrona para una URL absoluta.</summary>
        public FakeHttpMessageHandler WhenAsync(string absoluteUrl, Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _byUrl[new Uri(absoluteUrl).AbsoluteUri] = responder;
            return this;
        }

        /// <summary>Encola una respuesta para la siguiente solicitud sin URL registrada.</summary>
        public FakeHttpMessageHandler Enqueue(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _queue.Enqueue((r, _) => Task.FromResult(responder(r)));
            return this;
        }

        /// <summary>Encola una respuesta fija.</summary>
        public FakeHttpMessageHandler Enqueue(HttpStatusCode status, string body = "", string mediaType = "application/json")
            => Enqueue(_ => Respond(status, body, mediaType));

        /// <summary>Encola una excepción que se lanza al enviar.</summary>
        public FakeHttpMessageHandler EnqueueThrow(Exception exception)
        {
            _queue.Enqueue((_, _) => throw exception);
            return this;
        }

        /// <summary>Crea una respuesta con texto.</summary>
        public static HttpResponseMessage Respond(HttpStatusCode status, string body = "", string mediaType = "application/json")
            => new(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, mediaType) };

        /// <summary>Crea una respuesta 200 con bytes y <c>Content-Length</c>.</summary>
        public static HttpResponseMessage RespondBytes(byte[] content)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return response;
        }

        /// <summary>Crea una redirección con <c>Location</c>.</summary>
        public static HttpResponseMessage Redirect(string location, HttpStatusCode status = HttpStatusCode.Found)
        {
            var response = new HttpResponseMessage(status);
            response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
            return response;
        }

        /// <inheritdoc />
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _requests.Enqueue(new RecordedRequest(
                request.Method,
                request.RequestUri!,
                request.Headers.Authorization?.ToString(),
                request.Headers.Accept.Count == 0 ? null : string.Join(",", request.Headers.Accept),
                request.Headers.UserAgent.Count == 0 ? null : request.Headers.UserAgent.ToString()));

            if (_byUrl.TryGetValue(request.RequestUri!.AbsoluteUri, out var byUrl))
                return await byUrl(request, cancellationToken).ConfigureAwait(false);
            if (_queue.TryDequeue(out var queued))
                return await queued(request, cancellationToken).ConfigureAwait(false);
            if (Fallback != null)
                return await Fallback(request, cancellationToken).ConfigureAwait(false);
            return Respond(HttpStatusCode.NotFound, "{}");
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }
}
