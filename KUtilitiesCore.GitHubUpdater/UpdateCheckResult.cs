using System;
using System.Net;
using KUtilitiesCore.GitHubUpdater.Helpers;

namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Resultado inmutable de <c>TryCheckForUpdatesAsync</c>: distingue «actualizado», «hay actualización» y
    /// «falló», con la causa. Las fábricas públicas permiten simularlo en las pruebas del consumidor.
    /// </summary>
    /// <example>
    /// <code>
    /// var resultado = await updater.TryCheckForUpdatesAsync();
    /// switch (resultado.Status)
    /// {
    ///     case UpdateCheckStatus.UpdateAvailable: Mostrar(resultado.Release!); break;
    ///     case UpdateCheckStatus.Failed: Informar(resultado.FailureReason); break;
    /// }
    /// </code>
    /// </example>
    public sealed class UpdateCheckResult
    {
        private UpdateCheckResult(
            UpdateCheckStatus status,
            GitHubRelease? release,
            SemanticVersion? availableVersion,
            GitHubUpdateFailureReason? failureReason,
            HttpStatusCode? statusCode,
            Exception? error)
        {
            Status = status;
            Release = release;
            AvailableVersion = availableVersion;
            FailureReason = failureReason;
            StatusCode = statusCode;
            Error = error;
        }

        /// <summary>Estado de la comprobación.</summary>
        public UpdateCheckStatus Status { get; }

        /// <summary>Release candidata; solo con <see cref="UpdateCheckStatus.UpdateAvailable"/>.</summary>
        public GitHubRelease? Release { get; }

        /// <summary>Versión de la release candidata; solo con <see cref="UpdateCheckStatus.UpdateAvailable"/>.</summary>
        public SemanticVersion? AvailableVersion { get; }

        /// <summary>Causa de la falla; solo con <see cref="UpdateCheckStatus.Failed"/>.</summary>
        public GitHubUpdateFailureReason? FailureReason { get; }

        /// <summary>Código HTTP de la respuesta que originó la falla, si hubo.</summary>
        public HttpStatusCode? StatusCode { get; }

        /// <summary>Excepción de la falla; solo con <see cref="UpdateCheckStatus.Failed"/>.</summary>
        public Exception? Error { get; }

        /// <summary>Crea el resultado «sin actualización».</summary>
        public static UpdateCheckResult UpToDate()
            => new(UpdateCheckStatus.UpToDate, null, null, null, null, null);

        /// <summary>Crea el resultado «hay actualización».</summary>
        /// <param name="release">Release candidata.</param>
        /// <param name="availableVersion">Versión de la release.</param>
        /// <exception cref="ArgumentNullException">Algún argumento es <c>null</c>.</exception>
        public static UpdateCheckResult UpdateAvailable(GitHubRelease release, SemanticVersion availableVersion)
        {
            ArgumentNullException.ThrowIfNull(release);
            ArgumentNullException.ThrowIfNull(availableVersion);
            return new(UpdateCheckStatus.UpdateAvailable, release, availableVersion, null, null, null);
        }

        /// <summary>Crea el resultado «falló».</summary>
        /// <param name="reason">Causa de la falla.</param>
        /// <param name="error">Excepción original; si es <see cref="GitHubUpdateException"/> se copia su código HTTP.</param>
        /// <exception cref="ArgumentNullException"><paramref name="error"/> es <c>null</c>.</exception>
        public static UpdateCheckResult Failed(GitHubUpdateFailureReason reason, Exception error)
        {
            ArgumentNullException.ThrowIfNull(error);
            return new(UpdateCheckStatus.Failed, null, null, reason, (error as GitHubUpdateException)?.StatusCode, error);
        }
    }
}
