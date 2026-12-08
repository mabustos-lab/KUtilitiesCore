using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.Interface;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace KUtilitiesCore.GitHubUpdater.AssetDownloader
{
    /// <summary>
    /// Descarga assets de GitHub, incluidos los de repositorios privados. El token se obtiene de un
    /// <see cref="IGitHubTokenProvider"/> una vez por descarga y solo viaja en la primera solicitud: las
    /// redirecciones (por ejemplo, a una URL prefirmada de otro host) se siguen por separado y sin <c>Authorization</c>.
    /// Reporta el progreso y el estado mediante <see cref="DownloadProgress"/>.
    /// </summary>
    /// <remarks>
    /// Una instancia admite descargas simultáneas a rutas distintas: no guarda estado mutable entre ellas. El evento
    /// <see cref="DownloadProgress"/> se dispara en el hilo de la continuación de la descarga, por lo que la
    /// interfaz de usuario debe hacer el cambio de hilo. La URL prefirmada es una credencial temporal y nunca se
    /// escribe en mensajes ni en <c>Trace</c>.
    /// </remarks>
    /// <example>
    /// <code>
    /// var descargador = new GitHubAssetDownloader(new InMemoryTokenProvider(token));
    /// descargador.DownloadProgress += (s, e) =&gt; Console.WriteLine($"{e.Status} {e.Progress}%");
    /// await descargador.DownloadAssetAsync(asset, @"C:\Temp\Setup.msi");
    /// </code>
    /// </example>
    public class GitHubAssetDownloader
    {
        private const int MaxRedirects = 5;
        private const int BufferSize = 81920;
        private const string OctetStream = "application/octet-stream";

        private readonly IGitHubTokenProvider _tokenProvider;
        private readonly HttpMessageHandler? _httpMessageHandler;

        /// <summary>
        /// Inicializa una nueva instancia de <see cref="GitHubAssetDownloader"/>.
        /// </summary>
        /// <param name="tokenProvider">Proveedor del token de GitHub, consultado en cada descarga.</param>
        /// <param name="httpMessageHandler">
        /// Manejador HTTP opcional (por ejemplo, un doble de pruebas). No se libera. Con <c>null</c> se usa uno propio
        /// sin redirección automática. Debe tener <c>AllowAutoRedirect = false</c>.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="tokenProvider"/> es <c>null</c>.</exception>
        /// <exception cref="ArgumentException">El manejador tiene la redirección automática activada.</exception>
        public GitHubAssetDownloader(IGitHubTokenProvider tokenProvider, HttpMessageHandler? httpMessageHandler = null)
        {
            _tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
            HttpHandlerGuard.EnsureNoAutoRedirect(httpMessageHandler, nameof(httpMessageHandler));
            _httpMessageHandler = httpMessageHandler;
        }

        /// <summary>
        /// Evento que se dispara para reportar el progreso y estado de la descarga.
        /// </summary>
        public event EventHandler<DownloadProgressEventArgs>? DownloadProgress;

        /// <summary>
        /// Invoca el evento <see cref="DownloadProgress"/> con el progreso, estado y excepción (si existe).
        /// </summary>
        /// <param name="progress">Porcentaje de progreso (0-100).</param>
        /// <param name="status">Estado de la descarga.</param>
        /// <param name="ex">Excepción ocurrida, si aplica.</param>
        private void OnProgresoDescarga(int progress, DownloadStatus status, Exception? ex)
        {
            DownloadProgress?.Invoke(
            this,
            DownloadProgressEventArgs
                .Create(status, progress, ex));
        }

        /// <summary>
        /// Descarga un asset por el endpoint de la API de GitHub (<see cref="GitHubAsset.Url"/>) con
        /// <c>Accept: application/octet-stream</c> y lo guarda en la ruta de destino, sobrescribiéndola.
        /// </summary>
        /// <remarks>
        /// Es la única forma que funciona con repositorios privados. Ante una falla o cancelación posterior a la
        /// creación del archivo, este se borra antes de propagar el error. Se emite <c>Failed</c> con la excepción
        /// antes de propagarla.
        /// </remarks>
        /// <param name="asset">Asset de la release; debe traer la URL de la API.</param>
        /// <param name="destinationPath">Ruta local del archivo.</param>
        /// <param name="cancellationToken">Token de cancelación; se propaga como <see cref="OperationCanceledException"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="asset"/> o <paramref name="destinationPath"/> es <c>null</c>.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="destinationPath"/> es vacío, o el asset no tiene una URL de la API absoluta <c>https</c>.
        /// No se envía ninguna solicitud.
        /// </exception>
        /// <exception cref="GitHubUpdateException">La descarga falló; <see cref="GitHubUpdateException.Reason"/> indica la causa.</exception>
        /// <exception cref="IOException">No se puede crear o escribir el destino (sin envolver).</exception>
        /// <exception cref="UnauthorizedAccessException">Sin permisos sobre el destino (sin envolver).</exception>
        public async Task DownloadAssetAsync(
            GitHubAsset asset,
            string destinationPath,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(asset);
            ArgumentException.ThrowIfNullOrEmpty(destinationPath);
            Uri uri = RequireApiUrl(asset);

            OnProgresoDescarga(0, DownloadStatus.Wait, null);
            try
            {
                string? token = await GitHubHttp.AcquireTokenAsync(_tokenProvider, cancellationToken).ConfigureAwait(false);
                await DownloadCoreAsync(uri, destinationPath, OctetStream, token, cancellationToken).ConfigureAwait(false);
                OnProgresoDescarga(100, DownloadStatus.Downloaded, null);
            }
            catch (Exception ex)
            {
                OnProgresoDescarga(0, DownloadStatus.Failed, ex);
                throw;
            }
        }

        /// <summary>
        /// Descarga un asset a un archivo temporal de la misma carpeta, lo verifica y solo entonces lo mueve al
        /// destino y emite <see cref="DownloadStatus.Downloaded"/>.
        /// </summary>
        /// <remarks>
        /// El destino nunca contiene un archivo sin verificar y un archivo previo se conserva si algo falla. Ante
        /// cualquier excepción (descarga, verificación, cancelación o movimiento) se borra el temporal, se emite
        /// <see cref="DownloadStatus.Failed"/> y se propaga. La verificación la define el llamador.
        /// </remarks>
        /// <param name="asset">Asset con la URL de la API.</param>
        /// <param name="destinationPath">Ruta final del archivo.</param>
        /// <param name="verifyAsync">Verificación sobre la ruta temporal; lanza si el archivo no es válido.</param>
        /// <param name="cancellationToken">Token de cancelación.</param>
        internal async Task DownloadVerifiedAsync(
            GitHubAsset asset,
            string destinationPath,
            Func<string, CancellationToken, Task> verifyAsync,
            CancellationToken cancellationToken)
        {
            Uri uri = RequireApiUrl(asset);
            string temporaryPath = destinationPath + "." + Guid.NewGuid().ToString("N") + ".part";

            OnProgresoDescarga(0, DownloadStatus.Wait, null);
            try
            {
                string? token = await GitHubHttp.AcquireTokenAsync(_tokenProvider, cancellationToken).ConfigureAwait(false);
                await DownloadCoreAsync(uri, temporaryPath, OctetStream, token, cancellationToken).ConfigureAwait(false);
                await verifyAsync(temporaryPath, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporaryPath, destinationPath, overwrite: true);
                OnProgresoDescarga(100, DownloadStatus.Downloaded, null);
            }
            catch (Exception ex)
            {
                TryDelete(temporaryPath);
                OnProgresoDescarga(0, DownloadStatus.Failed, ex);
                throw;
            }
        }

        /// <summary>
        /// Descarga un archivo desde la URL especificada y lo guarda en la ruta de destino.
        /// Ruta heredada: no lanza; informa las fallas con <see cref="DownloadStatus.Failed"/>.
        /// </summary>
        /// <remarks>
        /// El token solo viaja en la primera solicitud y solo si la URL es <c>https</c>; con otro esquema la
        /// descarga es anónima (el proveedor se consulta igual). Las redirecciones <c>https</c> se siguen sin él.
        /// Sin token no se envía <c>Authorization</c>.
        /// </remarks>
        /// <param name="url">URL del asset a descargar.</param>
        /// <param name="destinationPath">Ruta donde se guardará el archivo descargado.</param>
        /// <param name="cancellationToken">Token de cancelación opcional.</param>
        public async Task DownloadAsync(
            string url,
            string destinationPath,
            CancellationToken cancellationToken = default)
        {
            try
            {
                OnProgresoDescarga(0, DownloadStatus.Wait, null);
                string? token = await GitHubHttp.AcquireTokenAsync(_tokenProvider, cancellationToken).ConfigureAwait(false);
                await DownloadCoreAsync(new Uri(url, UriKind.Absolute), destinationPath, null, token, cancellationToken).ConfigureAwait(false);
                OnProgresoDescarga(100, DownloadStatus.Downloaded, null);
            }
            catch (Exception ex)
            {
                OnProgresoDescarga(0, DownloadStatus.Failed, ex);
            }
        }

        /// <summary>
        /// Descarga heredada de un asset elegido por el manager: consulta al proveedor una vez y, si hay token y el
        /// asset trae la URL de la API (<c>https</c>), descarga por la API; si no, usa <c>BrowserDownloadUrl</c>,
        /// que solo recibe el token si es <c>https</c>.
        /// Conserva el contrato heredado: no lanza y informa las fallas con <see cref="DownloadStatus.Failed"/>.
        /// </summary>
        internal async Task DownloadForLegacyAsync(GitHubAsset asset, string destinationPath, CancellationToken cancellationToken)
        {
            try
            {
                OnProgresoDescarga(0, DownloadStatus.Wait, null);
                string? token = await GitHubHttp.AcquireTokenAsync(_tokenProvider, cancellationToken).ConfigureAwait(false);

                Uri uri;
                string? accept;
                if (token != null
                    && Uri.TryCreate(asset.Url, UriKind.Absolute, out Uri? apiUri)
                    && apiUri.Scheme == Uri.UriSchemeHttps)
                {
                    uri = apiUri;
                    accept = OctetStream;
                }
                else if (!string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
                {
                    uri = new Uri(asset.BrowserDownloadUrl, UriKind.Absolute);
                    accept = null;
                }
                else
                {
                    throw new InvalidOperationException("El asset no tiene una URL de descarga utilizable (sin token no se puede usar la URL de la API).");
                }

                await DownloadCoreAsync(uri, destinationPath, accept, token, cancellationToken).ConfigureAwait(false);
                OnProgresoDescarga(100, DownloadStatus.Downloaded, null);
            }
            catch (Exception ex)
            {
                OnProgresoDescarga(0, DownloadStatus.Failed, ex);
            }
        }

        /// <summary>
        /// Lee un asset de texto pequeño (por ejemplo, <c>SHA256SUMS.txt</c>) en memoria, sin emitir progreso.
        /// </summary>
        /// <param name="asset">Asset con la URL de la API.</param>
        /// <param name="maxBytes">Tamaño máximo permitido; si se supera, <c>InvalidResponse</c>.</param>
        /// <param name="cancellationToken">Token de cancelación.</param>
        internal async Task<string> ReadTextAsync(GitHubAsset asset, int maxBytes, CancellationToken cancellationToken)
        {
            Uri uri = RequireApiUrl(asset);
            string? token = await GitHubHttp.AcquireTokenAsync(_tokenProvider, cancellationToken).ConfigureAwait(false);

            using HttpClient client = GitHubHttp.CreateClient(_httpMessageHandler);
            using HttpResponseMessage response = await SendFollowingRedirectsAsync(client, uri, token, OctetStream, cancellationToken).ConfigureAwait(false);
            ThrowIfFailed(response);

            if (response.Content.Headers.ContentLength > maxBytes)
                throw TooLarge(maxBytes, response.StatusCode);

            using var buffer = new MemoryStream();
            try
            {
                using Stream source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                byte[] chunk = new byte[8192];
                int read;
                while ((read = await source.ReadAsync(chunk.AsMemory(), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    if (buffer.Length + read > maxBytes)
                        throw TooLarge(maxBytes, response.StatusCode);
                    buffer.Write(chunk, 0, read);
                }
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw GitHubHttp.Timeout(ex);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is IOException)
            {
                throw GitHubHttp.Network(ex);
            }

            return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        }

        private static GitHubUpdateException TooLarge(int maxBytes, HttpStatusCode status)
            => new(
                GitHubUpdateFailureReason.InvalidResponse,
                $"El archivo de texto de la release excede el tamaño máximo permitido ({maxBytes / 1024} KB).",
                status);

        private static Uri RequireApiUrl(GitHubAsset asset)
        {
            if (!string.IsNullOrWhiteSpace(asset.Url)
                && Uri.TryCreate(asset.Url, UriKind.Absolute, out Uri? uri)
                && uri.Scheme == Uri.UriSchemeHttps)
            {
                return uri;
            }

            throw new ArgumentException(
                "El asset no tiene la URL de la API (url) como URL absoluta https, por lo que no se puede descargar por la API de GitHub.",
                nameof(asset));
        }

        private async Task DownloadCoreAsync(Uri uri, string destinationPath, string? accept, string? token, CancellationToken cancellationToken)
        {
            using HttpClient client = GitHubHttp.CreateClient(_httpMessageHandler);
            using HttpResponseMessage response = await SendFollowingRedirectsAsync(client, uri, token, accept, cancellationToken).ConfigureAwait(false);
            ThrowIfFailed(response);

            long total = response.Content.Headers.ContentLength ?? -1L;
            Stream source;
            try
            {
                source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is IOException)
            {
                throw GitHubHttp.Network(ex);
            }

            await using (source.ConfigureAwait(false))
            {
                FileStream? file = null;
                try
                {
                    file = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);
                    await CopyAsync(source, file, total, cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    if (file != null)
                    {
                        await file.DisposeAsync().ConfigureAwait(false);
                        file = null;
                        TryDelete(destinationPath);
                    }

                    throw;
                }
                finally
                {
                    if (file != null)
                        await file.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private async Task CopyAsync(Stream source, FileStream destination, long total, CancellationToken cancellationToken)
        {
            byte[] buffer = new byte[BufferSize];
            long totalRead = 0;
            int lastPercentage = 0;
            bool canReport = total > 0;

            OnProgresoDescarga(0, DownloadStatus.Downloading, null);

            while (true)
            {
                int read;
                try
                {
                    read = await source.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
                {
                    throw GitHubHttp.Timeout(ex);
                }
                catch (Exception ex) when (ex is HttpRequestException || ex is IOException)
                {
                    throw GitHubHttp.Network(ex);
                }

                if (read == 0)
                    break;

                // Los errores de escritura del destino se propagan sin envolver.
                await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                totalRead += read;

                if (canReport)
                {
                    int percent = (int)Math.Min(100L, totalRead * 100L / total);
                    if (percent != lastPercentage)
                    {
                        lastPercentage = percent;
                        OnProgresoDescarga(percent, DownloadStatus.Downloading, null);
                    }
                }
            }
        }

        /// <summary>
        /// Envía la solicitud siguiendo las redirecciones por sí misma: <c>Authorization</c> solo en la primera
        /// solicitud, destinos <c>https</c> y como máximo 5 saltos.
        /// </summary>
        private static async Task<HttpResponseMessage> SendFollowingRedirectsAsync(
            HttpClient client,
            Uri firstUri,
            string? token,
            string? accept,
            CancellationToken cancellationToken)
        {
            Uri current = firstUri;
            string? currentToken = token;
            int redirects = 0;

            while (true)
            {
                using HttpRequestMessage request = GitHubHttp.CreateRequest(HttpMethod.Get, current, currentToken, accept);
                HttpResponseMessage response = await GitHubHttp
                    .SendAsync(client, request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                    .ConfigureAwait(false);

                if (!IsRedirect(response.StatusCode))
                    return response;

                Uri? location = response.Headers.Location;
                HttpStatusCode status = response.StatusCode;
                response.Dispose();

                if (location == null)
                {
                    throw new GitHubUpdateException(
                        GitHubUpdateFailureReason.InvalidResponse,
                        "La redirección de GitHub no indica el destino de la descarga.",
                        status);
                }

                Uri next = location.IsAbsoluteUri ? location : new Uri(current, location);
                if (next.Scheme != Uri.UriSchemeHttps || ++redirects > MaxRedirects)
                {
                    throw new GitHubUpdateException(
                        GitHubUpdateFailureReason.InvalidResponse,
                        "Redirección insegura o excesiva al descargar el asset.",
                        status);
                }

                current = next;
                currentToken = null;
            }
        }

        private static bool IsRedirect(HttpStatusCode status)
            => status is HttpStatusCode.MovedPermanently
                or HttpStatusCode.Found
                or HttpStatusCode.SeeOther
                or HttpStatusCode.TemporaryRedirect
                or HttpStatusCode.PermanentRedirect;

        private static void ThrowIfFailed(HttpResponseMessage response)
        {
            GitHubUpdateException? failure = GitHubHttp.CreateFailure(response);
            if (failure != null)
                throw failure;
        }

        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Limpieza de mejor esfuerzo: no debe ocultar el error original.
            }
        }
    }
}
