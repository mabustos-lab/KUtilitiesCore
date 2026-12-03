namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Política del actualizador: qué canal de releases considerar y si se exige verificar la integridad de la descarga.
    /// </summary>
    /// <remarks>
    /// Son decisiones del actualizador y no datos persistidos de <c>IAppUpdateInfo</c>, de modo que el texto de
    /// <c>UpdateChannel</c> conserva su uso actual como filtro por tag.
    /// </remarks>
    /// <example>
    /// <code>
    /// var opciones = new GitHubUpdateOptions { Channel = ReleaseChannel.PreRelease, RequireChecksum = true };
    /// </code>
    /// </example>
    public sealed class GitHubUpdateOptions
    {
        /// <summary>Nombre del asset de la release que lista los SHA-256 de los demás assets.</summary>
        public const string ChecksumAssetName = "SHA256SUMS.txt";

        /// <summary>Canal de releases. Por omisión, <see cref="ReleaseChannel.Stable"/>.</summary>
        public ReleaseChannel Channel { get; set; } = ReleaseChannel.Stable;

        /// <summary>
        /// Si es <c>true</c>, la descarga exige <see cref="ChecksumAssetName"/> en la release y verifica el SHA-256
        /// del asset antes de entregarlo. Por omisión, <c>false</c>.
        /// </summary>
        public bool RequireChecksum { get; set; }
    }
}
