# Proposal: fix-updater-token-over-http

## Why

`KUtilitiesCore.GitHubUpdater` `3.0.0` se publicó el 2026-12-08 con un hueco de seguridad anotado en `P-13` (`docs/PLAN.md`): dos rutas heredadas de descarga envían el token de GitHub en `Authorization` a una URL `http`, es decir, en claro por la red. Cualquiera que observe el tráfico (proxy, red Wi-Fi compartida, servidor intermedio) obtiene un token con acceso de lectura al repositorio privado. La corrección sale como **`3.0.1` (PARCHE)**, sin cambios de API pública.

## Verificación del backlog en el código

Cada afirmación de `P-13` sobre el token se comprobó en el código de `Dev-NET10` (`4ca44a0`) y en la documentación oficial de .NET:

| Ruta | Archivo | ¿Envía el token por `http`? | Evidencia |
| :--- | :--- | :--- | :--- |
| `GitHubAssetDownloader.DownloadAsync(string url, ...)` | `AssetDownloader/GitHubAssetDownloader.cs` | **Sí (confirmado).** Pide el token y lo pasa a `DownloadCoreAsync` con la URL recibida, sin mirar su esquema ni su host. | La primera solicitud lleva `Authorization: token <token>` a cualquier `http://...`. |
| `GitHubUpdateManager.DownloadUpdateAsync` → `DownloadForLegacyAsync` | `GitHubUpdateManager.cs`, `GitHubAssetDownloader.cs` | **Sí (confirmado), por un camino concreto.** Con token y `asset.Url` `https` descarga por la API (correcto). Con token y `asset.Url` nula, vacía o `http`, cae a `BrowserDownloadUrl` **y conserva el token**, sea cual sea su esquema. | El backlog dice «URLs de asset `http`»: la fuga real es por el respaldo a `BrowserDownloadUrl`. `asset.Url` `http` nunca se usa con token. |
| Redirecciones de la descarga | `SendFollowingRedirectsAsync` | No. `Authorization` solo en la primera solicitud; el destino de cada salto debe ser `https`; máximo 5 saltos. | Cubierto por la spec `github-asset-download`. |
| `GitHubUpdateService.GetReleasesAsync` | `GitHubUpdateService.cs` | No. `API_URL` que no sea `https` → `InvalidConfiguration`, sin consultar al proveedor ni enviar nada. | Corregido en `github-updater-private-releases` (m7). |
| `GitHubUpdateService.GetLatestReleaseAsync` (heredada) | `GitHubUpdateService.cs` | No. Con `API_URL` que no sea `https` la consulta es anónima. Con el manejador propio la redirección es automática, pero .NET borra `Authorization` en cada redirección y nunca sigue `https` → `http` (documentación de `SocketsHttpHandler.AllowAutoRedirect`). Un manejador inyectado no puede tener redirección automática (`HttpHandlerGuard`). | Corregido en m7. |
| `GitHubIssueReporter.CreateIssueAsync` | `GitHubIssueReporter.cs` | No. URL fija `https://api.github.com`; mismas garantías de .NET en la redirección. | Sin hueco de seguridad (ver Fuera de alcance: ignora `API_URL`). |
| `DownloadAssetAsync`, `DownloadReleaseAssetAsync`, `SHA256SUMS.txt` | `RequireApiUrl` | No por `http` (exigen `asset.Url` absoluta `https`). Sí a **cualquier host** `https` que traiga `asset.Url`. | Ver «Host ajeno a GitHub». |

**Host ajeno a GitHub.** Ninguna ruta compara el host de destino con el de `API_URL`: el token viaja (por `https`) a cualquier host que figure en `asset.Url`, en la URL de `DownloadAsync` o en `API_URL`. `API_URL` la fija el consumidor a propósito (GitHub Enterprise Server), y `GitHubAssetDownloader` no conoce `API_URL` (solo recibe el proveedor de token), así que restringir el host exige API nueva. Se plantea como decisión D2.

## What Changes

- Regla única de transporte: la biblioteca **solo** añade `Authorization` a una solicitud cuyo URI sea absoluto y `https`. Con cualquier otro esquema la solicitud sale sin `Authorization` (anónima). Se aplica en el punto común que construye las solicitudes (`GitHubHttp.CreateRequest`), de modo que cubre `DownloadAsync(url)`, `DownloadUpdateAsync` y cualquier ruta futura que lo use.
- `DownloadAsync(url)` con URL `http` y token: descarga anónima (no lanza, conserva su contrato heredado). Un repositorio público sigue funcionando; uno privado termina en `Failed` con la `GitHubUpdateException` del 401/404, como cualquier otra falla de esa ruta. (**SUPUESTO** pendiente de D1.)
- `DownloadUpdateAsync` con token y respaldo a `BrowserDownloadUrl` `http`: descarga anónima. (**SUPUESTO** pendiente de D1 y D3.)
- Sin cambios en las rutas que ya cumplen (API nueva, `GetReleasesAsync`, `GetLatestReleaseAsync`, `CreateIssueAsync`); se añaden pruebas de regresión del contrato general donde falten.
- Comportamiento observable que cambia: una descarga heredada por `http` con token que antes funcionaba contra un servidor que exigía el token por `http` ahora llega anónima. Es la corrección del hueco; no hay consumidor legítimo de ese caso. Ninguna firma pública cambia.

## Decisiones del desarrollador

Las specs delta y las tareas asumen la opción recomendada de cada una; si se elige otra, se actualizan antes de implementar.

- **D1. `http` con token: ¿anónima o fallo?** (a) Enviar sin `Authorization` (recomendada: mismo criterio que `GetLatestReleaseAsync` desde m7, conserva el contrato de no lanzar y es compatible con PARCHE). (b) No enviar la solicitud y emitir `Failed` con `GitHubUpdateException` (`InvalidConfiguration`): más explícito, pero rompe descargas públicas por `http` que hoy funcionan. (c) Solo documentar: deja el hueco abierto.
- **D2. ¿Restringir también el host?** (a) Solo esquema en `3.0.1`; la restricción de host va al backlog como change MENOR con una lista de hosts configurable (recomendada: el descargador no conoce `API_URL`, y una lista fija rompería GitHub Enterprise). (b) Lista fija `github.com` / `api.github.com` en `DownloadAsync(url)`: rompe GitHub Enterprise con token. (c) API nueva ahora (parámetro u opción con los hosts permitidos): es funcionalidad nueva, no PARCHE.
- **D3. `BrowserDownloadUrl` `https` con token en `DownloadUpdateAsync`.** (a) Conservar el token como hoy (recomendada: el cambio mínimo; el host es el de GitHub y viaja cifrado). (b) Enviarla siempre anónima: el token nunca sirve en esa URL (**SUPUESTO** no verificado contra GitHub Enterprise), pero cambia más de lo necesario en un PARCHE.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `github-updater-credentials`: el requisito «El token nunca viaja sin cifrar hacia la API» pasa a cubrir toda solicitud de la biblioteca (no solo `API_URL`), con escenarios para `DownloadAsync(url)` y `DownloadUpdateAsync`.
- `github-asset-download`: el requisito «Descarga heredada desde el manager» precisa que el respaldo a `BrowserDownloadUrl` y `DownloadAsync` solo envían `Authorization` por `https`.

Parte de: change archivado `github-updater-private-releases` (revisión adversarial, `P-13`) y `docs/adr/ARCHITECTURE.md` §4.5.

## Impact

- **Proyectos afectados:** `KUtilitiesCore.GitHubUpdater` (`Helpers/GitHubHttp.cs`; documentación XML de `GitHubAssetDownloader.DownloadAsync` y `GitHubUpdateManager.DownloadUpdateAsync`) y `KUtilitiesCore.GitHubUpdaterTests`.
- **Capas no tocadas:** `KUtiitiesCore.Encryption` (el token se obtiene igual); `KUtilitiesCore` y el resto de la suite (no dependen del actualizador); no hay UI ni base de datos.
- **API pública:** sin cambios de firma. Cambio de comportamiento compatible (PARCHE): una solicitud heredada a una URL que no es `https` deja de llevar el token. Sin dependencias nuevas.
- **Contratos:** `docs/adr/ARCHITECTURE.md` §4.5 («no envía el token a una `API_URL` que no sea `https`») se generaliza a toda URL; requiere la aprobación del desarrollador (archivo protegido).
- **Versión:** `3.0.1`, con una línea en las notas de la versión.

## Fuera de alcance

- El resto de menores de `P-13`: token con salto de línea que da `Unknown` (m4); `Failed` no emitido si fallan las sumas antes de descargar (m6); `301` de un repositorio renombrado que da `InvalidResponse` (m8); `SHA256SUMS.txt` con rutas (m9); huecos de prueba (m10); suscriptor que lanza en `Downloaded` y produce `Downloaded` y luego `Failed`; tiempo de inactividad en la lectura del cuerpo.
- Restringir el host al que viaja el token (D2, opción a): backlog.
- `GitHubIssueReporter` ignora `API_URL` (usa siempre `https://api.github.com`) y envía `User-Agent: Siomax`: funcional, no de seguridad.
- Un `HttpMessageHandler` propio del consumidor que siga redirecciones por su cuenta (no es `HttpClientHandler` ni `SocketsHttpHandler`): fuera del control de la biblioteca.
