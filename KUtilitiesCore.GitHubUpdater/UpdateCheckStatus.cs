namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Resultado de una comprobación de actualizaciones.
    /// </summary>
    public enum UpdateCheckStatus
    {
        /// <summary>No hay una versión elegible mayor que la actual.</summary>
        UpToDate,

        /// <summary>Hay una release elegible mayor que la actual.</summary>
        UpdateAvailable,

        /// <summary>La comprobación falló; ver <see cref="UpdateCheckResult.FailureReason"/>.</summary>
        Failed
    }
}
