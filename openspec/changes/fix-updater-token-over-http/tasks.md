# Tasks: `fix-updater-token-over-http`

## Encabezado

- **Change:** `fix-updater-token-over-http`. Parte de seguridad de `P-13`: las descargas heredadas no envían el token a una URL que no sea `https`.
- **Rama:** `fix/fix-updater-token-over-http`, desde `Dev-NET10`.
- **Versión:** `3.0.1` (PARCHE). Sin cambios de firma pública ni paquetes nuevos.
- **Antes de empezar:** las decisiones D1, D2 y D3 de la proposal deben estar resueltas. Estas tareas asumen la opción recomendada de cada una (D1-a, D2-a, D3-a); si el desarrollador elige otra, actualizar specs, design y estas tareas antes del grupo 1.

## Visión general (SOLID)

- **Responsabilidad única:** `GitHubHttp.CreateRequest` es el único punto que decide si una solicitud lleva `Authorization` (design, decisión 1); las rutas de descarga no repiten la regla.
- **Abierto/cerrado:** una ruta nueva que construya sus solicitudes con `CreateRequest` hereda la regla sin cambios.
- **DRY:** la comprobación «URI absoluto `https`» ya está repetida en el proyecto; su extracción va al backlog (design, «Reutilización»), no a este PARCHE.

## Contexto de arquitectura

| Capa | Proyecto | Qué cambia |
| :-- | :-- | :-- |
| Contrato público | `GitHubUpdater` | Nada en firmas; XML doc de `GitHubAssetDownloader.DownloadAsync` y `GitHubUpdateManager.DownloadUpdateAsync` |
| Implementación | `GitHubUpdater` (`Helpers/GitHubHttp.cs`) | `CreateRequest` añade `Authorization` solo con URI absoluto `https` |
| Pruebas | `GitHubUpdaterTests` | Clase nueva `TokenTransportTests` (o pruebas en `GitHubAssetDownloaderTests`, `GitHubUpdateManagerLegacyDownloadTests` y `ReviewFindingsTests`) |
| Otros proyectos | — | No se tocan (`Encryption` solo aporta el proveedor DPAPI; sin UI ni base de datos, sin checklist manual de UI) |

## Modelo de errores

- `DownloadAsync(url)` y `DownloadUpdateAsync`: sin cambios en su contrato. No lanzan por fallos de descarga; informan con `Failed` y la `GitHubUpdateException` (`Unauthorized`, `NotFound`, `Network`, etc.) o la excepción original. Una URL `http` con token ya no es un error ni lo produce: la solicitud va anónima y el servidor decide.
- Proveedor que falla con URL `http`: sigue dando `Failed` con `Reason = TokenUnavailable` (design, decisión 3).
- APIs nuevas: sin cambios (`ArgumentException` con asset sin `Url` `https`; `InvalidConfiguration` con `API_URL` que no es `https`).
- Ningún mensaje nuevo; ni el token ni la URL aparecen en mensajes, eventos ni `Trace`.

## Dependencias

- Ninguna nueva. Dobles existentes: `FakeHttpMessageHandler`, `CountingTokenProvider`, `InMemoryTokenProvider`, `ManagerFactory`, `TempDirectory`, `GitHubJson`.
- Sin red ni GitHub real: todas las pruebas usan el manejador falso.

## 0. Configuración: crear la rama (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Crear `fix/fix-updater-token-over-http` desde `Dev-NET10` actualizado y verificar con `git status` que es la rama activa y está limpia

## 1. Pruebas que fallan primero: rutas que hoy filtran el token (specs `github-updater-credentials` «El token nunca viaja sin cifrar» y `github-asset-download` «Descarga heredada desde el manager»)

- [x] 1.1 `DownloadAsync` con token y URL `http` que responde 200: la solicitud no lleva `Authorization`, el archivo se guarda y el último evento es `Downloaded`. Verificar el **rojo** (hoy llega `token tok`)
- [x] 1.2 `DownloadAsync` con token y URL `http` que responde 404: sin `Authorization`, `Failed` con `GitHubUpdateException` y `Reason = NotFound`, sin lanzar. Verificar el **rojo** en la aserción de `Authorization`
- [x] 1.3 `DownloadAsync` con token y URL `http` que responde 302 a `https`: ninguna de las dos solicitudes lleva `Authorization`. Verificar el **rojo** en la primera
- [x] 1.4 `DownloadUpdateAsync` con token, asset con `Url = null` y `BrowserDownloadUrl` `http`: una sola solicitud, a `BrowserDownloadUrl`, sin `Authorization`; último evento `Downloaded`. Repetir con `Url` `http` (ninguna solicitud a `Url`). Verificar el **rojo**
- [x] 1.5 Cadena heredada: `API_URL` `http`, proveedor con token y respuesta de releases con `url` y `browser_download_url` `http` (`GitHubJson`); `CheckForUpdatesAsync()` y después `DownloadUpdateAsync` con la release obtenida: ninguna solicitud lleva `Authorization`. Verificar el **rojo** en la descarga

## 2. Corrección (design, decisiones 1 a 4)

- [x] 2.1 `GitHubHttp.CreateRequest`: añadir `Authorization` solo si el token no está en blanco y `uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps`; XML doc en español con el motivo (última barrera antes de la red). Verificar que pasan 1.1 a 1.5
- [x] 2.2 Sin otros cambios de lógica: `DownloadAsync`, `DownloadForLegacyAsync` y `SendFollowingRedirectsAsync` quedan igual. Verificar con `git diff --stat` que solo cambian `GitHubHttp.cs` y los XML doc del grupo 3

## 3. Contrato documentado

- [x] 3.1 XML doc en español de `GitHubAssetDownloader.DownloadAsync` (`<remarks>`): el token solo viaja si la URL es `https`; con otro esquema la descarga es anónima; el proveedor se consulta igual
- [x] 3.2 XML doc en español de `GitHubUpdateManager.DownloadUpdateAsync` y del `<summary>` de `DownloadForLegacyAsync`: el respaldo a `BrowserDownloadUrl` solo lleva el token si es `https`
- [x] 3.3 Verificar con `dotnet build KUtilitiesCore.GitHubUpdater` sin warnings

## 4. Pruebas de regresión del contrato general (pasan ya; fijan la regla)

- [x] 4.1 `DownloadAsync` con token y URL `HTTPS://...` en mayúsculas: la primera solicitud lleva `Authorization: token tok`
- [x] 4.2 `DownloadAsync` con token y URL `https` que responde 302 a otra `https`: `Authorization` solo en la primera (ampliar o reutilizar `DownloadAsync_Legacy_SendsTokenOnFirstRequestOnly_AndFollowsRedirect`)
- [x] 4.3 `DownloadUpdateAsync` con token, asset sin `Url` y `BrowserDownloadUrl` `https`: la solicitud lleva `Authorization: token tok` (D3-a). Si el desarrollador eligió D3-b, esta prueba afirma lo contrario y pasa al grupo 1
- [x] 4.4 `DownloadAsync` con URL `http` y proveedor que lanza: `Failed` con `Reason = TokenUnavailable` y ninguna solicitud (design, decisión 3)
- [x] 4.5 `GitHubIssueReporter.CreateIssueAsync`: ya existe `CreateIssueAsync_SendsProviderTokenInAuthorization`. Añadirle la aserción de que la solicitud va a un URI `https` (`https://api.github.com/...`), sin otra prueba nueva: esa ruta no usa `CreateRequest`
- [x] 4.6 Mutantes sobre la regla de 2.1, uno a uno: quitar la comprobación del esquema (deben fallar 1.1 a 1.5); cambiarla por `uri.Scheme.StartsWith("http")` (deben fallar las mismas); invertirla a `!= Uri.UriSchemeHttps` (deben fallar 4.1, 4.2 y 4.3). `IsAbsoluteUri` solo evita que `Uri.Scheme` lance con un URI relativo, que ninguna ruta construye: no se muta. Revertir cada mutante y anotar el resultado para el reporte del grupo 6

## 5. Revisar y actualizar las pruebas unitarias existentes (OBLIGATORIO)

- [x] 5.1 Revisar `GitHubAssetDownloaderTests` (ruta heredada), `GitHubUpdateManagerLegacyDownloadTests`, `ReviewFindingsTests` (m7), `TokenLeakTests` y `GitHubIssueReporterTests`. Verificar que ninguna aserción existente se eliminó ni se debilitó y anotar en el reporte las que se ajustaron (se espera ninguna: todas usan URLs `https`)

## 6. Ejecutar las pruebas (OBLIGATORIO)

- [x] 6.1 Pruebas del módulo: `dotnet test --project KUtilitiesCore.GitHubUpdaterTests` en verde (las de integración con `KUTILS_IT_*` pueden quedar `Inconclusive`)
- [x] 6.2 Solución: `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` (0 errores, 0 warnings) y `dotnet test --solution KUtilitiesCore.sln` sin regresiones
- [x] 6.3 Reporte en `openspec/changes/fix-updater-token-over-http/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias.md` con los comandos, los conteos y los mutantes de 4.6. Marcar el grupo solo cuando las pruebas pasen y el reporte exista

## 7. Documentación (OBLIGATORIO)

- [x] 7.1 Wiki `docs/KUtilitiesCore.GitHubUpdater.md`: en «Descarga» y «URL de la API», el token solo viaja por `https` en todas las rutas, incluidas `DownloadAsync` y el respaldo de `DownloadUpdateAsync`; en la tabla de `GitHubAssetDownloader`, la nota de `DownloadAsync`. Revisar también `KUtilitiesCore.GitHubUpdater/README.md`
- [x] 7.2 `docs/adr/ARCHITECTURE.md` §4.5: sustituir «La biblioteca no envía el token a una `API_URL` que no sea `https`» por «La biblioteca no envía el token a ninguna URL que no sea `https`; las rutas heredadas envían entonces la solicitud de forma anónima». Archivo protegido: proponer el texto al desarrollador y aplicarlo solo con su aprobación registrada en `docs/WORKLOG.md`
- [x] 7.3 `docs/PLAN.md`: en `P-13`, marcar hecha la parte de seguridad y dejar los demás menores; añadir al backlog la restricción del host del token (D2) y la extracción de la comprobación «URI absoluto `https`»; línea para las notas de la `3.0.1` («las descargas heredadas a una URL `http` ya no envían el token»). Entrada en `docs/WORKLOG.md`
- [x] 7.4 `docs/PITFALLS.md`, si aplica: un servidor GitHub Enterprise por `http` con repositorio privado deja de descargar por la ruta heredada; la salida es `https`

## Orden de implementación

0 → 1 → 2 → 3 → 4 → 5 → 6 → 7. El grupo 1 debe verse en rojo antes del 2; el 4 puede escribirse junto al 1, pero sus pruebas pasan desde el principio y sirven de red ante los mutantes.

## Lista de comprobación de pruebas

- Rutas de error: URL `http` con 404 (privado); proveedor que lanza con URL `http`; redirección `http` → `https`.
- Esquemas: `http`, `https`, `HTTPS` en mayúsculas.
- Colecciones vacías: asset con `Url` nula; release sin assets (existente, `InvalidOperationException`).
- Cadena completa: `API_URL` `http` → release con URLs `http` → descarga heredada.
- Concurrencia: no aplica (la regla no tiene estado; las descargas concurrentes ya están cubiertas).
- Grandes volúmenes: no aplica (la regla se evalúa una vez por solicitud, no depende del tamaño).

## Workflow follow-up

- Commits: `fix(GitHubUpdater): no enviar el token a urls que no son https` y, tras archivar, `docs(openspec): archivar cambio fix-updater-token-over-http y sincronizar specs`.
- Antes de archivar, revisión independiente con `adversarial-review` en otra sesión.
- Archivar con la DoD de `AGENTS.md` §8 cumplida y el reporte del grupo 6 en `reports/`; PR con `gh` contra `Dev-NET10`. Publicar `v3.0.1` desde `master` después de la fusión (lo decide el desarrollador).
