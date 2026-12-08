# KUtilitiesCore.GitHubUpdater

Herramientas para la gestión de actualizaciones automáticas de aplicaciones y reporte de incidencias integradas con la API de GitHub, incluidos los repositorios privados.

## Características

- **Gestor de Actualizaciones** (`IGitHubReleaseUpdater`): busca la release de mayor versión SemVer, con canales `Stable` y `PreRelease` (nunca ofrece borradores) y errores tipados (`GitHubUpdateException.Reason`). `TryCheckForUpdatesAsync` nunca lanza.
- **Descarga de Assets**: por la API de GitHub (necesaria en repos privados), con redirección sin reenviar el token, progreso, limpieza ante fallo y verificación SHA-256 opcional contra `SHA256SUMS.txt`.
- **Token fuera de la configuración**: `IGitHubTokenProvider` lo entrega en cada operación. Incluye `InMemoryTokenProvider` y `EncryptedFileTokenProvider` (DPAPI en Windows); un proveedor respaldado por una API propia es responsabilidad del consumidor.
- **Reporte de Incidencias**: `GitHubIssueReporter` crea issues en el repositorio.
- **Sin red en pruebas**: los servicios aceptan un `HttpMessageHandler`.

## Uso rápido

```csharp
var proveedor = new InMemoryTokenProvider(token);          // o EncryptedFileTokenProvider.CreateWithDpapi(ruta)
var info = new AppUpdateInfo { AppVersion = "1.0.0", AssetPattern = "*.msi" };
info.GitHub.Owner = "organizacion"; info.GitHub.Repository = "aplicacion";

IGitHubReleaseUpdater updater = new GitHubUpdateManager(
    info, new GitHubUpdateService(info, proveedor), new GitHubAssetDownloader(proveedor),
    new DefaultVersionParser(), new WildcardAssetSelector(),
    new GitHubUpdateOptions { RequireChecksum = true });

var resultado = await updater.TryCheckForUpdatesAsync();
if (resultado.Status == UpdateCheckStatus.UpdateAvailable)
    await updater.DownloadReleaseAssetAsync(resultado.Release!, rutaDestino);
```

## Seguridad del token

Un token presente en la PC del cliente puede ser extraído por quien use el equipo; DPAPI solo protege frente a otros usuarios y al robo del disco. Use un token *fine-grained* de solo lectura y, si es posible, un servicio propio que emita tokens de corta duración detrás de `IGitHubTokenProvider`.

Desde la `3.0.1` el token solo viaja a URL `https`; con otro esquema la solicitud es anónima. Las versiones `3.0.0` y anteriores podían enviarlo en claro en las descargas por URL `http`: **si las usaste así, revoca ese token**.

## Migración desde 2.x (versión 3.0, cambio incompatible)

- `new AppUpdateInfo(servicio, ruta)` → `new AppUpdateInfo(ruta)`; se eliminan `GetToken()`, `SetPlaintextToken` y `EncryptedToken`.
- `new GitHubAssetDownloader(info.GetToken())` → `new GitHubAssetDownloader(proveedor)`.
- `new GitHubIssueReporter(info)` → `new GitHubIssueReporter(info, proveedor)`.
- `new GitHubUpdateService(info)` queda anónimo; use `(info, proveedor)` con token.
- Publique `SHA256SUMS.txt` en cada release y use `RequireChecksum = true`.

Más detalle en la wiki del repositorio (`docs/KUtilitiesCore.GitHubUpdater.md`).

## Instalación

Instale la librería a través de NuGet:
`dotnet add package KUtilitiesCore.GitHubUpdater`
