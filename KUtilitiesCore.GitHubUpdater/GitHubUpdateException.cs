using System;
using System.Net;

namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Falla tipada al consultar o descargar releases de GitHub. <see cref="Reason"/> identifica la causa para que
    /// la interfaz de usuario decida qué mostrar sin interpretar el mensaje.
    /// </summary>
    /// <remarks>
    /// El mensaje está en español y nunca incluye el token, su texto cifrado ni URLs con parámetros de consulta.
    /// </remarks>
    /// <example>
    /// <code>
    /// try { await updater.DownloadReleaseAssetAsync(release, destino); }
    /// catch (GitHubUpdateException ex) when (ex.Reason == GitHubUpdateFailureReason.Unauthorized)
    /// {
    ///     // pedir un token nuevo
    /// }
    /// </code>
    /// </example>
    public sealed class GitHubUpdateException : Exception
    {
        /// <summary>
        /// Inicializa la excepción.
        /// </summary>
        /// <param name="reason">Causa de la falla.</param>
        /// <param name="message">Mensaje en español, sin datos sensibles.</param>
        /// <param name="statusCode">Código HTTP de la respuesta, si hubo.</param>
        /// <param name="innerException">Excepción original, si la hay.</param>
        public GitHubUpdateException(
            GitHubUpdateFailureReason reason,
            string message,
            HttpStatusCode? statusCode = null,
            Exception? innerException = null)
            : base(message, innerException)
        {
            Reason = reason;
            StatusCode = statusCode;
        }

        /// <summary>Causa de la falla.</summary>
        public GitHubUpdateFailureReason Reason { get; }

        /// <summary>Código HTTP de la respuesta, o <c>null</c> si no hubo respuesta.</summary>
        public HttpStatusCode? StatusCode { get; }
    }
}
