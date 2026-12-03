using System.Threading;
using System.Threading.Tasks;
using KUtilitiesCore.GitHubUpdater.Interface;

namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Proveedor de token que lo conserva solo en memoria: no escribe nada en disco.
    /// </summary>
    /// <remarks>
    /// Útil cuando la aplicación obtiene el token en cada arranque (por ejemplo, desde un servicio propio)
    /// o para repositorios públicos pasando <c>null</c> (acceso anónimo). El token es una cadena del montón
    /// administrado y permanece hasta que el recolector de basura la libera.
    /// </remarks>
    /// <example>
    /// <code>
    /// var privado = new InMemoryTokenProvider(tokenObtenidoEnElArranque);
    /// var publico = new InMemoryTokenProvider(null);
    /// </code>
    /// </example>
    public sealed class InMemoryTokenProvider : IGitHubTokenProvider
    {
        private readonly string? _token;

        /// <summary>
        /// Inicializa el proveedor con un valor constante.
        /// </summary>
        /// <param name="token">Token en texto plano, o <c>null</c> para el acceso anónimo.</param>
        public InMemoryTokenProvider(string? token)
        {
            _token = token;
        }

        /// <inheritdoc />
        public ValueTask<string?> GetTokenAsync(CancellationToken cancellationToken = default)
            => new(_token);
    }
}
