using KUtilitiesCore.GitHubUpdater.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection.Emit;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Permite crear issues en un repositorio de GitHub utilizando la API REST v3.
    /// Utiliza la configuración de <see cref="IAppUpdateInfo"/> y obtiene el token de un <see cref="IGitHubTokenProvider"/>.
    /// Compatible con .NET Framework 4.8 y .NET 8, adaptando el handler HTTP según la plataforma.
    /// </summary>
    public class GitHubIssueReporter
    {
        /// <summary>
        /// Información de configuración y autenticación para la actualización de la aplicación.
        /// </summary>
        private readonly IAppUpdateInfo _info;
        private readonly IGitHubTokenProvider _tokenProvider;
        private readonly HttpMessageHandler? _httpMessageHandler;

        /// <summary>
        /// Inicializa una nueva instancia de <see cref="GitHubIssueReporter"/>.
        /// </summary>
        /// <param name="info">Instancia que contiene la configuración del repositorio de GitHub.</param>
        /// <param name="tokenProvider">Proveedor del token de GitHub, consultado al crear cada issue.</param>
        /// <param name="httpMessageHandler">
        /// Manejador HTTP opcional (por ejemplo, un doble de pruebas). No se libera. Con <c>null</c> se usa uno propio.
        /// Debe tener <c>AllowAutoRedirect = false</c>.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="info"/> o <paramref name="tokenProvider"/> es <c>null</c>.</exception>
        /// <exception cref="ArgumentException">El manejador tiene la redirección automática activada.</exception>
        public GitHubIssueReporter(IAppUpdateInfo info, IGitHubTokenProvider tokenProvider, HttpMessageHandler? httpMessageHandler = null)
        {
            _info = info ?? throw new ArgumentNullException(nameof(info));
            _tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
            Helpers.HttpHandlerGuard.EnsureNoAutoRedirect(httpMessageHandler, nameof(httpMessageHandler));
            _httpMessageHandler = httpMessageHandler;
        }

        /// <summary>
        /// Crea un nuevo issue en el repositorio de GitHub configurado.
        /// </summary>
        /// <param name="title">Título del issue.</param>
        /// <param name="body">Descripción o cuerpo del issue.</param>
        /// <returns>Una tarea que representa la operación asincrónica.</returns>
        /// <exception cref="HttpRequestException">Se produce si la solicitud HTTP no es exitosa.</exception>
        /// <exception cref="GitHubUpdateException">
        /// El proveedor de token falló (<see cref="GitHubUpdateFailureReason.TokenUnavailable"/>); no se envía ninguna solicitud.
        /// </exception>
        public async Task CreateIssueAsync(string title, string body)
        {
            string? token = await Helpers.GitHubHttp.AcquireTokenAsync(_tokenProvider, CancellationToken.None).ConfigureAwait(false);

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

            client.DefaultRequestHeaders.UserAgent.ParseAdd("Siomax");
            if (!string.IsNullOrWhiteSpace(token))
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("token", token);
            }
            var payload = new
            {
                title = title,
                body = body,
                labels = _info.GitHub.IssueLabels
            };
            var content = new StringContent(Helpers.Utilities.ToJson(payload), System.Text.Encoding.UTF8, "application/json");
            var url = $"https://api.github.com/repos/{_info.GitHub.Owner}/{_info.GitHub.Repository}/issues";
            var response = await client.PostAsync(url, content).ConfigureAwait(true);
            response.EnsureSuccessStatusCode();
        }
    }
}
