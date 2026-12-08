namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Canal de releases que considera la búsqueda de actualizaciones. Ningún canal ofrece borradores (<c>Draft</c>).
    /// </summary>
    public enum ReleaseChannel
    {
        /// <summary>Solo releases estables: sin marca <c>Prerelease</c> ni identificador de prelanzamiento en el tag.</summary>
        Stable = 0,

        /// <summary>Releases estables y de prelanzamiento publicadas, para que el paso de <c>rc</c> a la versión final funcione.</summary>
        PreRelease = 1
    }
}
