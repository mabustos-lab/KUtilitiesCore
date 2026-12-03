# Tasks: `github-updater-private-releases`

## Encabezado

- **Change:** `github-updater-private-releases` (brief `docs/briefs/github-updater-private-releases.md`; revisión del 2026-12-01: `IGitHubTokenProvider`).
- **Rama:** `feature/github-updater-private-releases`, desde `Dev-NET10`.
- **Paquetes:** `KUtilitiesCore.GitHubUpdater` (**BREAKING**) y `KUtilitiesCore.Encryption` (aditivo). La versión de la suite pasa a `v3.0.0.0`.

## Visión general (SOLID)

- **SRP:** cada pieza tiene una sola responsabilidad.
  - El proveedor entrega el token.
  - `AppUpdateInfo` solo describe qué actualizar.
  - `SemanticVersion` compara versiones.
  - `Sha256SumsFile` interpreta el archivo de sumas.
  - El descargador transfiere bytes.
  - El manager orquesta.
- **OCP:** el origen del token (memoria, archivo cifrado o API del consumidor) cambia sin tocar la biblioteca.
- **ISP:** `IGitHubTokenProvider` tiene un solo método.
- **DIP:** el proveedor, el `HttpMessageHandler` y el `IEncryptionService` se inyectan.
- **LSP:** `GitHubUpdateManager` sigue cumpliendo el contrato de `IGitHubUpdateManager`.

## Contexto de arquitectura

| Capa | Proyecto | Qué cambia |
| :-- | :-- | :-- |
| Dependencia | `KUtiitiesCore.Encryption` | DPAPI compilado en `net10.0` con `[SupportedOSPlatform("windows")]` |
| Contratos | `KUtilitiesCore.GitHubUpdater` (`Interface/`, raíz, `Helpers/`) | `IGitHubTokenProvider`, tipos nuevos e `IGitHubReleaseUpdater`; el token sale de `IAppUpdateInfo` e `IGitHubRepositoryInfo` |
| Implementación | `KUtilitiesCore.GitHubUpdater` | Proveedores, HTTP interno, servicio, descargador, manager, `AppUpdateInfo` y `GitHubIssueReporter` |
| Pruebas | `KUtilitiesCore.GitHubUpdaterTests`, `KUtilitiesCoreTests/Encryption` | MSTest con manejador falso; DPAPI solo en Windows; migración de dos pruebas |
| UI | — | No se toca (sin checklist manual) |

## Pasos de implementación

## 0. Configuración: crear la rama de la característica (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Crear `feature/github-updater-private-releases` desde `Dev-NET10` actualizado (`git switch Dev-NET10; git pull; git switch -c feature/github-updater-private-releases`) y verificar con `git branch --show-current`
- [x] 0.2 Registrar la línea base: `dotnet build KUtilitiesCore.sln` (número de advertencias; hoy 30 en pruebas) y `dotnet test --solution KUtilitiesCore.sln` (resultados; la falla 401 de `GitHubUpdateServiceTest` es preexistente)

## 1. Encryption: DPAPI disponible en net10.0 (TDD)

- [x] 1.1 Escribir `KUtilitiesCoreTests/Encryption/DpapiEncryptionServiceTests.cs` (`[SupportedOSPlatform("windows")]`, `[OSCondition(OperatingSystems.Windows)]`) con estos casos, y verificar que **no compila** (rojo):
  - ida y vuelta con `CurrentUser` y con `LocalMachine`;
  - el resultado es Base64 y distinto del original;
  - cadena vacía;
  - `FormatException` y `CryptographicException`.
- [x] 1.2 Agregar `GetDPAPIEncryptionService_OnNonWindows_ThrowsPlatformNotSupported` con `[OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]`, que exige el mensaje «DPAPI solo está disponible en Windows.»
- [x] 1.3 Quitar `#if windows` de `DPAPIEncryptServise.cs` y `#if WINDOWS` de `FactoryEncryptionService.cs`. Anotar ambos con `[SupportedOSPlatform("windows")]`, agregar la guarda `OperatingSystem.IsWindows()` y el XML doc en español. Verificar que `dotnet test --project KUtilitiesCoreTests --filter "FullyQualifiedName~DpapiEncryptionServiceTests"` pasa en verde y que `dotnet build KUtiitiesCore.Encryption` termina sin advertencias (incluida `CA1416`)
- [x] 1.4 Verificar que `KUtilitiesCore.Encryption.csproj` sigue en `net10.0` con las mismas `PackageReference`, y que el `.xml` generado contiene `GetDPAPIEncryptionService`
- [x] 1.5 Actualizar `docs/KUtilitiesCore.Encryption.md` y `KUtiitiesCore.Encryption/README.md`. En el wiki: quitar la regla «No llamar a `GetDPAPIEncryptionService`…», documentar `[SupportedOSPlatform]` y `PlatformNotSupportedException`, y corregir la versión de `ProtectedData` a 11.0.0. Verificar que cada firma citada coincide con el código

## 2. Infraestructura de pruebas sin red

- [x] 2.1 Crear `KUtilitiesCore.GitHubUpdaterTests/TestDoubles/`:
  - `FakeHttpMessageHandler.cs`: respuestas por URL o por cola, y registro de método, URI y encabezados de cada solicitud;
  - `TraceCapture.cs`: un escucha de `Trace` que se retira con `Dispose`;
  - `CountingTokenProvider.cs`: secuencia de tokens o excepción, y contador de llamadas;
  - `PrefixEncryptionService.cs`: antepone `ENC:` al cifrar y falla con un texto sin prefijo.

  Verificar con una prueba de humo de cada doble.

## 3. Proveedores de token (TDD)

- [x] 3.1 Escribir `InMemoryTokenProviderTests.cs` y `EncryptedFileTokenProviderTests.cs` y verificar el rojo. Casos:
  - valor constante, y `null` como anónimo;
  - `SetToken` crea la carpeta y el archivo contiene solo el texto cifrado;
  - lectura desde otra instancia;
  - archivo inexistente → `null`;
  - `ClearToken` idempotente;
  - argumentos inválidos → `ArgumentNullException`/`ArgumentException`;
  - contenido indescifrable → `InvalidOperationException` sin el texto cifrado en el mensaje;
  - 100 lecturas en paralelo durante un `SetToken` → token viejo o nuevo, sin excepciones;
  - `CreateWithDpapi` con `CurrentUser` y `LocalMachine` (`[OSCondition]`), y `PlatformNotSupportedException` fuera de Windows.

  Cada prueba usa una carpeta temporal propia que se borra al terminar.
- [x] 3.2 Implementar `Interface/IGitHubTokenProvider.cs`, `InMemoryTokenProvider.cs` y `EncryptedFileTokenProvider.cs` (escritura atómica con archivo temporal y `File.Move(..., overwrite: true)`; sin caché). XML doc en español con `<example>`, la recomendación de `%LOCALAPPDATA%` y la limitación de DPAPI (`CurrentUser` no protege contra el mismo usuario; `LocalMachine` no aísla entre usuarios). Verificar `--filter "FullyQualifiedName~TokenProviderTests"` en verde y `dotnet build KUtilitiesCore.GitHubUpdater` sin advertencias

## 4. El token sale de la configuración (BREAKING, TDD)

- [x] 4.1 Escribir `AppUpdateInfoConfigurationTests.cs` y verificar el rojo:
  - el JSON de `SaveChanges` no tiene propiedades de token;
  - `LoadJson` de un JSON 2.x con `encryptedToken` y `apiUrl` no lanza, restaura `API_URL`, `Owner`, `Repository`, `AppVersion`, `AssetPattern` y `UpdateChannel`, e ignora el token;
  - por reflexión, `IAppUpdateInfo` no expone `GetToken` ni `SetPlaintextToken`, e `IGitHubRepositoryInfo` no expone `EncryptedToken`.
- [x] 4.2 Eliminar `GetToken()`, `SetPlaintextToken(string)`, `EncryptedToken` (de la interfaz y de la clase), `Helpers/GitHubRepositoryInfoExt.cs`, el campo `secureToken`, el parámetro `IEncryptionService` y la clave literal de `AppUpdateInfo`. El constructor pasa a `(string filePath = "")` y `LoadJson` restaura `API_URL`. Verificar 4.1 en verde
- [x] 4.3 Cambiar los constructores para que el token venga del proveedor, conservando la lógica heredada:
  - `GitHubAssetDownloader(IGitHubTokenProvider, HttpMessageHandler? = null)`; `DownloadAsync` consulta al proveedor y omite `Authorization` sin token;
  - `GitHubUpdateService(IAppUpdateInfo, IGitHubTokenProvider, HttpMessageHandler? = null)`, más `(IAppUpdateInfo)` como anónimo; `GetLatestReleaseAsync` consulta al proveedor y devuelve `null` si este lanza;
  - `GitHubIssueReporter(IAppUpdateInfo, IGitHubTokenProvider)` con `ArgumentNullException`.

  Pruebas mínimas con el manejador falso: `GitHubIssueReporterTests` (el token del proveedor llega en `Authorization`; argumentos nulos) y `GitHubUpdateServiceLegacyTests` (un proveedor que lanza da `null`). Verificar en verde
- [x] 4.4 Migrar las pruebas existentes que usan la API eliminada. Verificar que compilan y pasan:
  - `AppUpdateInfoTests`: quitar `SetPlaintextToken` y la lectura de `GITHUB_TOKEN`, conservando las aserciones de propiedades;
  - `GitHubUpdateServiceTests`: pasar al patrón de integración opcional (`KUTILS_IT_*`, `Assert.Inconclusive` si faltan) con `InMemoryTokenProvider`. Deja de fallar con 401 sin token.
- [x] 4.5 Verificar que `dotnet build KUtilitiesCore.sln` compila sin errores ni advertencias nuevas y que ningún otro proyecto de la solución usaba la API eliminada (`grep` de `GetToken|SetPlaintextToken|EncryptedToken` sin resultados fuera de `openspec/` y `docs/`)

## 5. SemanticVersion (TDD)

- [x] 5.1 Escribir `SemanticVersionTests.cs` con `[DataRow]` y verificar el rojo:
  - precedencia: `rc.1 < final`, `rc.2 > rc.1`, `rc.10 > rc.2`, `1.2.4 > 1.2.3`, y alfanumérico frente a numérico;
  - igualdad con prefijo `v`/`V` y con `+build`;
  - `GetHashCode` coherente, operadores y `ToString()`;
  - inválidos (`1.2`, `1.2.3.4`, `01.2.3`, `1.2.3-`, `1.2.3-rc..1`, `release-1.2.3`, vacío, `null`, desbordamiento) → `TryParse` devuelve `false` y `Parse` lanza `FormatException` en español.
- [x] 5.2 Implementar `Helpers/SemanticVersion.cs` con XML doc y `<example>`. Verificar `--filter "FullyQualifiedName~SemanticVersionTests"` en verde y que `DefaultVersionParserTests` no cambian

## 6. Modelo de errores, resultado y opciones

- [x] 6.1 Escribir `UpdateCheckResultTests.cs` y `GitHubUpdateExceptionTests.cs` (fábricas, propiedades, `InnerException`, valores por defecto de `GitHubUpdateOptions`) y verificar el rojo
- [x] 6.2 Implementar `ReleaseChannel`, `GitHubUpdateOptions`, `GitHubUpdateFailureReason` (con `Unknown = 0` y `TokenUnavailable`), `GitHubUpdateException` (sin constructor de serialización), `UpdateCheckStatus`, `UpdateCheckResult` e `Interface/IGitHubReleaseUpdater.cs` según `design.md`. Verificar en verde y la compilación de la librería sin advertencias

## 7. HTTP interno y consulta de releases (TDD)

- [x] 7.1 Escribir `GitHubUpdateServiceReleasesTests.cs` y verificar el rojo:
  - `GetReleasesAsync` envía `GET {API_URL}/repos/{owner}/{repo}/releases?per_page=100` con `User-Agent`, `Accept: application/vnd.github+json` y `Authorization` solo si el proveedor devuelve un token;
  - el proveedor se consulta una vez por operación, y un token rotado se usa en la siguiente;
  - lista vacía;
  - matriz de errores (`Unauthorized`, `Forbidden`, `RateLimited` por 403 y por 429, `NotFound`, `InvalidResponse` por 500 y por JSON inválido, `Network`, `Timeout`, `TokenUnavailable` sin solicitud enviada) con mensajes en español, y `OperationCanceledException`;
  - el manejador inyectado no se libera;
  - `AllowAutoRedirect = true` → `ArgumentException`.
- [x] 7.2 Implementar la clase `internal` compartida (obtención del token, solicitud, validación del manejador y mapa de errores de `design.md`) y `GetReleasesAsync`. Verificar `--filter "FullyQualifiedName~GitHubUpdateServiceReleasesTests"` y `GitHubUpdateServiceLegacyTests` en verde

## 8. Descarga de assets por la API (TDD)

- [x] 8.1 Escribir `GitHubAssetDownloaderTests.cs` y verificar el rojo:
  - la primera solicitud va a `asset.Url` con `Accept: application/octet-stream` y `Authorization`;
  - un 302 a otro host se sigue sin `Authorization`; `Location` relativa; 200 directo;
  - `http` en `Location` o 6 redirecciones → `InvalidResponse`;
  - `Url` nula, relativa o `http` → `ArgumentException` sin solicitudes; argumentos nulos o vacíos;
  - matriz de errores HTTP y `TokenUnavailable`;
  - corte a mitad → `Network` y archivo borrado;
  - cancelación → `Failed`, archivo borrado y `OperationCanceledException`;
  - destino sin permisos → excepción del sistema de archivos sin envolver;
  - secuencia de eventos;
  - 50 MB idénticos;
  - dos descargas en paralelo;
  - una sola consulta al proveedor por descarga.
- [x] 8.2 Agregar `GitHubAsset.Url` (`url`) con una prueba de deserialización de un JSON real de la API, y verificar que `WildcardAssetSelectorTests` siguen en verde
- [x] 8.3 Implementar `DownloadAssetAsync` (redirección manual, token solo en la primera solicitud, limpieza ante fallo, eventos) y el método `internal` de lectura de texto sin eventos (1 MB como máximo). Verificar `--filter "FullyQualifiedName~GitHubAssetDownloaderTests"` en verde

## 9. SHA256SUMS.txt (TDD)

- [x] 9.1 Escribir `Sha256SumsFileTests.cs` y verificar el rojo:
  - formatos `<hash>  nombre` y `<HASH> *nombre`, y nombres sin distinguir mayúsculas;
  - líneas vacías o basura;
  - repetido con hashes distintos → `false`; repetido con el mismo hash → `true`;
  - contenido vacío;
  - 10 000 líneas.
- [x] 9.2 Implementar `Helpers/Sha256SumsFile.cs` con XML doc y `<example>`, y verificar en verde

## 10. GitHubUpdateManager: búsqueda, comprobación y descarga orquestada (TDD)

- [x] 10.1 Escribir `GitHubUpdateManagerDiscoveryTests.cs` y verificar el rojo:
  - canal estable y canal de prelanzamientos (nunca `Draft`; de `rc.2` a la final);
  - filtro heredado por texto;
  - gana la mayor versión aunque sea más antigua; ya actualizado; lista vacía; 100 releases desordenadas;
  - tags inválidos con aviso en `Trace` (`[DoNotParallelize]`);
  - `AppVersion = "1.2.3.0"` → `InvalidConfiguration` sin solicitudes;
  - cancelación.
- [x] 10.2 Escribir `GitHubUpdateManagerTryCheckTests.cs` y verificar el rojo:
  - `UpdateAvailable` y `UpToDate`;
  - `Failed` distinto para 401, 403, 404, límite de tasa, tiempo de espera, cancelación y `TokenUnavailable`;
  - excepción inesperada → `Unknown`;
  - diez llamadas en paralelo.
- [x] 10.3 Escribir `GitHubUpdateManagerDownloadTests.cs` y verificar el rojo:
  - suma correcta; suma incorrecta (archivo borrado, `Failed`, `IntegrityFailure` con ambos hashes);
  - sin `SHA256SUMS.txt` o sin la línea del asset → error sin pedir el instalador;
  - `RequireChecksum = false` no pide sumas;
  - `AssetPattern = "*"` nunca elige `SHA256SUMS.txt`;
  - sin coincidencias → `InvalidConfiguration`.
- [x] 10.4 Escribir `GitHubUpdateManagerLegacyDownloadTests.cs` y verificar el rojo:
  - con token y `Url`, `DownloadUpdateAsync` descarga por la API sin reenviar `Authorization` tras el 302;
  - con 401 emite `Failed` y no lanza;
  - sin token usa `BrowserDownloadUrl` sin `Authorization`;
  - release sin assets → `InvalidOperationException`.
- [x] 10.5 Implementar el constructor con `GitHubUpdateOptions`, `IGitHubReleaseUpdater` (en el orden de `design.md`) y la ruta por API de `DownloadUpdateAsync` (D7), sin tocar `CheckForUpdatesAsync`. Verificar 10.1–10.4 en verde

## 11. Ausencia del token en las salidas y prueba de integración opcional

- [x] 11.1 Escribir `TokenLeakTests.cs` (`[DoNotParallelize]`) con el centinela `ghp_SENTINEL_0123456789` y `TraceCapture`. Ejecutar consultas y descargas con 401, 403, 404, límite de tasa, error de red, falla de integridad y falla del proveedor. Afirmar que el centinela y el texto cifrado no aparecen en la salida capturada, en `Exception.ToString()` ni en `UpdateCheckResult`. Verificar en verde
- [x] 11.2 Escribir `PrivateRepositoryIntegrationTests.cs`:
  - carga `.env` con `DotNetEnv` y lee `KUTILS_IT_GITHUB_TOKEN`, `KUTILS_IT_OWNER`, `KUTILS_IT_REPO` y `KUTILS_IT_ASSET_PATTERN`; si falta alguna, `Assert.Inconclusive`;
  - ejecuta `TryCheckForUpdatesAsync` y `DownloadReleaseAssetAsync` con `RequireChecksum = true` e `InMemoryTokenProvider`, en una carpeta temporal que borra al terminar.

  Verificar que sin las variables el resultado es `Inconclusive` y que `git status` no muestra `.env`
- [x] 11.3 Documentar las variables `KUTILS_IT_*` y el comando en `docs/development_guide.md`. El desarrollador ejecuta una vez la prueba contra el repositorio privado real y adjunta la evidencia al PR
  - Documentación en `docs/development_guide.md` §4 y §6. Prueba ejecutada por el desarrollador el 2026-12-03 (1 correcta, 0 omitidas); evidencia en `reports/2026-12-03-integracion-repositorio-privado.md`, que se adjunta al PR al crearlo.

## 12. Revisar y actualizar las pruebas unitarias existentes (OBLIGATORIO)

- [x] 12.1 Verificar que entre las pruebas existentes solo cambiaron `AppUpdateInfoTests`, `GitHubUpdateServiceTests` y `GitHubUpdateManagerIntegrationTests` (`git diff --stat Dev-NET10 -- KUtilitiesCore.GitHubUpdaterTests KUtilitiesCoreTests/Encryption`). `DefaultVersionParserTests`, `WildcardAssetSelectorTests`, `AesEncryptionServiceTests` y `HashServiceTests` deben quedar sin cambios y en verde
- [x] 12.2 Completar en `GitHubUpdateManagerIntegrationTests` la prueba vacía `CheckForUpdatesAsync_NewVersionAvailable_ReturnsRelease` usando `FakeHttpMessageHandler` y aserciones reales, y quitar de `MockAppUpdateInfo` los métodos que sobran (`GetToken`, `SetPlaintextToken`). Verificar en verde
- [x] 12.3 Contrastar las pruebas nuevas con los escenarios de `specs/` (concurrencia, colecciones vacías, grandes volúmenes, rutas de error), completar lo que falte y verificar en verde

## 13. Ejecutar las pruebas unitarias (OBLIGATORIO)

- [x] 13.1 Ejecutar las pruebas específicas: `dotnet test --project KUtilitiesCore.GitHubUpdaterTests` y `dotnet test --project KUtilitiesCoreTests`
- [x] 13.2 Ejecutar la suite completa: `dotnet build KUtilitiesCore.sln` (sin advertencias nuevas respecto de 0.2) y `dotnet test --solution KUtilitiesCore.sln`, sin regresiones. La falla 401 preexistente debe desaparecer y quedar como `Inconclusive`
- [x] 13.3 Crear el reporte `openspec/changes/github-updater-private-releases/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias.md` con:
  - comandos ejecutados, resultados y duración;
  - pruebas omitidas por `[OSCondition]` o `Inconclusive`;
  - cobertura parcial fuera de Windows;
  - tabla de trazabilidad escenario → prueba.
- [x] 13.4 Marcar el paso como completado solo cuando las pruebas pasen y el reporte exista

## 14. Actualizar la documentación técnica (OBLIGATORIO)

- [x] 14.1 Ejecutar el skill `update-docs`. Reescribir en `docs/KUtilitiesCore.GitHubUpdater.md`:
  - ejemplos con proveedor e `IGitHubReleaseUpdater`;
  - referencia del API;
  - diagrama de secuencia (proveedor, redirección, integridad);
  - reglas y «Qué NO hacer»;
  - guía de migración 2.x → 3.0;
  - sección «Seguridad del token»: límites de DPAPI, repo público más integridad como alternativa, y un ejemplo de proveedor respaldado por una API de tokens de corta duración.

  Actualizar también `KUtilitiesCore.GitHubUpdater/README.md`. Verificar que cada firma citada existe
- [x] 14.2 **Con aprobación del desarrollador** (archivo protegido): agregar en `docs/adr/ARCHITECTURE.md` el §4.5 «GitHubUpdater: repos privados y token». Contenido:
  - token por operación desde `IGitHubTokenProvider`, nunca persistido por la biblioteca;
  - token solo en la primera solicitud; redirección `https` con 5 saltos como máximo;
  - `GitHubUpdateException`/`Reason`;
  - integridad verificada antes de descargar el instalador;
  - `Draft` nunca se ofrece.

  Agregar también el ADR-004 «Token fuera de la configuración, SemVer propio y DPAPI por anotación». Verificar que el índice de ADR los lista
- [x] 14.3 Actualizar:
  - `AGENTS.md` §6: pruebas unitarias con manejador falso; integración opcional con `KUTILS_IT_*`.
  - `AGENTS.md` §8: quitar la mención a la falla 401 preexistente.
  - `docs/development_guide.md` §6 y §7: falla 401 resuelta; `v3.0.0.0`; Encryption y GitHubUpdater se publican juntos; camino manual mientras siga `Q-04`.
- [x] 14.4 Actualizar `docs/MEMORY.md` y `docs/PITFALLS.md`:
  - en `MEMORY.md`, las decisiones: token fuera de la configuración con `IGitHubTokenProvider`, `Draft` excluido, DPAPI por anotación y `v3.0.0.0`;
  - en `MEMORY.md`, la pregunta `Q-12` (fuente de publicación, **SUPUESTO** nuget.org);
  - en `PITFALLS.md`, la trampa «DPAPI no se compilaba por `#if WINDOWS`/`#if windows`»;
  - en `PITFALLS.md`, cerrar «`GitHubUpdateServiceTest` falla con 401».
- [x] 14.5 Agregar la entrada de cierre en `docs/WORKLOG.md` y actualizar `docs/PLAN.md`; en el plan, proponer como siguiente change la firma Ed25519 de `SHA256SUMS.txt`

## 15. Verificación de integración del paquete

- [x] 15.1 Empaquetar en una carpeta temporal con `dotnet pack` (`-c Release /p:Version=3.0.0.0 -o <temp>`) `KUtilitiesCore.Encryption` y `KUtilitiesCore.GitHubUpdater`. Verificar en el `.nuspec` de GitHubUpdater la dependencia `KUtilitiesCore.Encryption >= 3.0.0.0`, el `README.md` y la documentación XML. No publicar
- [x] 15.2 Ejecutar `openspec validate github-updater-private-releases --strict` y confirmar que la tabla de trazabilidad del reporte cubre todos los escenarios

## 16. CI en .NET 10 y plantilla de variables (petición posterior al apply, 2026-12-03)

- [x] 16.1 `dotnet.yml` y `NuGet.yml` instalan el SDK de `global.json` (.NET 10); `dotnet.yml` usa `--solution` y se dispara también en `Dev-NET10`. Verificar en local en `Release` y con el CI del PR en verde
- [x] 16.2 Versionar `KUtilitiesCore.GitHubUpdaterTests/.env.example` sin valores secretos y documentarlo en `docs/development_guide.md`
- [x] 16.3 Corregir `EncryptedFileTokenProvider`: `SetToken` fallaba con `UnauthorizedAccessException` ante lecturas continuas (hallado al probar en `Release`). Prueba que falla primero y bloqueo por archivo

## 17. Hallazgos de la revisión adversarial (petición posterior al apply, 2026-12-03)

- [x] 17.1 M1: con integridad, descargar a un temporal, verificar, mover al destino y solo entonces emitir `Downloaded`. Pruebas primero (secuencia de eventos, destino previo, temporales, destino durante la descarga)
- [x] 17.2 m1: rechazar la redirección automática dentro de una cadena de `DelegatingHandler`. Prueba primero
- [x] 17.3 m2: `UpdateChannel` en blanco no filtra. Prueba primero
- [x] 17.4 m7: `API_URL` `https` en las APIs nuevas y sin `Authorization` por `http` en la ruta heredada. Pruebas primero
- [x] 17.5 `GitHubIssueReporter`: la falla del proveedor es `TokenUnavailable`, como exige el spec (m5). Prueba primero
- [x] 17.6 Documentación (wiki, XML doc) y registro de los menores restantes en `docs/PLAN.md`
- [ ] 17.7 Compilación sin advertencias nuevas, suite en `Release`, CI del PR en verde y nueva revisión adversarial

## Orden de implementación

0 → 1 (Encryption, del que depende `CreateWithDpapi`) → 2 → 3 (proveedores) → 4 (el token sale de la configuración; la solución vuelve a compilar con proveedores) → 5 → 6 → 7 → 8 → 9 → 10 → 11 → 12 → 13 → 14 → 15. Los grupos 5, 6 y 9 no dependen entre sí, pero se ejecutan en serie para avanzar en pasos pequeños (`AGENTS.md` §2.4).

## Lista de comprobación de pruebas (casos límite)

- **Concurrencia:**
  - 10 `TryCheckForUpdatesAsync` en paralelo;
  - dos descargas simultáneas;
  - 100 lecturas de `EncryptedFileTokenProvider` durante un `SetToken`.
- **Colecciones vacías:** releases vacías; release sin assets; `SHA256SUMS.txt` vacío; solo tags inválidos; archivo de token inexistente.
- **Grandes volúmenes:** 100 releases; un asset de 50 MB; `SHA256SUMS.txt` de 10 000 líneas.
- **Rutas de error:**
  - la matriz completa de `Reason`, incluido `TokenUnavailable`;
  - redirección `http` o excesiva; corte a mitad de la descarga; cancelación;
  - destino sin permisos; token indescifrable;
  - `AppVersion` no SemVer;
  - JSON 2.x con `encryptedToken`.
- **Seguridad:**
  - el token va solo en la primera solicitud;
  - el proveedor se consulta una vez por operación y la biblioteca no guarda el token;
  - el centinela no aparece en ninguna salida;
  - el JSON de configuración y el archivo de token no contienen el token en claro.

## Modelo de excepciones y errores

Ver `design.md` → «Mapa de errores». En resumen:

- `GitHubUpdateException` con `Reason` para fallas de GitHub, de red, de integridad, de configuración y del proveedor (`TokenUnavailable`).
- `OperationCanceledException` sin envolver.
- `ArgumentNullException`/`ArgumentException` para argumentos.
- `PlatformNotSupportedException` para DPAPI fuera de Windows.
- `InvalidOperationException` cuando `EncryptedFileTokenProvider` no puede descifrar.
- `IOException`/`UnauthorizedAccessException` del destino, sin envolver.
- `TryCheckForUpdatesAsync` nunca lanza.

## Dependencias

- Sin paquetes NuGet nuevos: `System.Security.Cryptography.ProtectedData` 11.0.0 ya está en Encryption y `DotNetEnv` en `GitHubUpdaterTests`.
- Windows para las pruebas de DPAPI (la CI corre en `windows-latest`).
- Aprobación del desarrollador para la tarea 14.2 (archivo protegido).

## Pasos de verificación

1. `dotnet build KUtilitiesCore.sln`: cero advertencias en librerías; en pruebas, no más que la línea base.
2. `dotnet test --solution KUtilitiesCore.sln`: en verde, sin la falla 401 preexistente.
3. Reporte del paso 13 con la trazabilidad escenario → prueba.
4. `openspec validate github-updater-private-releases --strict`.

## Workflow follow-up

- Commit `feat(KUtilitiesCore.GitHubUpdater): token por proveedor, descarga de releases privados con integridad y semver`. El cuerpo declara **BREAKING CHANGE**, la corrección de DPAPI en Encryption, la migración de las dos pruebas existentes y `AGENTS.md`.
- PR con `gh` contra `Dev-NET10`, con el título `feat: GitHubUpdater para releases privados (github-updater-private-releases)` y la evidencia de la prueba de integración manual.
- Antes de archivar: revisión independiente con el skill `adversarial-review` en otra sesión.
- Archivar y sincronizar specs con el commit `docs(openspec): archivar cambio github-updater-private-releases y sincronizar specs`.
- Publicar `v3.0.0.0` (Encryption y GitHubUpdater juntos): lo hace el desarrollador, según `design.md` → Migration Plan.
