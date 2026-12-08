using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.Interface;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Servicio encargado de gestionar la obtención de releases desde un repositorio de GitHub
    /// para actualizar una aplicación. Permite filtrar releases por canal (QA, Producción, etc.).
    /// </summary>
    public class GitHubUpdateService
    {
        /// <summary>
        /// Información de configuración y autenticación para la actualización de la aplicación.
        /// </summary>
        private readonly IAppUpdateInfo _info;
        private readonly IGitHubTokenProvider _tokenProvider;
        private readonly HttpMessageHandler? _httpMessageHandler;

        /// <summary>
        /// Inicializa el servicio para acceso <b>anónimo</b> (repositorios públicos), sin token.
        /// </summary>
        /// <param name="info">Información de la aplicación y repositorio para la actualización.</param>
        public GitHubUpdateService(IAppUpdateInfo info)
            : this(info, new InMemoryTokenProvider(null))
        {
        }

        /// <summary>
        /// Inicializa una nueva instancia del servicio de actualización desde GitHub.
        /// </summary>
        /// <param name="info">Información de la aplicación y repositorio para la actualización.</param>
        /// <param name="tokenProvider">Proveedor del token de GitHub, consultado en cada operación.</param>
        /// <param name="httpMessageHandler">
        /// Manejador HTTP opcional (por ejemplo, un doble de pruebas). No se libera. Con <c>null</c> se usa uno propio.
        /// Debe tener <c>AllowAutoRedirect = false</c>.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="info"/> o <paramref name="tokenProvider"/> es <c>null</c>.</exception>
        /// <exception cref="ArgumentException">El manejador tiene la redirección automática activada.</exception>
        public GitHubUpdateService(IAppUpdateInfo info, IGitHubTokenProvider tokenProvider, HttpMessageHandler? httpMessageHandler = null)
        {
            _info = info ?? throw new ArgumentNullException(nameof(info));
            _tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
            HttpHandlerGuard.EnsureNoAutoRedirect(httpMessageHandler, nameof(httpMessageHandler));
            _httpMessageHandler = httpMessageHandler;
        }

        /// <summary>
        /// Obtiene hasta 100 releases del repositorio configurado, con errores tipados.
        /// </summary>
        /// <remarks>
        /// Consulta al proveedor de token una vez, antes de la solicitud; el token solo viaja en esa solicitud y no se guarda.
        /// No filtra ni ordena: eso lo hace <c>GitHubUpdateManager</c>. Más de 100 releases quedan fuera de alcance.
        /// </remarks>
        /// <param name="cancellationToken">Token de cancelación; se propaga como <see cref="OperationCanceledException"/>.</param>
        /// <returns>Las releases devueltas por GitHub (puede ser una lista vacía).</returns>
        /// <exception cref="GitHubUpdateException">
        /// La consulta falló: <see cref="GitHubUpdateException.Reason"/> distingue credenciales (401), acceso (403),
        /// límite de tasa, repositorio inexistente (404), red, tiempo de espera, respuesta inválida, configuración
        /// inválida y proveedor de token sin token.
        /// </exception>
        public async Task<IReadOnlyList<GitHubRelease>> GetReleasesAsync(CancellationToken cancellationToken = default)
        {
            Uri url = BuildReleasesUrl();
            string? token = await GitHubHttp.AcquireTokenAsync(_tokenProvider, cancellationToken).ConfigureAwait(false);

            using HttpClient client = GitHubHttp.CreateClient(_httpMessageHandler);
            using HttpRequestMessage request = GitHubHttp.CreateRequest(HttpMethod.Get, url, token, "application/vnd.github+json");
            using HttpResponseMessage response = await GitHubHttp
                .SendAsync(client, request, HttpCompletionOption.ResponseContentRead, cancellationToken)
                .ConfigureAwait(false);

            GitHubUpdateException? failure = GitHubHttp.CreateFailure(response);
            if (failure != null)
                throw failure;

            string body = await GitHubHttp.ReadStringAsync(response, cancellationToken).ConfigureAwait(false);
            try
            {
                return Helpers.Utilities.FromJson<List<GitHubRelease>>(body);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new GitHubUpdateException(
                    GitHubUpdateFailureReason.InvalidResponse,
                    "La respuesta de GitHub no es una lista de releases válida.",
                    response.StatusCode,
                    ex);
            }
        }

        private Uri BuildReleasesUrl()
        {
            string baseUrl = (_info.GitHub.API_URL ?? string.Empty).Trim().TrimEnd('/');
            string owner = _info.GitHub.Owner ?? string.Empty;
            string repository = _info.GitHub.Repository ?? string.Empty;

            if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repository))
            {
                throw new GitHubUpdateException(
                    GitHubUpdateFailureReason.InvalidConfiguration,
                    "El propietario y el nombre del repositorio de GitHub son obligatorios.");
            }

            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? apiUri) || apiUri.Scheme != Uri.UriSchemeHttps)
            {
                throw new GitHubUpdateException(
                    GitHubUpdateFailureReason.InvalidConfiguration,
                    "La URL de la API de GitHub (API_URL) debe ser una URL absoluta https.");
            }

            return new Uri($"{baseUrl}/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repository)}/releases?per_page=100");
        }

        /// <summary>
        /// Obtiene la última release disponible en el canal de actualización configurado.
        /// Consulta la API de GitHub y filtra las releases por canal. La consulta lleva el token solo si
        /// <c>API_URL</c> es <c>https</c>; con otro esquema es anónima.
        /// </summary>
        /// <returns>
        /// La última <see cref="GitHubRelease"/> correspondiente al canal, o <c>null</c> si no hay releases.
        /// </returns>
        public async Task<GitHubRelease?> GetLatestReleaseAsync()
        {
            // El proveedor se consulta una vez por operación; si falla, esta ruta heredada devuelve null.
            string? token;
            try
            {
                token = await _tokenProvider.GetTokenAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"No se pudo obtener el token de GitHub del proveedor ({ex.GetType().Name}).");
                return null;
            }

            using var ownedHandler = _httpMessageHandler == null
                ? new SocketsHttpHandler
                {
                    PooledConnectionLifetime = TimeSpan.FromMinutes(15),
                    PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5)
                }
                : null;
            using var client = _httpMessageHandler != null
                ? new HttpClient(_httpMessageHandler, disposeHandler: false)
                : new HttpClient(ownedHandler!, disposeHandler: false);

            client.DefaultRequestHeaders.UserAgent.ParseAdd("KUtilitiesCore-Updater");

            // El token nunca viaja sin cifrar: con una API_URL que no sea https la consulta es anónima.
            if (!string.IsNullOrWhiteSpace(token)
                && Uri.TryCreate(_info.GitHub.API_URL, UriKind.Absolute, out Uri? legacyApiUri)
                && legacyApiUri.Scheme == Uri.UriSchemeHttps)
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("token", token);
            }

            string apiUrl = $"{_info.GitHub.API_URL}/repos/{_info.GitHub.Owner}/{_info.GitHub.Repository}/releases";
            try
            {
                var response = await client.GetAsync(apiUrl).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                var releases = Helpers.Utilities.FromJson<List<GitHubRelease>>(body);

                if (releases == null || !releases.Any())
                    return null;

                // Filtrar por canal si está especificado
                IEnumerable<GitHubRelease> filteredReleases = releases.Where(r => r.TagName != null);

                if (!string.IsNullOrWhiteSpace(_info.UpdateChannel))
                {
                    filteredReleases = filteredReleases.Where(
                        r => !string.IsNullOrEmpty(r.TagName)
                            && r.TagName.IndexOf(_info.UpdateChannel, StringComparison.OrdinalIgnoreCase) >= 0);
                }

                // El ordenamiento por versión se delega ahora al Manager, aquí devolvemos la más reciente por fecha de publicación/creación
                return filteredReleases
                    .OrderByDescending(r => r.PublishedAt ?? r.CreatedAt)
                    .FirstOrDefault();
            }
            catch (HttpRequestException ex)
            {
                Debug.WriteLine($"Error de red al consultar GitHub: {ex.Message}");
            }
            catch (TaskCanceledException ex)
            {
                Debug.WriteLine($"La solicitud a GitHub fue cancelada o expiró: {ex.Message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error inesperado al obtener la release: {ex.Message}");
            }
            return null;
        }
    }
}
