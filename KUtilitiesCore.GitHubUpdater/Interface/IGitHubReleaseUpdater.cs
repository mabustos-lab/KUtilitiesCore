using System.Threading;
using System.Threading.Tasks;
using KUtilitiesCore.GitHubUpdater.Helpers;

namespace KUtilitiesCore.GitHubUpdater.Interface
{
    /// <summary>
    /// Actualizador de releases de GitHub con errores tipados, versiones SemVer, canales y verificación de integridad.
    /// Extiende <see cref="IGitHubUpdateManager"/>, que conserva su contrato.
    /// </summary>
    /// <remarks>
    /// Es una interfaz aparte para no romper a quien ya implementa <see cref="IGitHubUpdateManager"/>. El consumidor
    /// puede simularla con las fábricas de <see cref="UpdateCheckResult"/>.
    /// </remarks>
    /// <example>
    /// <code>
    /// IGitHubReleaseUpdater updater = new GitHubUpdateManager(info, servicio, descargador, analizador, selector,
    ///     new GitHubUpdateOptions { RequireChecksum = true });
    /// var resultado = await updater.TryCheckForUpdatesAsync();
    /// if (resultado.Status == UpdateCheckStatus.UpdateAvailable)
    ///     await updater.DownloadReleaseAssetAsync(resultado.Release!, rutaDestino);
    /// </code>
    /// </example>
    public interface IGitHubReleaseUpdater : IGitHubUpdateManager
    {
        /// <summary>
        /// Comprueba si hay una actualización y <b>nunca lanza</b>: devuelve el estado o la causa de la falla.
        /// </summary>
        /// <param name="cancellationToken">Token de cancelación; si se cancela, el resultado es <c>Failed</c> con <c>Canceled</c>.</param>
        /// <returns>El resultado de la comprobación.</returns>
        Task<UpdateCheckResult> TryCheckForUpdatesAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Busca la release elegible de mayor versión, si es estrictamente mayor que la actual.
        /// </summary>
        /// <param name="cancellationToken">Token de cancelación; se propaga como <see cref="System.OperationCanceledException"/>.</param>
        /// <returns>La release candidata, o <c>null</c> si no hay actualización.</returns>
        /// <exception cref="GitHubUpdateException">La consulta falló; <see cref="GitHubUpdateException.Reason"/> indica la causa.</exception>
        Task<GitHubRelease?> FindUpdateAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Descarga el asset de la release que coincide con <c>AssetPattern</c> y aplica la verificación de integridad configurada.
        /// </summary>
        /// <remarks>
        /// Con <c>RequireChecksum</c>, la descarga va a un archivo temporal y solo tras verificar se mueve al destino y se
        /// emite <c>Downloaded</c>: ese evento implica un archivo verificado, y un archivo previo se conserva si algo falla.
        /// Las fallas anteriores a la descarga (sumas ausentes o ilegibles) lanzan sin emitir eventos de progreso.
        /// </remarks>
        /// <param name="release">Release de la que se descarga.</param>
        /// <param name="destinationPath">Ruta local del archivo; se sobrescribe.</param>
        /// <param name="cancellationToken">Token de cancelación.</param>
        /// <returns>El asset descargado.</returns>
        /// <exception cref="GitHubUpdateException">La descarga o la verificación falló.</exception>
        Task<GitHubAsset> DownloadReleaseAssetAsync(GitHubRelease release, string destinationPath, CancellationToken cancellationToken = default);
    }
}
