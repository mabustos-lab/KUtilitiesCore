# Brief de change: `github-updater-private-releases` — `KUtilitiesCore.GitHubUpdater` para releases privados

> **Uso:** entrada para `openspec-propose` en este repositorio. Pide **un solo change**, con TDD, que pueda archivarse de forma independiente.
> Origen: la épica `release-delivery` de Siomax (`SefoilProject/docs/briefs/release-delivery-epic.md`, 2026-11-30). Siomax es **consumidor**: usará el paquete NuGet resultante en su cliente WPF (`net10.0-windows`).
> Lo marcado **SUPUESTO** no está verificado: confírmalo o pregúntalo antes de diseñar.

## 1. Contexto y problema

Siomax publica sus Releases en un **repositorio privado de GitHub solo con binarios** y los clientes (PC caseras) los descargan con un token *fine-grained* de solo lectura. El actualizador actual fue escrito para un caso más simple (repos accesibles con `browser_download_url`) y presenta estos huecos, **verificados leyendo el código**:

| # | Hallazgo | Archivo |
| :-- | :-- | :-- |
| H1 | Descarga con `asset.BrowserDownloadUrl` más la cabecera `Authorization: token …`. Para repos privados, GitHub documenta el endpoint de la API del asset: `GET /repos/{owner}/{repo}/releases/assets/{id}` con `Accept: application/octet-stream`, que responde con una redirección a una URL prefirmada. `GitHubAsset.Id` ya se deserializa pero no se usa. | `GitHubUpdateManager.cs`, `GitHubAssetDownloader.cs` |
| H2 | `DownloadAsync` **no lanza excepciones**: las captura y emite `DownloadStatus.Failed` por evento. Quien no escuche el evento cree que la descarga salió bien. | `GitHubAssetDownloader.cs` |
| H3 | Sin verificación de integridad de lo descargado. | — |
| H4 | `DefaultVersionParser` descarta el sufijo: `v1.2.3-rc.1` y `v1.2.3` valen `1.2.3`, así que de `rc` a final **no se detecta la actualización**. `System.Version` no representa prelanzamientos. | `DefaultVersionParser.cs` |
| H5 | El canal es `TagName.IndexOf(UpdateChannel)`; no existe "solo estables": con canal vacío se ofrecen también los prelanzamientos (`Prerelease`) y borradores (`Draft`). | `GitHubUpdateService.cs` |
| H6 | `GetLatestReleaseAsync` ordena por fecha de publicación, no por versión: un parche de una línea anterior publicado después puede ganar. | `GitHubUpdateService.cs` |
| H7 | `GetLatestReleaseAsync` devuelve `null` ante **cualquier** error (red, 401, 403, límite de tasa): "no hay actualización" y "falló la consulta" son indistinguibles. No acepta `CancellationToken`. | `GitHubUpdateService.cs` |
| H8 | `AppUpdateInfo` cifra el token con AES y una **clave literal embebida** en el código fuente cuando no se inyecta un `IEncryptionService`: quien tenga la DLL puede descifrarlo. | `AppUpdateInfo.cs`, `docs/KUtilitiesCore.GitHubUpdater.md` §4 |
| H9 | Las clases crean su propio `HttpClient`: no hay forma de probar sin red. Las pruebas actuales dependen de un token real (`GitHubUpdateManagerIntegrationTests`). | `GitHubUpdateService.cs`, `GitHubAssetDownloader.cs` |

## 2. Objetivo

Que `KUtilitiesCore.GitHubUpdater` funcione de forma segura y comprobable contra un **repo privado**: descarga por la API, integridad verificada, versiones SemVer con prelanzamientos, canales explícitos, errores distinguibles y token protegido con DPAPI. **Sin romper a quienes ya lo usan** (cambios aditivos; si alguno es incompatible, regístralo y justifica el cambio de versión mayor).

## 3. Requisitos

### RF-1 — Descarga de assets de repos privados (H1)
- Nuevo método (por ejemplo `DownloadAssetAsync(GitHubAsset asset, string destinationPath, CancellationToken)`) que usa el endpoint de la API con `Accept: application/octet-stream` y el token.
- **El token no se reenvía al host de la redirección** (URL prefirmada de otro dominio): sigue la redirección manualmente (`AllowAutoRedirect = false`) o con una estrategia equivalente. Verifícalo con una prueba.
- `GitHubUpdateManager.DownloadUpdateAsync` usa este camino cuando hay token. Sin token (repo público) conserva el comportamiento actual con `BrowserDownloadUrl`.
- El método existente `DownloadAsync(string url, …)` conserva su firma y su comportamiento.

### RF-2 — Verificación de integridad (H3)
- Opción para exigir verificación SHA-256: busca en la **misma release** el asset `SHA256SUMS.txt` (formato `<64 hex>  <nombre>`, una línea por archivo, como `sha256sum`), lo descarga, calcula el hash del archivo descargado y compara (sin distinguir mayúsculas).
- Si no coincide, **borra el archivo descargado** y falla con un error tipado. Si se exige verificación y no hay `SHA256SUMS.txt` o no lista el archivo, también falla.
- Valor por defecto: sin exigir (compatibilidad). Siomax la activará.

### RF-3 — Errores explícitos (H2, H7)
- Las APIs **nuevas** lanzan una excepción tipada (por ejemplo `GitHubUpdateException` con una causa: `Unauthorized`, `Forbidden`, `NotFound`, `RateLimited`, `Network`, `IntegrityFailure`) y respetan `CancellationToken`. Decide en `design.md` si derivan de una base común.
- El evento `DownloadProgress` sigue emitiéndose, incluido `Failed`.
- Nuevo `TryCheckForUpdatesAsync(CancellationToken)` (nombre a definir) que devuelve un resultado con estado `UpToDate`, `UpdateAvailable` o `Failed` (con el motivo), para que una interfaz de usuario muestre algo útil sin lanzar. Los métodos actuales no cambian de comportamiento.

### RF-4 — Versiones SemVer con prelanzamiento (H4)
- Un tipo de versión comparable que entienda `vMAJOR.MINOR.PATCH[-prerelease]` con la regla de SemVer 2: `1.2.3-rc.1 < 1.2.3`, y `rc.2 > rc.1`. Evalúa si basta un tipo propio pequeño (KISS) o conviene una dependencia; justifica la decisión (**reutiliza antes de construir**, pero cada dependencia nueva pesa en el paquete).
- `IVersionParser` y `Version` **se mantienen** para compatibilidad; la comparación nueva es aditiva (nueva interfaz o sobrecarga).
- Los tags de Siomax son `vX.Y.Z` y `vX.Y.Z-rc.N`. Un tag que no cumpla se trata como inválido y se ignora (con un registro), no como `0.0.0`.

### RF-5 — Canales explícitos y orden por versión (H5, H6)
- Un canal **estable** que excluye `Prerelease` y `Draft`, y un canal de **prelanzamientos** que los incluye. Cómo se expresa (propiedad nueva en `IAppUpdateInfo`, enum, valores reservados de `UpdateChannel`) se decide en `design.md`; la forma actual por texto debe seguir funcionando.
- La release candidata se elige por **mayor versión** entre las elegibles, no por fecha de publicación.

### RF-6 — Token protegido con DPAPI (H8)
- Una forma documentada y probada de crear `AppUpdateInfo` con DPAPI (`KUtilitiesCore.Encryption`, `DPAPIEncryptServise`; alcance de usuario o de equipo, configurable), sin depender de la clave literal.
- El constructor que usa la clave literal se marca `[Obsolete]` con el motivo (no se elimina en este change).
- El token **nunca** se escribe en logs, mensajes de excepción ni en `Debug.WriteLine`. Prueba que lo verifique.
- Documenta la limitación: `SecureString`→texto plano ocurre al armar la cabecera HTTP; DPAPI de equipo no aísla entre usuarios locales.

### RF-7 — Testabilidad sin red (H9)
- Permite inyectar un `HttpClient` o `HttpMessageHandler` en el servicio y el descargador (parámetro opcional; el comportamiento por defecto no cambia).
- Las pruebas nuevas usan un manejador falso. Las pruebas de integración contra un repo privado real quedan **opcionales** (se omiten si faltan las variables de entorno) y nunca versionan un token (`.env` ya está en `.gitignore`).

## 4. Criterios de aceptación

1. Con un manejador falso: la descarga por la API envía `Accept: application/octet-stream` y el token **solo** al host de la API; la redirección se sigue sin `Authorization`.
2. Suma correcta → el archivo queda en destino; suma incorrecta → el archivo se borra y se lanza el error `IntegrityFailure`; falta de `SHA256SUMS.txt` con verificación exigida → error claro.
3. Matriz de versiones: `1.2.3-rc.1 < 1.2.3`, `1.2.3-rc.2 > 1.2.3-rc.1`, `1.2.4 > 1.2.3`, `v1.2.3` = `1.2.3`; tags inválidos ignorados.
4. Canal estable no devuelve `Prerelease` ni `Draft`; el de prelanzamientos sí. Con dos releases estables, gana la de **mayor versión** aunque la otra sea más reciente.
5. `TryCheckForUpdatesAsync`: 401, 403, 404, límite de tasa, timeout y cancelación producen estados `Failed` distintos y distinguibles; nunca se confunden con `UpToDate`.
6. El token no aparece en ninguna salida de log ni mensaje de excepción en las pruebas.
7. Todas las pruebas existentes pasan sin modificarse (compatibilidad); `dotnet build KUtilitiesCore.sln` sin advertencias nuevas y `dotnet test --solution KUtilitiesCore.sln` en verde.
8. Prueba de integración **opcional** documentada, ejecutada una vez a mano contra un repo privado real (evidencia en el PR).

## 5. Restricciones del repo (AGENTS.md)

- Código en **inglés**; comentarios XML y documentación en **español**, con `<example>` en las APIs públicas no obvias. `Nullable enable` en este proyecto.
- **TDD:** la prueba que falla antes de cada implementación. MSTest con el ejecutor MTP (`dotnet test --solution KUtilitiesCore.sln`).
- No se usa `InternalsVisibleTo`: lo que se pruebe debe ser público o alcanzable por un punto público.
- Cambios graduales y acotados; **sin refactor de oportunidad**. En particular, las ramas `#if NET48` / `#if NET8_0_OR_GREATER` del código son restos de multi-target (el proyecto es solo `net10.0`): **no las limpies en este change**; si lo ves necesario, regístralo como propuesta aparte.
- Actualiza `docs/KUtilitiesCore.GitHubUpdater.md`, `KUtilitiesCore.GitHubUpdater/README.md` y el `AGENTS.md` del repo si cambia algo de su mapa o sus reglas.
- Commits en español sin acentos en el asunto. Dos commits: `feat(KUtilitiesCore.GitHubUpdater): …` (implementación, pruebas y `AGENTS.md`) y `docs(openspec): archivar cambio github-updater-private-releases y sincronizar specs`. PR con `gh`, base `Dev-NET10`, título `feat: … (github-updater-private-releases)`.

## 6. Fuera de alcance

- Verificar firmas Authenticode o la identidad del publicador (no hay certificado todavía).
- Actualizaciones delta, instalación del paquete descargado, reinicio de la aplicación (lo resuelve el cliente de Siomax con `msiexec`).
- `GitHubIssueReporter` (no cambia).
- Eliminar el soporte de `net48`/`net8.0` residual del código.
- GitHub Enterprise: `API_URL` ya es configurable; no se prueba aquí.

## 7. Entrega y versión

- Publicar una versión nueva del paquete NuGet `KUtilitiesCore.GitHubUpdater`. Hoy el repo etiqueta versiones de cuatro partes (`v2.0.1.1`); define en `design.md` el número (cambios aditivos → incremento menor) y el procedimiento de publicación (`GeneratePackageOnBuild=False`: el empaquetado es manual).
- **Pregunta abierta:** ¿en qué fuente se publica el paquete (nuget.org, GitHub Packages privado, carpeta local)? Siomax debe poder restaurarlo en su CI (`ubuntu-latest` y `windows-latest`).

## 8. Cómo ejecutarlo

```text
Lee docs/briefs/github-updater-private-releases.md y planea el change
github-updater-private-releases con /openspec-propose. Registra en proposal.md
qué queda fuera del alcance y las preguntas abiertas de la sección 7.
```
