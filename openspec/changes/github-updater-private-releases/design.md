# Design: `github-updater-private-releases`

## Context

La motivación y los hallazgos H1–H11 están en `proposal.md` (Why); los requisitos observables, en `specs/`. Estas restricciones dan forma al diseño:

- **Dependencias:** `GitHubUpdater` solo puede depender de `Encryption` (`docs/adr/ARCHITECTURE.md` §3). No puede usar `Logger`, `DataAccess.Http` (Polly) ni `DataAccessException`.
- **Compilación:** ambos proyectos son `net10.0`, con `Nullable enable` y `GenerateDocumentationFile=True`. Las librerías compilan con cero advertencias y sin supresiones (`build-hygiene`), y el TFM de Encryption no cambia (`target-frameworks`).
- **Pruebas:**
  - No hay `InternalsVisibleTo`.
  - `GitHubUpdaterTests` no referencia Moq: los dobles son manuales (ADR-002).
  - La CI corre en `windows-latest`, con .NET 8 todavía (`Q-04`).
- **Estado del código:**
  - Cada clase crea un `HttpClient` por llamada.
  - El token vive en `AppUpdateInfo` como `SecureString` más un `EncryptedToken` que nunca se volvía a leer (H11).
  - `GitHubIssueReporter` lee el token de `IAppUpdateInfo`.
- **Riesgo:** en una aplicación standalone, cualquier token presente en la PC lo puede extraer quien use esa PC (ver `proposal.md`). Por eso el token se separa de la configuración y se obtiene detrás de una abstracción.

## Goals / Non-Goals

**Goals:**

- Que el origen del token sea intercambiable sin cambiar firmas: memoria, archivo cifrado o un servicio del consumidor.
- Contratos públicos nuevos completos y documentados antes de implementar.
- Una sola lógica HTTP interna (token, solicitud, mapa de errores y redirección), compartida por el servicio, el descargador y el reporter.
- Que la ruta nueva se pueda probar entera sin red.

**Non-Goals:**

- Implementar el intermediario o la API de tokens: es responsabilidad del consumidor, con un ejemplo en el wiki.
- Renovar el token ante un 401: queda diferido (ver D10).
- Migrar la ruta heredada al modelo de errores nuevo o al orden por versión.
- Introducir `IHttpClientFactory`, inyección de dependencias o reintentos.

## Contratos

Todas las firmas llevan XML doc en español que explica propósito y razón. Llevan además `<example>` `IGitHubTokenProvider`, `EncryptedFileTokenProvider`, `SemanticVersion`, `IGitHubReleaseUpdater` y `Sha256SumsFile`.

### Encryption

```csharp
// FactoryEncryptionService (sin #if)
[SupportedOSPlatform("windows")]
public static IEncryptionService GetDPAPIEncryptionService(DataProtectionScope scope = DataProtectionScope.CurrentUser);
// Fuera de Windows: PlatformNotSupportedException("DPAPI solo está disponible en Windows.")
// DPAPIEncryptServise (interna, sin #if): [SupportedOSPlatform("windows")]
```

### GitHubUpdater: token

```csharp
namespace KUtilitiesCore.GitHubUpdater.Interface;
public interface IGitHubTokenProvider
{
    // null, vacío o espacios = acceso anónimo. Debe ser seguro para llamadas concurrentes.
    ValueTask<string?> GetTokenAsync(CancellationToken cancellationToken = default);
}

namespace KUtilitiesCore.GitHubUpdater;
public sealed class InMemoryTokenProvider : IGitHubTokenProvider
{
    public InMemoryTokenProvider(string? token);
}

public sealed class EncryptedFileTokenProvider : IGitHubTokenProvider
{
    public EncryptedFileTokenProvider(IEncryptionService encryptionService, string filePath);
    [SupportedOSPlatform("windows")]
    public static EncryptedFileTokenProvider CreateWithDpapi(string filePath, DataProtectionScope scope = DataProtectionScope.CurrentUser);
    public string FilePath { get; }
    public void SetToken(string token);   // cifra y reemplaza el archivo de forma atómica; crea la carpeta
    public void ClearToken();             // borra el archivo; idempotente
    public ValueTask<string?> GetTokenAsync(CancellationToken cancellationToken = default); // null si no existe el archivo
}
```

### GitHubUpdater: otros tipos nuevos

| Tipo | Namespace | Firma principal |
| :-- | :-- | :-- |
| `SemanticVersion` (sealed, inmutable) | `.Helpers` | `Major`, `Minor`, `Patch` (`int`); `PreRelease`, `Build` (`string`, vacíos si no hay); `IsPreRelease`; `static Parse(string)`; `static TryParse(string?, [NotNullWhen(true)] out SemanticVersion?)`; `IComparable<SemanticVersion>`, `IEquatable<SemanticVersion>`, operadores; `ToString()` normalizado sin `v`. La igualdad y el hash ignoran `Build`. |
| `Sha256SumsFile` (sealed) | `.Helpers` | `static Parse(string content)`; `bool TryGetHash(string fileName, [NotNullWhen(true)] out string? sha256Hex)`. |
| `ReleaseChannel` (enum) | raíz | `Stable = 0`, `PreRelease = 1`. |
| `GitHubUpdateOptions` (sealed) | raíz | `Channel { get; set; } = Stable`; `bool RequireChecksum { get; set; }`; `const string ChecksumAssetName = "SHA256SUMS.txt"`. |
| `GitHubUpdateFailureReason` (enum) | raíz | `Unknown = 0`, `Unauthorized`, `Forbidden`, `NotFound`, `RateLimited`, `Network`, `Timeout`, `Canceled`, `IntegrityFailure`, `InvalidResponse`, `InvalidConfiguration`, `TokenUnavailable`. |
| `GitHubUpdateException : Exception` (sealed) | raíz | `(GitHubUpdateFailureReason reason, string message, HttpStatusCode? statusCode = null, Exception? innerException = null)`; `Reason`, `StatusCode`. Sin constructor de serialización (SYSLIB0051). |
| `UpdateCheckStatus` (enum) | raíz | `UpToDate`, `UpdateAvailable`, `Failed`. |
| `UpdateCheckResult` (sealed, inmutable) | raíz | `Status`, `Release?`, `AvailableVersion?`, `FailureReason?`, `StatusCode?`, `Error?`; fábricas públicas `UpToDate()`, `UpdateAvailable(GitHubRelease, SemanticVersion)`, `Failed(GitHubUpdateFailureReason, Exception)`. |
| `IGitHubReleaseUpdater : IGitHubUpdateManager` | `.Interface` | `Task<UpdateCheckResult> TryCheckForUpdatesAsync(CancellationToken = default)`; `Task<GitHubRelease?> FindUpdateAsync(CancellationToken = default)`; `Task<GitHubAsset> DownloadReleaseAssetAsync(GitHubRelease, string destinationPath, CancellationToken = default)`. |

### GitHubUpdater: cambios en tipos existentes

| Tipo | Cambio | Compatibilidad |
| :-- | :-- | :-- |
| `IAppUpdateInfo` | Se eliminan `GetToken()` y `SetPlaintextToken(string)`. | **BREAKING** |
| `IGitHubRepositoryInfo` / `GitHubRepositoryInfo` | Se elimina `EncryptedToken`. | **BREAKING** |
| `AppUpdateInfo` | El constructor pasa a `(string filePath = "")`: sin `IEncryptionService` ni clave literal. `SaveChanges` no escribe token; `LoadJson` ignora `encryptedToken` y restaura `API_URL`. | **BREAKING** (`new AppUpdateInfo()` sigue compilando) |
| `Helpers/GitHubRepositoryInfoExt` (interno) | Se elimina. | — |
| `GitHubAsset` | `string? Url` (`url`): URL de la API del asset. | Aditivo |
| `GitHubUpdateService` | Constructor `(IAppUpdateInfo info, IGitHubTokenProvider tokenProvider, HttpMessageHandler? httpMessageHandler = null)`; `(IAppUpdateInfo)` pasa a ser anónimo; `Task<IReadOnlyList<GitHubRelease>> GetReleasesAsync(CancellationToken = default)`. | Comportamiento |
| `GitHubAssetDownloader` | `(SecureString)` se reemplaza por `(IGitHubTokenProvider tokenProvider, HttpMessageHandler? httpMessageHandler = null)`; `Task DownloadAssetAsync(GitHubAsset, string, CancellationToken = default)`. | **BREAKING** |
| `GitHubIssueReporter` | `(IAppUpdateInfo)` se reemplaza por `(IAppUpdateInfo info, IGitHubTokenProvider tokenProvider)`. | **BREAKING** |
| `GitHubUpdateManager` | Implementa `IGitHubReleaseUpdater`; constructor adicional con `GitHubUpdateOptions`. | Aditivo |

### Mapa de errores (consulta, descarga y token)

| Condición | `Reason` | Mensaje (en español; nunca incluye el token, texto cifrado ni URLs con query) |
| :-- | :-- | :-- |
| El proveedor lanza (no por cancelación del llamador) | `TokenUnavailable` | «No se pudo obtener el token de GitHub del proveedor configurado.» |
| 401 | `Unauthorized` | «GitHub rechazó las credenciales (401). Verifique que el token sea válido, no haya expirado y tenga acceso al repositorio.» |
| 403/429 con `x-ratelimit-remaining: 0` o `retry-after` | `RateLimited` | «Se alcanzó el límite de solicitudes de la API de GitHub. Intente de nuevo más tarde.» |
| Otro 403 | `Forbidden` | «GitHub denegó el acceso (403). El token no tiene permiso de lectura sobre el contenido del repositorio.» |
| 404 | `NotFound` | «No se encontró el recurso en GitHub (404). Verifique propietario, repositorio y que el token tenga acceso al repositorio privado.» |
| Otro código no exitoso, JSON inválido, redirección `http` o más de 5 redirecciones | `InvalidResponse` | «GitHub devolvió una respuesta inesperada ({código}).» / «La respuesta de GitHub no es una lista de releases válida.» / «Redirección insegura o excesiva al descargar el asset.» |
| `HttpRequestException` o `IOException` del flujo HTTP | `Network` | «No se pudo comunicar con GitHub: error de red.» |
| `TaskCanceledException` sin cancelación del llamador | `Timeout` | «La solicitud a GitHub excedió el tiempo de espera.» |
| Cancelación del llamador | Se propaga `OperationCanceledException`; en `TryCheck`, `Canceled` | «La consulta de actualizaciones fue cancelada.» |
| Integridad | `IntegrityFailure` | «La release no contiene SHA256SUMS.txt…» / «El asset '{nombre}' no está listado en SHA256SUMS.txt…» / «El SHA-256 de '{nombre}' no coincide: esperado {h1}, obtenido {h2}.» |
| `AppVersion` no es SemVer; ningún asset coincide | `InvalidConfiguration` | «La versión actual '{v}' no es una versión semántica válida (X.Y.Z[-pre]).» / «Ningún asset de la release coincide con el patrón '{p}'.» |
| Excepción inesperada en `TryCheck` | `Unknown` | Mensaje de la excepción original. |

`EncryptedFileTokenProvider` usa este mensaje cuando no puede descifrar (`InvalidOperationException`): «No se pudo descifrar el token almacenado. Vuelva a aprovisionarlo con SetToken.»

### Propiedad de recursos, hilos y orden

- **Proveedor y `HttpMessageHandler` inyectados:** los libera quien los creó. La biblioteca usa `new HttpClient(handler, disposeHandler: false)` por operación.
- **Sin manejador:** las APIs nuevas crean un `SocketsHttpHandler { AllowAutoRedirect = false }` por operación y lo liberan al terminar. Un `HttpClientHandler` o `SocketsHttpHandler` inyectado con `AllowAutoRedirect = true`, directamente o al final de una cadena de `DelegatingHandler`, produce `ArgumentException`.
- **Token:** se pide **una vez por operación**, antes de la primera solicitud. Se guarda en una variable local y solo viaja en el encabezado de esa primera solicitud. Con verificación de integridad, leer `SHA256SUMS.txt` y descargar el instalador son dos operaciones, y cada una consulta al proveedor.
- **Archivos:**
  - Sin integridad, el descargador crea el destino con `FileMode.Create` y lo borra ante cualquier fallo o cancelación de la ruta nueva. Con integridad, escribe en un temporal de la misma carpeta y el destino no se toca hasta verificar (D8).
  - `SHA256SUMS.txt` se lee en memoria (máximo 1 MB; si lo supera, `InvalidResponse`) con un método `internal` que no emite progreso.
  - `EncryptedFileTokenProvider.SetToken` escribe un archivo temporal en la misma carpeta y luego hace `File.Move(..., overwrite: true)`.
- **Hilos:**
  - No hay estado mutable compartido entre operaciones y todo `await` usa `ConfigureAwait(false)`.
  - `DownloadProgress` se dispara en el hilo de la continuación: la interfaz de usuario debe hacer el cambio de hilo.
  - Los proveedores incluidos son seguros para llamadas concurrentes.
- **Orden en `DownloadReleaseAssetAsync`:**
  1. Validar los argumentos.
  2. Elegir el asset, excluyendo `SHA256SUMS.txt`.
  3. Si `RequireChecksum`: leer y analizar `SHA256SUMS.txt` y exigir la línea del asset **antes** de descargar el instalador.
  4. Descargar por la API (a un temporal si hay verificación).
  5. Con verificación: calcular el SHA-256 del temporal y comparar. Si no coincide: borrar el temporal, emitir `Failed` y lanzar. Si coincide: mover al destino y emitir `Downloaded`.
  6. Devolver el asset.
  - Las fallas de los pasos 1 a 3 lanzan sin emitir eventos de progreso (P-13).

### Precisiones posteriores al apply (2026-12-03)

- `GetReleasesAsync` y `FindUpdateAsync` exigen `API_URL` absoluta `https`, propietario y repositorio (`InvalidConfiguration`); la ruta heredada omite `Authorization` si `API_URL` no es `https`.
- `UpdateChannel` en blanco no filtra.
- `GitHubIssueReporter(info, tokenProvider, HttpMessageHandler? = null)`; una falla del proveedor es `TokenUnavailable`.
- `LoadJson` acepta `apI_URL` (nombre que escribía 2.x) y `apiUrl`.
- En el orden de `DownloadReleaseAssetAsync`, los pasos de descarga, verificación y entrega siguen D8.

## Decisions

### D1. Un único `GitHubUpdateException` con `Reason`, no una jerarquía

La interfaz de usuario decide por causa (`switch` sobre `Reason`) y el mismo motivo viaja en `UpdateCheckResult.FailureReason`. **Alternativa rechazada:** una subclase por causa: once tipos casi vacíos que obligan a un `catch` por tipo.

### D2. Cancelación: `OperationCanceledException` en las APIs que lanzan, `Canceled` en `TryCheck`

Sigue la convención de .NET. `Timeout` se distingue de la cancelación porque el token del llamador no está cancelado.

### D3. API nueva en una interfaz nueva (`IGitHubReleaseUpdater`)

Agregar miembros a `IGitHubUpdateManager` rompería a sus implementadores. La interfaz nueva hereda de la anterior y el consumidor la puede simular con las fábricas de `UpdateCheckResult`.

### D4. Opciones en `GitHubUpdateOptions`, no en `IAppUpdateInfo`

El canal y la integridad son política del actualizador, no datos persistidos. **Alternativa rechazada:** valores reservados de `UpdateChannel`, que choca con su uso actual como filtro de texto.

### D5. SemVer estricto y sin `Draft` en ningún canal

Los tags inválidos se ignoran con un aviso en `Trace`. `Draft` se excluye siempre (decisión del desarrollador). `PreRelease` incluye las versiones estables, para que el paso de `rc` a la final funcione. `Stable` exige que el tag no tenga identificador de prelanzamiento.

### D6. Redirección manual con el token solo en la primera solicitud

El token nunca llega al host de la URL prefirmada. Solo se aceptan destinos `https`, con un máximo de 5 saltos. La URL prefirmada es una credencial temporal: nunca se escribe en mensajes ni en `Trace`.

### D7. `DownloadUpdateAsync` heredado

Consulta al proveedor una vez. Si hay token y `asset.Url` es una URL absoluta `https`, descarga por la API; si no, usa `BrowserDownloadUrl` como antes. Captura las excepciones de la descarga (ya emitieron `Failed`) para conservar su contrato de no lanzar, y no verifica integridad.

### D8. Integridad sobre un temporal; `Downloaded` solo tras verificar

El descargador sigue ajeno a la integridad (SRP): recibe del manager una verificación que ejecuta sobre un archivo temporal de la misma carpeta, antes de moverlo al destino y emitir `Downloaded`. Ante cualquier excepción borra el temporal y emite `Failed`, de modo que el destino nunca contiene un archivo sin verificar y un instalador previo válido se conserva. `SHA256SUMS.txt` se valida antes de bajar el instalador para fallar rápido. **Alternativas rechazadas:** verificar sobre el destino después de `Downloaded` (quien instala al recibir el evento ejecuta un archivo sin verificar; hallazgo M1 de la revisión adversarial) e `IncrementalHash` durante la escritura (acopla las dos responsabilidades).

### D9. Registro con `System.Diagnostics.Trace` en el código nuevo

`TRACE` está definido en Debug y en Release, así que las pruebas pueden observarlo en ambas configuraciones; la CI prueba en Release. Las clases de prueba que capturan `Trace` usan `[DoNotParallelize]`.

### D10. `IGitHubTokenProvider`: asíncrono, por operación, `string?`

- **Asíncrono (`ValueTask`):** un proveedor respaldado por una API necesita red, y el caso en memoria no paga una asignación.
- **Por operación:** un token de una hora (por ejemplo, de instalación de una GitHub App emitido por un intermediario) no deja colgada una aplicación que pasa el día abierta, y rotar el token no exige recrear objetos.
- **`string?` y no `SecureString`:** en .NET moderno `SecureString` no protege nada (Microsoft desaconseja usarlo en código nuevo) y el texto plano aparece de todos modos al armar el encabezado.
- **La caché es del proveedor:** la biblioteca nunca guarda el token. Un proveedor de API decide cuánto tiempo conservarlo, con margen antes de que expire.
- **Alternativas rechazadas:** un delegado `Func<CancellationToken, Task<string?>>`, que se descubre peor y no admite crecer; un token fijo en el constructor, que es el problema actual.
- **Diferido:** un `InvalidateAsync` para renovar el token ante un 401 se puede agregar después como miembro por defecto de la interfaz sin romper a nadie.

### D11. El token sale de la configuración (incompatible, `v3.0.0.0`)

`IAppUpdateInfo` describe qué actualizar, no con qué credencial. Mantener el token ahí obligaba a persistirlo junto con la configuración y a conservar la clave literal. Al eliminarlo:

- H8 desaparece.
- H11 deja de importar: el token persistido nunca se leía, así que nadie dependía de él.
- Persistir el token pasa a ser una elección explícita (`EncryptedFileTokenProvider`).

**Alternativa rechazada:** conservarlo con `[Obsolete]` y fábricas DPAPI en `AppUpdateInfo`. Dejaba dos formas de persistir el token y exigía `NoWarn` en las pruebas. No hay consumidores conocidos (decisión del desarrollador).

### D12. DPAPI en Encryption con anotación de plataforma, no con TFM

Se quitan los `#if` y se agregan `[SupportedOSPlatform("windows")]` y la guarda `OperatingSystem.IsWindows()`. Así no hace falta `net10.0-windows` y el consumidor recibe `CA1416` si llama sin guarda. **Alternativa rechazada:** un servicio DPAPI propio en GitHubUpdater, que duplica código.

### D13. `EncryptedFileTokenProvider`: archivo propio, sin caché, ruta obligatoria

- **Archivo propio, separado del JSON de configuración:** se puede borrar o rotar sin tocar la configuración.
- **Sin caché:** descifra en cada llamada (la operación es barata), así el texto plano vive lo menos posible y un `SetToken` hecho por otro proceso se ve de inmediato.
- **Ruta obligatoria:** sin valor por defecto en `%TEMP%`. El XML doc recomienda `%LOCALAPPDATA%\<app>`.
- **Escritura atómica:** ningún lector ve contenido a medias.
- **Bloqueo por archivo:** dentro de un proceso, lecturas y escrituras de la misma ruta se turnan, porque Windows no reemplaza un archivo abierto por un lector. Entre procesos solo hay reintentos.
- **Si no se puede descifrar:** lanza `InvalidOperationException` sin datos. La biblioteca lo convierte en `TokenUnavailable` y la aplicación puede pedir que se vuelva a aprovisionar el token.

### D14. Una falla del proveedor es `TokenUnavailable`, sin enviar solicitud

Así se distingue «no pude obtener el token» (por ejemplo, el intermediario está caído) de «GitHub rechazó el token» (`Unauthorized`). **Alternativa rechazada:** reutilizar `InvalidConfiguration`, que mezcla un error transitorio con uno de configuración.

## Reutilización

| Componente | Opción (`docs/reuse-first.md`) | Motivo |
| :-- | :-- | :-- |
| DPAPI | **A.** `Encryption` (`GetDPAPIEncryptionService`), corregido | Ya existe; solo faltaba compilarlo. |
| Cifrado del archivo de token | **A.** `IEncryptionService` de `Encryption` | Es el contrato existente; permite DPAPI o una clave propia. |
| Proveedor de token | **C.** `IGitHubTokenProvider` y dos implementaciones en GitHubUpdater | Nada en la solución ni en la BCL modela «obtener un token por operación». `Microsoft.Extensions.*` no tiene un equivalente sin agregar dependencias. |
| Versión SemVer | **C.** `SemanticVersion` propio | `NuGet.Versioning` acepta cuatro partes y compara prelanzamientos sin distinguir mayúsculas, a diferencia de SemVer 2. `Semver` (MIT) es una dependencia transitiva nueva. |
| HTTP, redirección y tiempo de espera | **B.** BCL (`HttpClient`, `SocketsHttpHandler`) | Sin paquetes nuevos. `Microsoft.Extensions.Http` y Polly serían dependencias nuevas y quedan fuera de los límites de la arquitectura. |
| SHA-256 y hexadecimal | **B.** BCL (`SHA256.HashDataAsync`, `Convert.ToHexString`) | `HashService` es PBKDF2 para contraseñas. |
| Escritura atómica | **B.** BCL (`File.Move(src, dst, overwrite: true)`) | En el mismo volumen es atómico en NTFS. |
| JSON | **A.** `Helpers.Utilities.FromJson` | Ya está en uso. |
| Registro | **B.** `System.Diagnostics.Trace` | `Logger` queda fuera de los límites; `Microsoft.Extensions.Logging` sería una dependencia nueva. |
| Manejador HTTP falso | **C.** Doble manual | ADR-002; Moq no está referenciado en `GitHubUpdaterTests`. |
| Excepción tipada | **C.** `GitHubUpdateException` | `DataAccessException` queda fuera de los límites. |

## Risks / Trade-offs

- [El token en el cliente se puede extraer (DPAPI `CurrentUser` no protege contra el mismo usuario ni contra malware)] → Es inherente a una aplicación standalone. El wiki documenta las alternativas: repositorio público con integridad, o un intermediario con tokens de corta duración detrás de `IGitHubTokenProvider`.
- [Un proveedor de API agrega latencia a cada operación] → El proveedor guarda el token en caché hasta poco antes de que expire (D10). La biblioteca lo consulta una sola vez por operación.
- [El token como `string` vive en el montón administrado hasta que lo recoge el GC] → Se acepta y se documenta: `SecureString` no lo evitaba.
- [DPAPI `CurrentUser` y otra cuenta de Windows (instalador elevado)] → `GetTokenAsync` lanza, la operación devuelve `TokenUnavailable` y la aplicación pide volver a aprovisionar. El wiki recomienda aprovisionar por usuario, o usar `LocalMachine` sabiendo que no aísla entre usuarios locales.
- [Cambio incompatible para quien usara 2.x desde nuget.org] → Versión mayor `v3.0.0.0`, notas de versión y guía de migración.
- [GitHub responde 404, no 403, cuando el token no ve un repo privado] → El mensaje de `NotFound` menciona el acceso del token.
- [Más de 100 releases] → Fuera de alcance; documentado.
- [`Trace.Listeners` es global en las pruebas] → `[DoNotParallelize]`.
- [La CI no corre las pruebas para plataformas distintas de Windows] → `[OSCondition]`; el reporte del paso N+1 registra la cobertura parcial.

## Migration Plan

**Consumidores de 2.x (wiki, README y notas de versión):**

1. `new AppUpdateInfo(servicio, ruta)` → `new AppUpdateInfo(ruta)`.
2. `info.SetPlaintextToken(t)` → aprovisionar con un proveedor:
   - Solo en memoria: `new InMemoryTokenProvider(t)`.
   - Persistido: `EncryptedFileTokenProvider.CreateWithDpapi(ruta).SetToken(t)`.
3. `new GitHubAssetDownloader(info.GetToken())` → `new GitHubAssetDownloader(proveedor)`.
4. `new GitHubIssueReporter(info)` → `new GitHubIssueReporter(info, proveedor)`.
5. `new GitHubUpdateService(info)` → `new GitHubUpdateService(info, proveedor)`. Sin proveedor, el servicio queda anónimo.
6. Un JSON 2.x se sigue cargando: el `encryptedToken` se ignora y el token se aprovisiona de nuevo.
7. Usar `IGitHubReleaseUpdater` con `GitHubUpdateOptions { Channel, RequireChecksum = true }` y publicar `SHA256SUMS.txt` en cada release.

**Versión y publicación:**

- `NuGet.yml` publica toda la suite con la versión del tag: **`v3.0.0.0`**.
- `GitHubUpdater` depende de `KUtilitiesCore.Encryption` `>= 3.0.0.0`, así que los dos paquetes se publican juntos.
- Camino normal: etiquetar `v3.0.0.0` después de fusionar en `master`. (Corrección 2026-12-03: no estaba bloqueado, porque `global.json` hacía usar el SDK 10 del runner; los workflows ya instalan .NET 10, `Q-04` resuelta.)
- Camino manual, solo el desarrollador: `dotnet pack` de los dos proyectos con `-c Release /p:Version=3.0.0.0 -o ./nupkgs` y `dotnet nuget push` a la fuente acordada.
- El agente solo verifica el empaquetado local en una carpeta temporal.

**Reversión:** los consumidores fijan `2.0.1.1`. No hay migración de datos: el JSON nuevo es el mismo, sin el campo `encryptedToken`.

## Open Questions

- Fuente de publicación (nuget.org o GitHub Packages) y momento de resolver `Q-04`. Solo afectan a la publicación posterior. **SUPUESTO:** nuget.org.
