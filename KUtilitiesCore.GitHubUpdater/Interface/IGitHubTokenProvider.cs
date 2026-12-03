using System.Threading;
using System.Threading.Tasks;

namespace KUtilitiesCore.GitHubUpdater.Interface
{
    /// <summary>
    /// Entrega el token de acceso de GitHub que la biblioteca usa en cada operación HTTP.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La biblioteca consulta al proveedor <b>una vez por operación</b>, justo antes de la primera solicitud,
    /// y nunca guarda el token en caché ni lo persiste. Así, un token de corta duración (por ejemplo,
    /// emitido por un intermediario del consumidor) se renueva sin recrear objetos. La caché, si hace falta,
    /// es responsabilidad del proveedor.
    /// </para>
    /// <para>
    /// Una implementación debe ser segura para llamadas concurrentes. Si lanza una excepción, la operación
    /// falla con <c>GitHubUpdateException</c> (<c>Reason = TokenUnavailable</c>) sin enviar ninguna solicitud.
    /// </para>
    /// <para>
    /// Limitación: en una aplicación que se instala en la PC del cliente, un token presente en esa PC puede
    /// ser extraído por quien use el equipo. Para repositorios privados, prefiera un token de solo lectura y
    /// de corta duración obtenido de un servicio propio.
    /// </para>
    /// </remarks>
    /// <example>
    /// Proveedor respaldado por una API propia que guarda el token hasta poco antes de que expire:
    /// <code>
    /// public sealed class ApiTokenProvider : IGitHubTokenProvider
    /// {
    ///     public async ValueTask&lt;string?&gt; GetTokenAsync(CancellationToken cancellationToken = default)
    ///         =&gt; await _tokenApi.GetShortLivedTokenAsync(cancellationToken);
    /// }
    /// </code>
    /// </example>
    public interface IGitHubTokenProvider
    {
        /// <summary>
        /// Obtiene el token para la operación en curso.
        /// </summary>
        /// <param name="cancellationToken">Token de cancelación del llamador.</param>
        /// <returns>
        /// El token en texto plano, o <c>null</c>, cadena vacía o solo espacios para el acceso anónimo
        /// (repositorios públicos).
        /// </returns>
        ValueTask<string?> GetTokenAsync(CancellationToken cancellationToken = default);
    }
}
