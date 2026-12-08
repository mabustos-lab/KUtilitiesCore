---
proyecto: KUtilitiesCore.GitHubUpdater
tipo: biblioteca
namespace_raiz: KUtilitiesCore.GitHubUpdater
target_framework: net10.0
lenguaje: C# latest (C# 14 con el SDK 10.0.x fijado en global.json)
nullable: enable
paquete_nuget: KUtilitiesCore.GitHubUpdater (PackageId implícito; GeneratePackageOnBuild=False; incluye README.md)
ruta: KUtilitiesCore.GitHubUpdater/KUtilitiesCore.GitHubUpdater.csproj
---

<!-- Mantenido por agentes según AGENTS.md. Puede regenerarse por completo con el prompt de Wiki. -->

# KUtilitiesCore.GitHubUpdater

> Actualización de aplicaciones desde las releases de GitHub, **incluidos repositorios privados**: consulta con versiones SemVer y canales, descarga por la API con redirección sin reenviar el token, verificación SHA-256 opcional, errores tipados y creación de issues desde el cliente.
> El token **no forma parte de la configuración**: lo entrega un `IGitHubTokenProvider` en cada operación. Versión 3.0 (cambio incompatible respecto de 2.x).
> Puntos de entrada: `IGitHubReleaseUpdater` (`GitHubUpdateManager`), `IGitHubTokenProvider`, `AppUpdateInfo`, `GitHubUpdateService`, `GitHubAssetDownloader` y `GitHubIssueReporter`.

## 1. Descripción general y propósito

- Namespace raíz: `KUtilitiesCore.GitHubUpdater`. Namespaces públicos: `.AssetDownloader`, `.Helpers`, `.Interface`.
- Rol: `GitHubUpdateManager` orquesta `GitHubUpdateService` (consulta releases), `GitHubAssetDownloader` (descarga con eventos), `IAssetSelector` (elige el asset por patrón) y, en la ruta heredada, `IVersionParser`. `AppUpdateInfo` solo describe **qué** actualizar (versión, patrón, canal de texto, repositorio) y se persiste en JSON **sin token**.
- El token se pide al `IGitHubTokenProvider` **una vez por operación**, solo viaja en la primera solicitud HTTP y la biblioteca nunca lo guarda ni lo persiste.
- Dos formas de usar el manager: la API nueva (`IGitHubReleaseUpdater`: `TryCheckForUpdatesAsync`, `FindUpdateAsync`, `DownloadReleaseAssetAsync`) y la heredada (`CheckForUpdatesAsync`, `DownloadUpdateAsync`), que conserva su lógica.

## 2. Guía de inicio rápido

### Ejemplo 1: configuración y proveedor de token

```csharp
using KUtilitiesCore.GitHubUpdater;

public static class Ejemplo1
{
    public static (AppUpdateInfo, EncryptedFileTokenProvider) Configurar(string rutaToken, string? tokenInicial)
    {
        var info = new AppUpdateInfo();            // JSON sin token
        info.AppVersion = "1.0.0";                 // debe ser SemVer para las APIs nuevas
        info.AssetPattern = "*.msi";
        info.GitHub.Owner = "mi-organizacion";
        info.GitHub.Repository = "mi-aplicacion";
        info.SaveChanges();

        // Persistir el token cifrado con DPAPI es una elección explícita (solo Windows).
        var proveedor = EncryptedFileTokenProvider.CreateWithDpapi(rutaToken);
        if (tokenInicial is not null)
            proveedor.SetToken(tokenInicial);      // una sola vez, al aprovisionar
        return (info, proveedor);
    }
}
```

### Ejemplo 2: buscar y descargar con integridad (repositorio privado)

```csharp
using KUtilitiesCore.GitHubUpdater;
using KUtilitiesCore.GitHubUpdater.AssetDownloader;
using KUtilitiesCore.GitHubUpdater.Helpers;
using KUtilitiesCore.GitHubUpdater.Interface;

public static class Ejemplo2
{
    public static async Task ActualizarAsync(IAppUpdateInfo info, IGitHubTokenProvider proveedor, string destino)
    {
        IGitHubReleaseUpdater updater = new GitHubUpdateManager(
            info,
            new GitHubUpdateService(info, proveedor),
            new GitHubAssetDownloader(proveedor),
            new DefaultVersionParser(),
            new WildcardAssetSelector(),
            new GitHubUpdateOptions { Channel = ReleaseChannel.Stable, RequireChecksum = true });

        UpdateCheckResult resultado = await updater.TryCheckForUpdatesAsync();   // nunca lanza
        switch (resultado.Status)
        {
            case UpdateCheckStatus.UpdateAvailable:
                try { await updater.DownloadReleaseAssetAsync(resultado.Release!, destino); }
                catch (GitHubUpdateException ex) when (ex.Reason == GitHubUpdateFailureReason.IntegrityFailure)
                {
                    // el archivo ya se borró
                }
                break;
            case UpdateCheckStatus.Failed:
                Console.WriteLine($"No se pudo comprobar: {resultado.FailureReason}");
                break;
        }
    }
}
```

La release debe publicar un asset `SHA256SUMS.txt` con el formato de `sha256sum` (`<hash>  Setup.msi`).

### Ejemplo 3: proveedor respaldado por una API de tokens de corta duración

```csharp
public sealed class ApiTokenProvider : IGitHubTokenProvider
{
    private readonly ITokenApi _api;   // servicio propio del consumidor
    private string? _token;
    private DateTimeOffset _expira;

    public ApiTokenProvider(ITokenApi api) => _api = api;

    public async ValueTask<string?> GetTokenAsync(CancellationToken cancellationToken = default)
    {
        // La caché es del proveedor: la biblioteca nunca guarda el token.
        if (_token is null || DateTimeOffset.UtcNow > _expira - TimeSpan.FromMinutes(5))
        {
            (_token, _expira) = await _api.GetInstallationTokenAsync(cancellationToken);
        }
        return _token;
    }
}
```

(Un proveedor real debe ser seguro para llamadas concurrentes; proteja la renovación con un `SemaphoreSlim`.)

### Ejemplo 4: reportar un issue

```csharp
public static Task ReportarAsync(IAppUpdateInfo info, IGitHubTokenProvider proveedor, Exception ex) =>
    new GitHubIssueReporter(info, proveedor).CreateIssueAsync("Error no controlado en el cliente", ex.ToString());
```

### Flujo

```mermaid
sequenceDiagram
    participant App
    participant Mgr as GitHubUpdateManager
    participant Prov as IGitHubTokenProvider
    participant GH as API de GitHub
    participant CDN as URL prefirmada
    App->>Mgr: DownloadReleaseAssetAsync(release, destino)
    Mgr->>Prov: GetTokenAsync (operación 1: SHA256SUMS.txt)
    Mgr->>GH: GET asset.Url + Authorization
    GH-->>CDN: 302 Location (https)
    Mgr->>CDN: GET sin Authorization
    CDN-->>Mgr: SHA256SUMS.txt
    Mgr->>Prov: GetTokenAsync (operación 2: instalador)
    Mgr->>GH: GET asset.Url + Authorization
    GH-->>CDN: 302
    Mgr->>CDN: GET sin Authorization
    CDN-->>App: bytes (DownloadProgress)
    Mgr->>Mgr: SHA-256 del temporal vs SHA256SUMS.txt
    Mgr-->>App: mueve al destino y emite Downloaded, o IntegrityFailure (temporal borrado)
```

## 3. Referencia del API principal

### `KUtilitiesCore.GitHubUpdater`

| Tipo | Miembros |
|---|---|
| `InMemoryTokenProvider : IGitHubTokenProvider` (sealed) | `InMemoryTokenProvider(string? token)`; `null` = acceso anónimo |
| `EncryptedFileTokenProvider : IGitHubTokenProvider` (sealed) | `(IEncryptionService, string filePath)`; `[SupportedOSPlatform("windows")] static CreateWithDpapi(string filePath, DataProtectionScope scope = CurrentUser)`; `FilePath`; `SetToken(string)` (escritura atómica); `ClearToken()`; `GetTokenAsync` (sin caché; `null` si no hay archivo; `InvalidOperationException` si no se puede descifrar) |
| `AppUpdateInfo : IAppUpdateInfo` (sealed) | Constructor `(string filePath = "")`; `AppVersion`, `AssetPattern`, `UpdateChannel`, `GitHub`; `SaveChanges()`, `LoadJson(string)` (ignora un `encryptedToken` heredado y restaura `API_URL`) |
| `GitHubRepositoryInfo : IGitHubRepositoryInfo` (sealed) | `Owner`, `Repository`, `API_URL = "https://api.github.com"`, `IssueLabels` |
| `GitHubUpdateService` | `(IAppUpdateInfo)` (anónimo); `(IAppUpdateInfo, IGitHubTokenProvider, HttpMessageHandler? = null)`; `Task<IReadOnlyList<GitHubRelease>> GetReleasesAsync(CancellationToken)` (hasta 100, errores tipados); `Task<GitHubRelease?> GetLatestReleaseAsync()` (heredada: `null` ante cualquier error) |
| `GitHubUpdateManager : IGitHubReleaseUpdater` | Constructor `(IAppUpdateInfo, GitHubUpdateService, GitHubAssetDownloader, IVersionParser, IAssetSelector)` y otro con `GitHubUpdateOptions` al final; `DownloadProgress`; `CheckForUpdatesAsync()` y `DownloadUpdateAsync(...)` (heredadas); `TryCheckForUpdatesAsync`, `FindUpdateAsync`, `DownloadReleaseAssetAsync` |
| `GitHubIssueReporter` | `(IAppUpdateInfo, IGitHubTokenProvider, HttpMessageHandler? = null)`; `Task CreateIssueAsync(string title, string body)` |
| `GitHubUpdateOptions` (sealed) | `Channel` (`Stable` por omisión), `RequireChecksum` (`false`), `const ChecksumAssetName = "SHA256SUMS.txt"` |
| `ReleaseChannel` (enum) | `Stable = 0`, `PreRelease = 1` |
| `GitHubUpdateException : Exception` (sealed) | `(GitHubUpdateFailureReason, string message, HttpStatusCode? = null, Exception? = null)`; `Reason`, `StatusCode` |
| `GitHubUpdateFailureReason` (enum) | `Unknown = 0`, `Unauthorized`, `Forbidden`, `NotFound`, `RateLimited`, `Network`, `Timeout`, `Canceled`, `IntegrityFailure`, `InvalidResponse`, `InvalidConfiguration`, `TokenUnavailable` |
| `UpdateCheckResult` (sealed) / `UpdateCheckStatus` | `Status` (`UpToDate`, `UpdateAvailable`, `Failed`), `Release`, `AvailableVersion`, `FailureReason`, `StatusCode`, `Error`; fábricas `UpToDate()`, `UpdateAvailable(release, version)`, `Failed(reason, error)` |

### `KUtilitiesCore.GitHubUpdater.AssetDownloader`

| Tipo | Miembros |
|---|---|
| `GitHubAssetDownloader` | `(IGitHubTokenProvider, HttpMessageHandler? = null)`; evento `DownloadProgress`; `Task DownloadAssetAsync(GitHubAsset, string destinationPath, CancellationToken)` (por la API, lanza `GitHubUpdateException`; borra el archivo ante fallo); `Task DownloadAsync(string url, string destinationPath, CancellationToken)` (heredada: no lanza, informa con `Failed`; el token solo viaja si la URL es `https`) |
| `DownloadProgressEventArgs : EventArgs` | `Status`, `Progress`, `Exception`; `static Create(...)` |
| `DownloadStatus` (enum) | `Wait`, `Downloading`, `Downloaded`, `Failed` |

### `KUtilitiesCore.GitHubUpdater.Helpers`

| Tipo | Miembros |
|---|---|
| `SemanticVersion` (sealed) | SemVer 2.0.0 con prefijo `v` opcional: `Major`, `Minor`, `Patch`, `PreRelease`, `Build`, `IsPreRelease`; `Parse`, `TryParse`; comparación y operadores (ignoran `+build`) |
| `Sha256SumsFile` (sealed) | `static Parse(string)`; `TryGetHash(string fileName, out string? sha256Hex)` |
| `GitHubRelease` | `Id`, `TagName`, `Name`, `Body`, `Draft`, `Prerelease`, `CreatedAt`, `PublishedAt`, `Assets` |
| `GitHubAsset` | `Id`, `Name`, `Label`, `ContentType`, `Size`, `Url` (API; la que sirve en repos privados), `BrowserDownloadUrl` |
| `DefaultVersionParser : IVersionParser` | `Parse` (descarta el sufijo de prelanzamiento) y `GetChannel`; solo ruta heredada |
| `WildcardAssetSelector : IAssetSelector` | `Select(assets, pattern)` |

### `KUtilitiesCore.GitHubUpdater.Interface`

| Tipo | Miembros |
|---|---|
| `IGitHubTokenProvider` | `ValueTask<string?> GetTokenAsync(CancellationToken = default)`; `null`, vacío o espacios = anónimo |
| `IGitHubReleaseUpdater : IGitHubUpdateManager` | `TryCheckForUpdatesAsync`, `FindUpdateAsync`, `DownloadReleaseAssetAsync` |
| `IAppUpdateInfo` | `AppVersion`, `AssetPattern`, `UpdateChannel`, `GitHub`, `LoadJson`, `SaveChanges` |
| `IGitHubRepositoryInfo` | `API_URL`, `IssueLabels`, `Owner`, `Repository` |
| `IGitHubUpdateManager` | `DownloadProgress`, `CheckForUpdatesAsync()`, `DownloadUpdateAsync(...)` |
| `IVersionParser`, `IAssetSelector` | Sin cambios |

### Contratos de comportamiento

- **Canales:** `Stable` solo ofrece releases sin `Prerelease` y sin identificador de prelanzamiento en el tag; `PreRelease` ofrece estables y prelanzamientos. **Ningún canal ofrece `Draft`.** El filtro de texto `UpdateChannel` se aplica además. Gana la mayor versión SemVer, no la más reciente por fecha. Los tags no SemVer se ignoran con un aviso en `Trace`.
- **Descarga:** primera solicitud a `asset.Url` con `Accept: application/octet-stream` y `Authorization` (solo si la URL es `https`); las redirecciones (301/302/303/307/308) se siguen a mano, solo a `https`, máximo 5, **sin** `Authorization`.
- **Integridad:** con `RequireChecksum`, `SHA256SUMS.txt` (máx. 1 MB) se valida **antes** de bajar el instalador; el instalador se descarga a un temporal, se compara su SHA-256 y solo entonces se mueve al destino y se emite `Downloaded`. Si algo falla o se cancela, se borra el temporal y un archivo previo en el destino se conserva. `SHA256SUMS.txt` nunca se elige como instalador. La ruta heredada `DownloadUpdateAsync` no verifica.
- **Hilos y recursos:** una instancia admite descargas concurrentes; el `HttpMessageHandler` inyectado no se libera y debe tener `AllowAutoRedirect = false` (también al final de una cadena de `DelegatingHandler`).
- **URL de la API:** las APIs nuevas exigen `API_URL` con `https` (`InvalidConfiguration`); `GetLatestReleaseAsync` no envía el token si no es `https`. Ninguna ruta envía el token a una URL que no sea `https`: `DownloadAsync` y el respaldo a `BrowserDownloadUrl` de `DownloadUpdateAsync` hacen entonces la solicitud de forma anónima (desde la `3.0.1`). `DownloadProgress` se dispara en el hilo de la continuación.
- **Cancelación:** `OperationCanceledException` sin envolver en las APIs que lanzan; `Canceled` en `TryCheckForUpdatesAsync`.

## 4. Dependencias y paquetes

| Paquete | Versión |
|---|---|
| `Newtonsoft.Json` | 13.0.4 |

| Referencia de proyecto | Wiki |
|---|---|
| `KUtiitiesCore.Encryption/KUtilitiesCore.Encryption.csproj` | [KUtilitiesCore.Encryption](KUtilitiesCore.Encryption.md) |

Acoplamientos: `EncryptedFileTokenProvider` usa `IEncryptionService` (y DPAPI de Encryption, solo Windows). GitHubUpdater depende de `KUtilitiesCore.Encryption >= 3.0.0.0`, así que ambos paquetes se publican juntos. `Helpers/Utilities.cs` usa `System.Text.Json` y Newtonsoft.

## 5. Reglas de arquitectura y restricciones

| Regla | Evidencia |
|---|---|
| El token sale de `IGitHubTokenProvider`, por operación, y nunca se guarda ni persiste en la biblioteca | `Helpers/GitHubHttp.cs`, `GitHubAssetDownloader.cs`, `GitHubUpdateService.cs` |
| `IAppUpdateInfo` e `IGitHubRepositoryInfo` no exponen el token; `SaveChanges` no lo escribe | `AppUpdateInfo.cs` |
| Fallas de GitHub, red, integridad, configuración y proveedor son `GitHubUpdateException` con `Reason` | `GitHubUpdateException.cs`, `Helpers/GitHubHttp.cs` |
| Ni el token ni su texto cifrado aparecen en mensajes, resultados, eventos ni `Trace` | `TokenLeakTests` |
| `GitHubUpdateManager` exige todas sus dependencias no nulas | `GitHubUpdateManager.cs` |

### Seguridad del token

- En una aplicación instalada en la PC del cliente, **un token presente en esa PC lo puede extraer quien use el equipo**. DPAPI `CurrentUser` no protege frente al mismo usuario ni frente a malware con su sesión; `LocalMachine` no aísla entre usuarios locales.
- Alternativas: (a) repositorio **público** con integridad (`RequireChecksum`) y sin token; (b) un intermediario del consumidor que emita tokens de corta duración detrás de `IGitHubTokenProvider` (Ejemplo 3). Use siempre un token *fine-grained* de solo lectura.
- Si otra cuenta de Windows (por ejemplo, un instalador elevado) no puede descifrar el archivo, la operación falla con `TokenUnavailable` y la aplicación debe volver a aprovisionar el token.

### Qué NO hacer

- No persistir el token con la configuración ni registrarlo: usar un proveedor.
- No crear `EncryptedFileTokenProvider` en la carpeta temporal: pasar una ruta propia (por ejemplo, `%LOCALAPPDATA%\<app>`).
- No pasar un `HttpMessageHandler` con `AllowAutoRedirect = true` (lanza `ArgumentException`).
- No configurar `API_URL` con `http`: el token no se envía y las APIs nuevas la rechazan.
- No usar `AppVersion` de cuatro partes con las APIs nuevas (`InvalidConfiguration`); usar `X.Y.Z[-pre]`.
- No esperar más de 100 releases: la paginación está fuera de alcance.
- No llamar a `CreateWithDpapi` sin guarda `OperatingSystem.IsWindows()`.

### Guía de migración 2.x → 3.0

1. `new AppUpdateInfo(servicio, ruta)` → `new AppUpdateInfo(ruta)`.
2. `info.SetPlaintextToken(t)` → `new InMemoryTokenProvider(t)` o `EncryptedFileTokenProvider.CreateWithDpapi(ruta).SetToken(t)`.
3. `new GitHubAssetDownloader(info.GetToken())` → `new GitHubAssetDownloader(proveedor)`.
4. `new GitHubIssueReporter(info)` → `new GitHubIssueReporter(info, proveedor)`.
5. `new GitHubUpdateService(info)` → `new GitHubUpdateService(info, proveedor)` (sin proveedor queda anónimo).
6. Un JSON 2.x se sigue cargando: el `encryptedToken` se ignora y el token se aprovisiona de nuevo.
7. Pasar a `IGitHubReleaseUpdater` con `GitHubUpdateOptions { RequireChecksum = true }` y publicar `SHA256SUMS.txt`.
8. Mientras no se migre, fije `2.0.1.1`.

### Puntos de extensión

- Implementar `IGitHubTokenProvider` (API propia, intermediario de tokens).
- Implementar `IVersionParser`, `IAssetSelector` o `IAppUpdateInfo`.
- Apuntar `GitHubRepositoryInfo.API_URL` a GitHub Enterprise.
