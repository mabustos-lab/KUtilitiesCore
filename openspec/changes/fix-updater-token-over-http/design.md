# Design: fix-updater-token-over-http

## Context

Motivación y verificación ruta por ruta: `proposal.md` («Why» y «Verificación del backlog en el código»). Requisitos: specs delta de `github-updater-credentials` y `github-asset-download`.

Estado actual relevante (`Dev-NET10`, `4ca44a0`):

- Toda solicitud de `GitHubAssetDownloader` y de `GitHubUpdateService.GetReleasesAsync` se construye en `GitHubHttp.CreateRequest(method, uri, token, accept)`, que añade `Authorization` si el token no está en blanco, **sin mirar el URI**.
- Las descargas siguen las redirecciones en `SendFollowingRedirectsAsync`: el token solo va en la primera solicitud (`currentToken = null` tras el primer salto) y cada salto debe ser `https`. La fuga está en esa **primera** solicitud cuando su URI es `http`:
  - `DownloadAsync(string url, ...)`: URI = la URL recibida.
  - `DownloadForLegacyAsync` (detrás de `DownloadUpdateAsync`): URI = `BrowserDownloadUrl` cuando `asset.Url` no es `https`, con el token conservado.
- `GetLatestReleaseAsync` y `GitHubIssueReporter.CreateIssueAsync` no usan `CreateRequest`: ponen el token en `DefaultRequestHeaders` y ya cumplen (`API_URL` comprobada en la primera; URL fija `https` en la segunda). Con el manejador propio la redirección es automática, pero .NET borra `Authorization` en cada redirección y no sigue `https` → `http` (documentación de `SocketsHttpHandler.AllowAutoRedirect` y `HttpClientHandler.AllowAutoRedirect`, .NET 10).
- `Uri.Scheme` siempre está en minúsculas, así que `HTTPS://...` se compara bien con `Uri.UriSchemeHttps`.

## Goals / Non-Goals

**Goals:**

- Una sola regla, en un solo punto: `Authorization` solo en solicitudes a un URI absoluto `https`.
- Sin cambios de firma pública ni de contratos de excepciones o eventos de las rutas heredadas (siguen sin lanzar e informan con `Failed`).
- Pruebas de regresión que fijen la regla en todas las rutas que envían el token, incluidas las que hoy ya cumplen.

**Non-Goals:**

- Restringir el host al que viaja el token (decisión D2 del proposal; backlog).
- Reordenar o unificar las demás comprobaciones de `https` repartidas por el proyecto (ver «Reutilización»).
- Cambiar `GetLatestReleaseAsync` o `GitHubIssueReporter`: ya cumplen; solo se añaden pruebas donde falten.

## Decisions

### 1. La regla vive en `GitHubHttp.CreateRequest`

`CreateRequest` añade `Authorization` solo si el token no está en blanco **y** `uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps`. Su XML doc (español) explica el porqué: es la última barrera antes de la red para toda ruta que construye solicitudes con este método, de modo que una ruta nueva no puede reabrir el hueco por olvido.

- **Alternativa rechazada:** poner a `null` el token en `DownloadAsync` y en `DownloadForLegacyAsync` según el esquema. Duplica la regla en dos sitios y deja desprotegida cualquier ruta futura.
- **Alternativa rechazada:** validar en `SendFollowingRedirectsAsync`. Cubre las descargas, pero no `GetReleasesAsync` (que hoy está protegida por otra validación, no por la regla).

### 2. Solicitud anónima, no fallo (D1, opción a — SUPUESTO hasta que el desarrollador decida)

Con token y URI que no es `https`, la solicitud sale sin `Authorization`. Es el mismo criterio que `GetLatestReleaseAsync` adoptó en m7 y conserva el contrato heredado: un repositorio público por `http` sigue descargando; uno privado termina en `Failed` con el 401/404 traducido por `GitHubHttp.CreateFailure`.

- **Alternativa (D1-b):** no enviar la solicitud y emitir `Failed` con `GitHubUpdateException` (`InvalidConfiguration`). Más explícito para quien configuró mal la URL, pero rompe descargas públicas por `http` que hoy funcionan: no encaja en un PARCHE.
- Sin mensaje a `Debug` ni a `Trace` al omitir el token: `GetLatestReleaseAsync` tampoco lo escribe, y la URL no se puede registrar (puede llevar parámetros firmados). Se documenta en el XML doc de `DownloadAsync` y `DownloadUpdateAsync`.

### 3. El proveedor se sigue consultando con URL `http`

`DownloadAsync` y `DownloadForLegacyAsync` piden el token antes de saber si se usará. Se conserva: el requisito «Token obtenido del proveedor en cada operación» y el comportamiento ante un proveedor que falla (`Failed` con `TokenUnavailable`) no cambian. Pedir el token y no usarlo no lo expone.

- **Alternativa rechazada:** no consultar al proveedor si la URL no es `https`. Cambia otro comportamiento observable (un proveedor que falla dejaría de dar `Failed`) sin ganancia de seguridad.

### 4. `DownloadForLegacyAsync` no cambia su elección de URL

Sigue eligiendo la API con token y `asset.Url` `https`, y `BrowserDownloadUrl` en otro caso. La regla de `CreateRequest` basta para que el respaldo `http` vaya anónimo. Con `BrowserDownloadUrl` `https` el token se sigue enviando (D3, opción a — SUPUESTO): cambio mínimo para un PARCHE.

### Contratos

- Firmas públicas: sin cambios.
- XML doc a actualizar (español): `GitHubAssetDownloader.DownloadAsync` (`<remarks>`: «el token solo viaja si la URL es `https`; con otro esquema la descarga es anónima»), `GitHubUpdateManager.DownloadUpdateAsync` (misma frase para el respaldo a `BrowserDownloadUrl`) e `GitHubHttp.CreateRequest` (interno).
- Hilos, propiedad de recursos y orden de llamadas: sin cambios.
- Compatibilidad: `net10.0`, `Nullable enable` del proyecto; sin dependencias nuevas; sin `InternalsVisibleTo` (las pruebas usan las APIs públicas y el `FakeHttpMessageHandler` existente).

## Reutilización

| Componente | Opción | Motivo |
| :--- | :--- | :--- |
| Construcción de solicitudes | Reutilizar `GitHubHttp.CreateRequest` y añadirle la regla | Es el punto común de las rutas afectadas. |
| Dobles de prueba | Reutilizar `FakeHttpMessageHandler`, `CountingTokenProvider`, `ManagerFactory`, `TempDirectory`, `GitHubJson` | Ya registran `Authorization` y URI de cada solicitud. |
| Comprobación «URI absoluto `https`» | **No extraer en este change** | Ya aparece en `RequireApiUrl`, `BuildReleasesUrl`, `GetLatestReleaseAsync`, `DownloadForLegacyAsync` y `SendFollowingRedirectsAsync`; con `CreateRequest` es la sexta. Supera la regla de la tercera repetición (`AGENTS.md` §2.3): se propone como tarea aparte en el backlog (`IsHttpsAbsolute(Uri)` en `GitHubHttp`), no como refactorización oportunista dentro de un PARCHE. |

## Risks / Trade-offs

- [Un consumidor con GitHub Enterprise interno por `http` y repositorio privado deja de descargar por la ruta heredada] → Es la corrección: antes el token viajaba en claro. Se anota en las notas de `3.0.1` con la salida: configurar `https`.
- [El token sigue viajando por `https` a cualquier host de `asset.Url`, de la URL de `DownloadAsync` o de `API_URL`] → Fuera de alcance por D2; se registra en el backlog.
- [Un `HttpMessageHandler` propio que no sea `HttpClientHandler` ni `SocketsHttpHandler` puede seguir redirecciones por su cuenta y reenviar el token] → Fuera del control de la biblioteca; `HttpHandlerGuard` ya documenta la exigencia de `AllowAutoRedirect = false`.
- [La regla en `CreateRequest` podría ocultar un error de configuración de una ruta nueva] → Las APIs nuevas validan antes (`InvalidConfiguration` o `ArgumentException`); la regla es defensa en profundidad, no sustituye esa validación.

## Migration Plan

- Publicación: `3.0.1` de la suite con el tag `v3.0.1` desde `master` (`docs/development_guide.md` §7), con una línea en las notas: «las descargas heredadas a una URL `http` ya no envían el token».
- Reversión: revertir el commit `fix(GitHubUpdater)`; no hay datos ni configuración que migrar.
