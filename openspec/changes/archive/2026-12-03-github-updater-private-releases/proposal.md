# Proposal: `github-updater-private-releases`

> Origen: `docs/briefs/github-updater-private-releases.md` (épica `release-delivery` de Siomax, 2026-11-30). Siomax es **consumidor** del paquete NuGet resultante (cliente WPF `net10.0-windows`).
> Change único, con TDD, archivable de forma independiente. No es una épica: todas las piezas pertenecen al mismo flujo de actualización y se prueban juntas de punta a punta.
> **Revisión 2026-12-01:** el token sale de la configuración y se obtiene con `IGitHubTokenProvider`. Es un cambio **incompatible** y la versión pasa a `v3.0.0.0` (decisión del desarrollador).

## Why

Siomax publica sus releases en un **repositorio privado de GitHub** y los clientes las descargan con un token *fine-grained* de solo lectura. `KUtilitiesCore.GitHubUpdater` se escribió para repositorios accesibles y en ese escenario falla o es inseguro. La lectura del código confirma los hallazgos H1–H9 del brief y suma dos:

| # | Hallazgo verificado | Archivo |
| :-- | :-- | :-- |
| H1 | Descarga por `BrowserDownloadUrl` con `Authorization`; los repos privados exigen el endpoint de la API del asset (`Accept: application/octet-stream`), que redirige a una URL prefirmada. | `GitHubUpdateManager.cs`, `AssetDownloader/GitHubAssetDownloader.cs` |
| H2 | `DownloadAsync` captura toda excepción y solo emite `DownloadStatus.Failed`. | `GitHubAssetDownloader.cs` |
| H3 | Sin verificación de integridad. | — |
| H4 | `DefaultVersionParser` descarta el sufijo: `v1.2.3-rc.1` = `v1.2.3`. | `Helpers/DefaultVersionParser.cs` |
| H5 | Canal por `TagName.IndexOf(UpdateChannel)`; con canal vacío se ofrecen `Prerelease` y `Draft`. | `GitHubUpdateService.cs` |
| H6 | La release se elige por fecha de publicación, no por versión. | `GitHubUpdateService.cs` |
| H7 | `GetLatestReleaseAsync` devuelve `null` ante cualquier error y no acepta `CancellationToken`. | `GitHubUpdateService.cs` |
| H8 | Sin `IEncryptionService` inyectado, el token se cifra con AES y una clave literal embebida. | `AppUpdateInfo.cs` |
| H9 | Cada clase crea su propio `HttpClient`: no se puede probar sin red. | `GitHubUpdateService.cs`, `GitHubAssetDownloader.cs` |
| **H10** | **DPAPI no existe en el paquete publicado:** `FactoryEncryptionService.GetDPAPIEncryptionService` está bajo `#if WINDOWS` y `DPAPIEncryptServise` bajo `#if windows`. Con TFM `net10.0` ninguno de los dos símbolos se define, así que ni el método ni la clase se compilan (confirmado en `bin/Debug/net10.0/KUtilitiesCore.Encryption.xml`). | `KUtiitiesCore.Encryption/FactoryEncryptionService.cs`, `DPAPIEncryptServise.cs` |
| **H11** | **El token persistido nunca se recuperaba:** `GetToken()` no descifra `EncryptedToken` (el código está comentado), y `LoadJson` no lo restaura porque `EncryptedToken` tiene `internal set`. `API_URL` tampoco se restaura. | `AppUpdateInfo.cs`, `GitHubRepositoryInfo.cs` |

**El riesgo de fondo:** en una aplicación standalone, cualquier token que llegue a la PC del cliente lo puede extraer quien use esa PC; DPAPI solo protege frente a otros usuarios y al robo del disco. Por eso la biblioteca **no debe persistir el token por su cuenta ni atarlo a la configuración**. Debe obtenerlo de una abstracción que hoy puede leer un archivo cifrado y mañana pedirlo a una API o a un intermediario que emite tokens de corta duración, con la misma firma.

## What Changes

- **Encryption — DPAPI disponible (H10):** `FactoryEncryptionService.GetDPAPIEncryptionService(DataProtectionScope)` y `DPAPIEncryptServise` se compilan en `net10.0` con `[SupportedOSPlatform("windows")]`. Fuera de Windows lanzan `PlatformNotSupportedException` con mensaje en español. El TFM sigue siendo `net10.0`.
- **Proveedor de token (H8, H11, RF-6):** la interfaz `IGitHubTokenProvider` (`ValueTask<string?> GetTokenAsync(CancellationToken)`) se consulta **en cada operación**. `null` o vacío significa acceso anónimo. La biblioteca nunca guarda en caché ni persiste el token. Trae dos implementaciones:
  - `InMemoryTokenProvider`: el token solo vive en memoria.
  - `EncryptedFileTokenProvider`: archivo propio cifrado con un `IEncryptionService`; `CreateWithDpapi` lo crea con DPAPI. Persistir pasa a ser una elección explícita del consumidor.

  Un proveedor que pide el token a una API lo implementa el consumidor; el wiki incluye un ejemplo.
- **BREAKING — el token sale de la configuración:**
  - Se eliminan `IAppUpdateInfo.GetToken()`, `IAppUpdateInfo.SetPlaintextToken(string)`, `IGitHubRepositoryInfo.EncryptedToken`, `GitHubRepositoryInfo.EncryptedToken` y el helper interno `GitHubRepositoryInfoExt`.
  - El constructor de `AppUpdateInfo` pasa a `(string filePath = "")`: desaparecen el parámetro `IEncryptionService` y la **clave literal** (H8 se resuelve por eliminación).
  - `SaveChanges` ya no escribe el token. `LoadJson` ignora un `encryptedToken` heredado y ahora restaura `API_URL`.
- **BREAKING — constructores con proveedor:**
  - `GitHubAssetDownloader(SecureString)` se reemplaza por `GitHubAssetDownloader(IGitHubTokenProvider, HttpMessageHandler? = null)`.
  - `GitHubIssueReporter(IAppUpdateInfo)` se reemplaza por `GitHubIssueReporter(IAppUpdateInfo, IGitHubTokenProvider)`. Solo cambia de dónde sale el token; su lógica no se toca.
  - `GitHubUpdateService` agrega `(IAppUpdateInfo, IGitHubTokenProvider, HttpMessageHandler? = null)`. Su constructor de un parámetro queda para acceso **anónimo** (repos públicos).
- **Descarga por la API (H1, RF-1):** `GitHubAssetDownloader.DownloadAssetAsync(GitHubAsset, string, CancellationToken)` descarga desde la URL de la API del asset (nueva propiedad `GitHubAsset.Url`) con `Accept: application/octet-stream`. Sigue la redirección **manualmente** y **sin** `Authorization`. `DownloadAsync(string url, …)` conserva su firma; solo deja de enviar un `Authorization` vacío cuando no hay token.
- **Integridad SHA-256 (H3, RF-2):** verificación opcional contra el asset `SHA256SUMS.txt` de la misma release. Si no coincide, el archivo se borra y se lanza un error tipado. Por defecto no se exige.
- **Errores explícitos (H2, H7, RF-3):** `GitHubUpdateException` con `Reason` (`GitHubUpdateFailureReason`: `Unknown`, `Unauthorized`, `Forbidden`, `NotFound`, `RateLimited`, `Network`, `Timeout`, `Canceled`, `IntegrityFailure`, `InvalidResponse`, `InvalidConfiguration`, `TokenUnavailable`). `TryCheckForUpdatesAsync(CancellationToken)` devuelve `UpdateCheckResult` (`UpToDate`, `UpdateAvailable` o `Failed` con el motivo) y nunca lanza. `DownloadProgress` se sigue emitiendo, incluido `Failed`.
- **SemVer con prelanzamiento (H4, RF-4):** tipo `SemanticVersion` (SemVer 2.0.0, prefijo `v` opcional). Los tags inválidos se ignoran con un aviso en `Trace`. `IVersionParser`, `DefaultVersionParser` y `System.Version` no cambian.
- **Canales y orden por versión (H5, H6, RF-5):** `ReleaseChannel` (`Stable`, `PreRelease`) en `GitHubUpdateOptions`. `Stable` excluye los prelanzamientos y `PreRelease` incluye estables y prelanzamientos. **Ningún canal ofrece `Draft`** (decisión del desarrollador; desviación justificada del brief). Gana la de **mayor versión**, y el filtro de texto de `UpdateChannel` se sigue aplicando.
- **Testabilidad sin red (H9, RF-7):** el servicio y el descargador aceptan un `HttpMessageHandler`. La prueba de integración contra un repo privado real es **opcional**.
- **Orquestación nueva:** `IGitHubReleaseUpdater : IGitHubUpdateManager` (implementada por `GitHubUpdateManager`) con `TryCheckForUpdatesAsync`, `FindUpdateAsync` y `DownloadReleaseAssetAsync`.
- **Ruta heredada:** `DownloadUpdateAsync` descarga por la API cuando el proveedor devuelve un token y conserva su contrato de no lanzar. `GetLatestReleaseAsync` y `CheckForUpdatesAsync` no cambian de lógica.
- **Pruebas existentes:** se migran `AppUpdateInfoTests` y `GitHubUpdateServiceTests`, que usan la API eliminada; esta última pasa al patrón de integración opcional y deja de fallar con 401. Además se completa la prueba vacía `CheckForUpdatesAsync_NewVersionAvailable_ReturnsRelease` con el manejador falso. **Desviación del criterio 7 del brief** («pruebas sin modificar»), justificada por el cambio incompatible y aprobada por el desarrollador.

## Capabilities

### New Capabilities

- `github-release-discovery`: consulta de releases, versión SemVer, canales `Stable`/`PreRelease`, elección por mayor versión, errores tipados y `TryCheckForUpdatesAsync`.
- `github-asset-download`: descarga por la API con redirección sin token, verificación SHA-256, limpieza ante fallo e inyección de `HttpMessageHandler`.
- `github-updater-credentials`: obtención del token con `IGitHubTokenProvider`, proveedores en memoria y de archivo cifrado (DPAPI), configuración sin token y ausencia del token en cualquier salida.
- `encryption-dpapi`: disponibilidad de DPAPI en `KUtilitiesCore.Encryption` sobre `net10.0` (Windows) y su comportamiento fuera de Windows.

### Modified Capabilities

Ninguna. Las specs vivas (`build-hygiene`, `target-frameworks`, `dal-*`, `*-import`, `import-wizard`) no cambian de requisitos. Este change **cumple** `build-hygiene`: no hay supresiones de advertencias ni uso de API obsoleta. También cumple `target-frameworks`: Encryption sigue en `net10.0`. No parte de ningún ADR ni change archivado.

## Impact

### Proyectos afectados

| Proyecto | Cambio |
| :-- | :-- |
| `KUtilitiesCore.GitHubUpdater` | Tipos nuevos (`IGitHubTokenProvider`, `InMemoryTokenProvider`, `EncryptedFileTokenProvider`, `SemanticVersion`, `ReleaseChannel`, `GitHubUpdateOptions`, `GitHubUpdateException`, `GitHubUpdateFailureReason`, `UpdateCheckResult`, `UpdateCheckStatus`, `Sha256SumsFile`, `IGitHubReleaseUpdater`); constructores con proveedor y manejador; `GitHubAsset.Url`; el token sale de `AppUpdateInfo`, `IAppUpdateInfo` e `IGitHubRepositoryInfo`; `GitHubIssueReporter` recibe el proveedor. |
| `KUtiitiesCore.Encryption` | DPAPI compilado en `net10.0` con anotación de plataforma. |
| `KUtilitiesCore.GitHubUpdaterTests` | Pruebas nuevas con manejador HTTP falso; migración de `AppUpdateInfoTests` y `GitHubUpdateServiceTests`; prueba vacía completada; prueba de integración opcional. |
| `KUtilitiesCoreTests` | Pruebas de DPAPI (`Encryption/`), solo en Windows. |

**Capas que no se tocan:**
- `DataAccess`, `Dal`, `DataAccess.EfCore`, `DataAccess.Http`: no tienen relación con la actualización ni con el token.
- `Data`, `Data.Wizard`, `Data.Win`, `Data.WPF`: la interfaz de actualización la construye Siomax.
- `MVVM`, `MVVM.Messaging`, `Logger`, `KUtilitiesCore`: no participan del flujo.

Sin checklist manual de UI.

### API pública e incompatibilidades

- **Incompatible (BREAKING) en `KUtilitiesCore.GitHubUpdater`:**
  - Miembros eliminados de `IAppUpdateInfo`, `IGitHubRepositoryInfo`, `AppUpdateInfo` y `GitHubRepositoryInfo`.
  - Constructores reemplazados en `GitHubAssetDownloader`, `GitHubIssueReporter` y `AppUpdateInfo` (`IEncryptionService` eliminado).
  - Los implementadores externos de `IAppUpdateInfo` siguen compilando (les sobran métodos), pero quien llame a los miembros eliminados no compila. No hay consumidores conocidos (Siomax todavía no lo usa).
- **Cambio de comportamiento:**
  - `GitHubUpdateService(IAppUpdateInfo)` pasa a ser anónimo.
  - El JSON de `SaveChanges` ya no incluye `encryptedToken`. Un JSON viejo se sigue cargando, pero el token se aprovisiona de nuevo con un proveedor.
  - `DownloadUpdateAsync` con token usa la API.
- **Aditivo:** todo lo demás; las interfaces nuevas no rompen a quien implementa `IGitHubUpdateManager` o `IVersionParser`.
- **Encryption:** solo aditivo. Quien llame a DPAPI sin guarda de plataforma recibirá `CA1416`.
- **Sin dependencias nuevas.**

### Entrega y versión

- `NuGet.yml` publica **toda la suite** con la versión del tag `v*.*.*`. Por el cambio incompatible, la versión es **`v3.0.0.0`** (decisión del desarrollador; último tag `v2.0.1.1`).
- Procedimiento de publicación en `design.md` (empaquetado manual, `GeneratePackageOnBuild=False`).

## Fuera de alcance

- Verificar firmas Authenticode o la identidad del publicador, y firmar el manifiesto `SHA256SUMS.txt` (recomendado como change siguiente).
- El intermediario o API que emite tokens de corta duración (lo implementa el consumidor detrás de `IGitHubTokenProvider`).
- Actualizaciones delta, instalación del paquete descargado y reinicio de la aplicación (los resuelve Siomax con `msiexec`).
- Lógica de `GitHubIssueReporter`. Solo cambia de dónde obtiene el token.
- Limpiar las ramas residuales `#if NET48` / `#if NET8_0_OR_GREATER`.
- Mover el archivo de configuración fuera de `%TEMP%` (ruta por defecto de `AppUpdateInfo`; ya no contiene secretos).
- Cambiar la lógica de `GetLatestReleaseAsync` y `CheckForUpdatesAsync` (H6/H7 siguen en la ruta heredada, documentados).
- Paginación más allá de 100 releases; GitHub Enterprise; actualizar la CI a .NET 10 (`Q-04`).

## Preguntas abiertas

1. **Fuente de publicación del paquete (brief §7):** **SUPUESTO:** nuget.org. Es la fuente que ya usa `NuGet.yml` y Siomax la restaura sin credenciales en `ubuntu-latest` y `windows-latest`. Se registra en `docs/MEMORY.md`.
2. **Publicación bloqueada por la CI:** `NuGet.yml` instala .NET 8 y no compila `net10.0` (`Q-04`). Mientras no se resuelva, la publicación es manual.
3. **Política de versionado (`Q-06`):** este change fija `v3.0.0.0` para toda la suite; la política general sigue abierta.
4. **Formato de `AppVersion` en Siomax:** **SUPUESTO:** SemVer (`X.Y.Z` o `X.Y.Z-rc.N`). Con una versión de cuatro partes, las APIs nuevas fallan con `InvalidConfiguration`.
5. **Seguridad (`Q-10`, urgente):** el historial contiene un token personal en `AppUpdateInfoTests.cs`. Este change no lo resuelve; las pruebas migradas leen el token solo de variables de entorno o de `.env`.
