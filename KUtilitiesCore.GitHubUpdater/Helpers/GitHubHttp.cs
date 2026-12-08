using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using KUtilitiesCore.GitHubUpdater.Interface;

namespace KUtilitiesCore.GitHubUpdater.Helpers
{
    /// <summary>
    /// Lógica HTTP compartida por el servicio de releases y el descargador: obtención del token, solicitud y
    /// traducción de fallas a <see cref="GitHubUpdateException"/>. Los mensajes están en español y nunca incluyen
    /// el token, su texto cifrado ni URLs con parámetros de consulta.
    /// </summary>
    internal static class GitHubHttp
    {
        public const string UserAgent = "KUtilitiesCore-Updater";

        /// <summary>
        /// Pide el token al proveedor, una vez por operación. Una falla del proveedor es
        /// <see cref="GitHubUpdateFailureReason.TokenUnavailable"/>; la cancelación del llamador se propaga.
        /// </summary>
        /// <returns>El token, o <c>null</c> para el acceso anónimo (nulo, vacío o solo espacios).</returns>
        public static async Task<string?> AcquireTokenAsync(IGitHubTokenProvider provider, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string? token;
            try
            {
                token = await provider.GetTokenAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new GitHubUpdateException(
                    GitHubUpdateFailureReason.TokenUnavailable,
                    "No se pudo obtener el token de GitHub del proveedor configurado.",
                    null,
                    ex);
            }

            return string.IsNullOrWhiteSpace(token) ? null : token;
        }

        /// <summary>
        /// Crea el cliente HTTP de una operación: sobre el manejador inyectado (que no se libera) o sobre uno propio
        /// sin redirección automática (que se libera con el cliente).
        /// </summary>
        public static HttpClient CreateClient(HttpMessageHandler? injected)
        {
            if (injected != null)
                return new HttpClient(injected, disposeHandler: false);

            return new HttpClient(
                new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(15),
                    PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5)
                },
                disposeHandler: true);
        }

        /// <summary>
        /// Crea una solicitud con <c>User-Agent</c>, <c>Accept</c> y, solo si hay token y el URI es <c>https</c>,
        /// <c>Authorization</c>.
        /// </summary>
        /// <remarks>
        /// Es la última barrera antes de la red: el token no viaja sin cifrar aunque una ruta reciba una URL
        /// <c>http</c>; en ese caso la solicitud es anónima.
        /// </remarks>
        public static HttpRequestMessage CreateRequest(HttpMethod method, Uri uri, string? token, string? accept)
        {
            var request = new HttpRequestMessage(method, uri);
            request.Headers.UserAgent.ParseAdd(UserAgent);
            if (accept != null)
                request.Headers.Accept.ParseAdd(accept);
            if (!string.IsNullOrWhiteSpace(token) && uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps)
                request.Headers.Authorization = new AuthenticationHeaderValue("token", token);
            return request;
        }

        /// <summary>
        /// Envía la solicitud traduciendo las fallas de transporte: red (<see cref="GitHubUpdateFailureReason.Network"/>)
        /// y tiempo de espera (<see cref="GitHubUpdateFailureReason.Timeout"/>). La cancelación del llamador se propaga.
        /// </summary>
        public static async Task<HttpResponseMessage> SendAsync(
            HttpClient client,
            HttpRequestMessage request,
            HttpCompletionOption completionOption,
            CancellationToken cancellationToken)
        {
            try
            {
                return await client.SendAsync(request, completionOption, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw Timeout(ex);
            }
            catch (HttpRequestException ex)
            {
                throw Network(ex);
            }
        }

        /// <summary>Crea la excepción de red.</summary>
        public static GitHubUpdateException Network(Exception inner)
            => new(GitHubUpdateFailureReason.Network, "No se pudo comunicar con GitHub: error de red.", null, inner);

        /// <summary>Crea la excepción de tiempo de espera.</summary>
        public static GitHubUpdateException Timeout(Exception inner)
            => new(GitHubUpdateFailureReason.Timeout, "La solicitud a GitHub excedió el tiempo de espera.", null, inner);

        /// <summary>
        /// Lee el cuerpo como texto traduciendo las fallas de lectura de red.
        /// </summary>
        public static async Task<string> ReadStringAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            try
            {
                return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw Timeout(ex);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is IOException)
            {
                throw Network(ex);
            }
        }

        /// <summary>
        /// Traduce una respuesta no exitosa a <see cref="GitHubUpdateException"/>.
        /// </summary>
        /// <returns>La excepción, o <c>null</c> si la respuesta fue exitosa.</returns>
        public static GitHubUpdateException? CreateFailure(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode)
                return null;

            HttpStatusCode status = response.StatusCode;
            int code = (int)status;

            if (status == HttpStatusCode.Unauthorized)
            {
                return new GitHubUpdateException(
                    GitHubUpdateFailureReason.Unauthorized,
                    "GitHub rechazó las credenciales (401). Verifique que el token sea válido, no haya expirado y tenga acceso al repositorio.",
                    status);
            }

            if (code == 429 || (status == HttpStatusCode.Forbidden && IsRateLimited(response)))
            {
                return new GitHubUpdateException(
                    GitHubUpdateFailureReason.RateLimited,
                    "Se alcanzó el límite de solicitudes de la API de GitHub. Intente de nuevo más tarde.",
                    status);
            }

            if (status == HttpStatusCode.Forbidden)
            {
                return new GitHubUpdateException(
                    GitHubUpdateFailureReason.Forbidden,
                    "GitHub denegó el acceso (403). El token no tiene permiso de lectura sobre el contenido del repositorio.",
                    status);
            }

            if (status == HttpStatusCode.NotFound)
            {
                return new GitHubUpdateException(
                    GitHubUpdateFailureReason.NotFound,
                    "No se encontró el recurso en GitHub (404). Verifique propietario, repositorio y que el token tenga acceso al repositorio privado.",
                    status);
            }

            return new GitHubUpdateException(
                GitHubUpdateFailureReason.InvalidResponse,
                $"GitHub devolvió una respuesta inesperada ({code}).",
                status);
        }

        private static bool IsRateLimited(HttpResponseMessage response)
        {
            if (response.Headers.Contains("Retry-After"))
                return true;

            return response.Headers.TryGetValues("x-ratelimit-remaining", out var values)
                && values.Any(v => v.Trim() == "0");
        }
    }
}
