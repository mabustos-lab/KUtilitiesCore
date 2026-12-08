using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.Interface;

namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Orquestador para la gestión de actualizaciones desde GitHub.
    /// Coordina la búsqueda de nuevas versiones, la comparación de versiones y la descarga de assets.
    /// Implementa los principios SOLID al depender de abstracciones.
    /// </summary>
    /// <remarks>
    /// Además del contrato heredado de <see cref="IGitHubUpdateManager"/>, implementa <see cref="IGitHubReleaseUpdater"/>:
    /// versiones SemVer, canales, errores tipados y verificación SHA-256. Las APIs heredadas
    /// (<see cref="CheckForUpdatesAsync"/>) conservan su lógica.
    /// </remarks>
    public class GitHubUpdateManager : IGitHubReleaseUpdater
    {
        private const int MaxChecksumFileBytes = 1_000_000;

        private readonly IAppUpdateInfo _appUpdateInfo;
        private readonly GitHubUpdateService _updateService;
        private readonly GitHubAssetDownloader _assetDownloader;
        private readonly IVersionParser _versionParser;
        private readonly IAssetSelector _assetSelector;
        private readonly GitHubUpdateOptions _options;

        /// <summary>
        /// Evento que se dispara para reportar el progreso y estado de la descarga de la actualización.
        /// </summary>
        public event EventHandler<DownloadProgressEventArgs>? DownloadProgress;

        /// <summary>
        /// Inicializa una nueva instancia del administrador de actualizaciones de GitHub.
        /// </summary>
        /// <param name="appUpdateInfo">Información de la aplicación y configuración de actualización.</param>
        /// <param name="updateService">Servicio para interactuar con la API de GitHub para releases.</param>
        /// <param name="assetDownloader">Componente encargado de la descarga física de assets.</param>
        /// <param name="versionParser">Componente para extraer y comparar versiones desde tags de GitHub.</param>
        /// <param name="assetSelector">Estrategia para seleccionar el asset correcto basándose en patrones.</param>
        public GitHubUpdateManager(
            IAppUpdateInfo appUpdateInfo,
            GitHubUpdateService updateService,
            GitHubAssetDownloader assetDownloader,
            IVersionParser versionParser,
            IAssetSelector assetSelector)
            : this(appUpdateInfo, updateService, assetDownloader, versionParser, assetSelector, new GitHubUpdateOptions())
        {
        }

        /// <summary>
        /// Inicializa el administrador con opciones de canal e integridad para las APIs nuevas.
        /// </summary>
        /// <param name="appUpdateInfo">Información de la aplicación y configuración de actualización.</param>
        /// <param name="updateService">Servicio para interactuar con la API de GitHub para releases.</param>
        /// <param name="assetDownloader">Componente encargado de la descarga física de assets.</param>
        /// <param name="versionParser">Componente para extraer y comparar versiones desde tags (ruta heredada).</param>
        /// <param name="assetSelector">Estrategia para seleccionar el asset correcto basándose en patrones.</param>
        /// <param name="options">Canal de releases y exigencia de verificación SHA-256.</param>
        /// <exception cref="ArgumentNullException">Algún argumento es <c>null</c>.</exception>
        public GitHubUpdateManager(
            IAppUpdateInfo appUpdateInfo,
            GitHubUpdateService updateService,
            GitHubAssetDownloader assetDownloader,
            IVersionParser versionParser,
            IAssetSelector assetSelector,
            GitHubUpdateOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _appUpdateInfo = appUpdateInfo ?? throw new ArgumentNullException(nameof(appUpdateInfo));
            _updateService = updateService ?? throw new ArgumentNullException(nameof(updateService));
            _assetDownloader = assetDownloader ?? throw new ArgumentNullException(nameof(assetDownloader));
            _versionParser = versionParser ?? throw new ArgumentNullException(nameof(versionParser));
            _assetSelector = assetSelector ?? throw new ArgumentNullException(nameof(assetSelector));

            // Reenviar eventos de progreso del descargador
            _assetDownloader.DownloadProgress += (s, e) => DownloadProgress?.Invoke(this, e);
        }

        /// <summary>
        /// Verifica si existe una nueva actualización disponible en GitHub.
        /// </summary>
        /// <returns>La última release si es superior a la versión actual configurada; de lo contrario, <c>null</c>.</returns>
        public async Task<GitHubRelease?> CheckForUpdatesAsync()
        {
            var latestRelease = await _updateService.GetLatestReleaseAsync().ConfigureAwait(false);
            if (latestRelease == null || string.IsNullOrEmpty(latestRelease.TagName))
            {
                return null;
            }

            Version currentVersion = _versionParser.Parse(_appUpdateInfo.AppVersion);
            Version latestVersion = _versionParser.Parse(latestRelease.TagName);

            if (latestVersion > currentVersion)
            {
                return latestRelease;
            }

            return null;
        }

        /// <summary>
        /// Descarga el asset adecuado de la release especificada.
        /// </summary>
        /// <remarks>
        /// Con token y URL de la API <c>https</c> descarga por la API; si no, por <c>BrowserDownloadUrl</c>. El token
        /// solo viaja si esa URL es <c>https</c>; con otro esquema la descarga es anónima.
        /// </remarks>
        /// <param name="release">La release que contiene los assets.</param>
        /// <param name="destinationPath">Ruta donde se guardará el archivo descargado.</param>
        /// <param name="ct">Token para cancelar la descarga.</param>
        /// <exception cref="InvalidOperationException">Si no se encuentra un asset que coincida con el patrón.</exception>
        public async Task DownloadUpdateAsync(GitHubRelease release, string destinationPath, CancellationToken ct = default)
        {
            if (release.Assets == null || !release.Assets.Any())
            {
                throw new InvalidOperationException("La release no contiene ningún asset para descargar.");
            }

            GitHubAsset? asset = _assetSelector.Select(release.Assets, _appUpdateInfo.AssetPattern);

            if (asset == null || (string.IsNullOrEmpty(asset.BrowserDownloadUrl) && string.IsNullOrEmpty(asset.Url)))
            {
                throw new InvalidOperationException($"No se pudo encontrar un asset que coincida con el patrón: '{_appUpdateInfo.AssetPattern}'.");
            }

            // Ruta heredada: con token y URL de la API descarga por la API; si no, por BrowserDownloadUrl.
            // No lanza por fallos de descarga (los informa con DownloadStatus.Failed) y no verifica integridad.
            await _assetDownloader.DownloadForLegacyAsync(asset, destinationPath, ct).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<UpdateCheckResult> TryCheckForUpdatesAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                (GitHubRelease Release, SemanticVersion Version)? candidate = await FindCandidateAsync(cancellationToken).ConfigureAwait(false);
                return candidate == null
                    ? UpdateCheckResult.UpToDate()
                    : UpdateCheckResult.UpdateAvailable(candidate.Value.Release, candidate.Value.Version);
            }
            catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
            {
                return UpdateCheckResult.Failed(
                    GitHubUpdateFailureReason.Canceled,
                    new GitHubUpdateException(GitHubUpdateFailureReason.Canceled, "La consulta de actualizaciones fue cancelada.", null, ex));
            }
            catch (GitHubUpdateException ex)
            {
                return UpdateCheckResult.Failed(ex.Reason, ex);
            }
            catch (Exception ex)
            {
                return UpdateCheckResult.Failed(GitHubUpdateFailureReason.Unknown, ex);
            }
        }

        /// <inheritdoc />
        public async Task<GitHubRelease?> FindUpdateAsync(CancellationToken cancellationToken = default)
        {
            var candidate = await FindCandidateAsync(cancellationToken).ConfigureAwait(false);
            return candidate?.Release;
        }

        /// <inheritdoc />
        public async Task<GitHubAsset> DownloadReleaseAssetAsync(GitHubRelease release, string destinationPath, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(release);
            ArgumentException.ThrowIfNullOrEmpty(destinationPath);

            List<GitHubAsset> assets = release.Assets ?? new List<GitHubAsset>();
            GitHubAsset? checksumAsset = assets.FirstOrDefault(a => IsChecksumAsset(a));

            // SHA256SUMS.txt nunca se elige como instalador.
            GitHubAsset? asset = _assetSelector.Select(assets.Where(a => !IsChecksumAsset(a)).ToList(), _appUpdateInfo.AssetPattern);
            if (asset == null)
            {
                throw new GitHubUpdateException(
                    GitHubUpdateFailureReason.InvalidConfiguration,
                    $"Ningún asset de la release coincide con el patrón '{_appUpdateInfo.AssetPattern}'.");
            }

            string? expectedHash = null;
            if (_options.RequireChecksum)
            {
                expectedHash = await ReadExpectedHashAsync(asset, checksumAsset, cancellationToken).ConfigureAwait(false);
            }

            if (expectedHash == null)
            {
                await _assetDownloader.DownloadAssetAsync(asset, destinationPath, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                // Downloaded solo se emite después de verificar: el destino nunca contiene un archivo sin comprobar.
                await _assetDownloader.DownloadVerifiedAsync(
                    asset,
                    destinationPath,
                    (path, ct) => VerifyIntegrityAsync(asset, path, expectedHash, ct),
                    cancellationToken).ConfigureAwait(false);
            }

            return asset;
        }

        private async Task<string> ReadExpectedHashAsync(GitHubAsset asset, GitHubAsset? checksumAsset, CancellationToken cancellationToken)
        {
            if (checksumAsset == null)
            {
                throw new GitHubUpdateException(
                    GitHubUpdateFailureReason.IntegrityFailure,
                    $"La release no contiene {GitHubUpdateOptions.ChecksumAssetName}; no se puede verificar la integridad de '{asset.Name}'.");
            }

            string content = await _assetDownloader.ReadTextAsync(checksumAsset, MaxChecksumFileBytes, cancellationToken).ConfigureAwait(false);
            if (!Sha256SumsFile.Parse(content).TryGetHash(asset.Name ?? string.Empty, out string? expected))
            {
                throw new GitHubUpdateException(
                    GitHubUpdateFailureReason.IntegrityFailure,
                    $"El asset '{asset.Name}' no está listado (o está repetido con hashes distintos) en {GitHubUpdateOptions.ChecksumAssetName}; no se puede verificar su integridad.");
            }

            return expected;
        }

        private static async Task VerifyIntegrityAsync(GitHubAsset asset, string filePath, string expectedHash, CancellationToken cancellationToken)
        {
            string actualHash;
            await using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
            {
                actualHash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false)).ToLowerInvariant();
            }

            if (string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                return;

            throw new GitHubUpdateException(
                GitHubUpdateFailureReason.IntegrityFailure,
                $"El SHA-256 de '{asset.Name}' no coincide: esperado {expectedHash}, obtenido {actualHash}.");
        }

        private static bool IsChecksumAsset(GitHubAsset asset)
            => string.Equals(asset.Name, GitHubUpdateOptions.ChecksumAssetName, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Elige la release elegible de mayor versión y la devuelve solo si es estrictamente mayor que la actual.
        /// </summary>
        private async Task<(GitHubRelease Release, SemanticVersion Version)?> FindCandidateAsync(CancellationToken cancellationToken)
        {
            if (!SemanticVersion.TryParse(_appUpdateInfo.AppVersion, out SemanticVersion? current))
            {
                throw new GitHubUpdateException(
                    GitHubUpdateFailureReason.InvalidConfiguration,
                    $"La versión actual '{_appUpdateInfo.AppVersion}' no es una versión semántica válida (X.Y.Z[-pre]).");
            }

            IReadOnlyList<GitHubRelease> releases = await _updateService.GetReleasesAsync(cancellationToken).ConfigureAwait(false);

            string textChannel = _appUpdateInfo.UpdateChannel ?? string.Empty;
            (GitHubRelease Release, SemanticVersion Version)? best = null;

            foreach (GitHubRelease release in releases)
            {
                // Ningún canal ofrece borradores.
                if (release.Draft)
                    continue;

                string tag = release.TagName ?? string.Empty;

                // Filtro heredado por texto (sin distinguir mayúsculas), además del canal.
                if (!string.IsNullOrWhiteSpace(textChannel) && tag.IndexOf(textChannel, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                if (!SemanticVersion.TryParse(tag, out SemanticVersion? version))
                {
                    Trace.TraceWarning($"Se ignoró la release con tag '{tag}': no es una versión semántica válida.");
                    continue;
                }

                if (_options.Channel == ReleaseChannel.Stable && (release.Prerelease || version.IsPreRelease))
                    continue;

                if (best == null || version > best.Value.Version
                    || (version == best.Value.Version && (release.PublishedAt ?? release.CreatedAt) > (best.Value.Release.PublishedAt ?? best.Value.Release.CreatedAt)))
                {
                    best = (release, version);
                }
            }

            return best != null && best.Value.Version > current ? best : null;
        }
    }
}
