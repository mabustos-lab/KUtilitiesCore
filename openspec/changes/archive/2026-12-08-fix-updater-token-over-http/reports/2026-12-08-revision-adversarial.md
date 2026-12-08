# Revisión adversarial — `fix-updater-token-over-http` (2026-12-08)

## Veredicto

**APROBADO CON BRECHAS.** No hay hallazgos bloqueantes ni mayores. No encontré ningún camino por el que el código actual de `9d58b31`, usado como está documentado, envíe el token sin cifrar. Las brechas son de pruebas, diagnóstico, documentación y comunicación de la versión.

## Alcance y método

- Código: `git diff 4ca44a0..9d58b31`, más lectura completa de las clases que envían solicitudes (`GitHubHttp`, `HttpHandlerGuard`, `GitHubAssetDownloader`, `GitHubUpdateService`, `GitHubIssueReporter`, `GitHubUpdateManager`).
- Contratos: specs delta, spec vigente `github-updater-credentials`, proposal, design, tasks, reporte de pruebas, wiki, `ARCHITECTURE.md` §4.5 y README del paquete.
- Se siguió el skill `adversarial-review`. Su pasada inicial solo analizó los mutantes de forma teórica; aquí se **ejecutaron**.
- Segunda pasada con Opus 5.5 en esfuerzo alto, a petición del desarrollador. Revisó cómo se arma la URL de `GetLatestReleaseAsync`, la coherencia entre los requisitos de la spec y la redirección del `POST` de `GitHubIssueReporter`, que se verificó en local. Añadió H8 y cambió el seguimiento de «no verificado» a «verificado».

| Comprobación | Resultado |
| :--- | :--- |
| `dotnet build KUtilitiesCore.sln --no-incremental` (`Debug` y `Release`) | 0 errores, 0 warnings |
| `dotnet test --solution KUtilitiesCore.sln` | 822 pruebas, 755 correctas, 67 omitidas, 0 con error |
| `openspec validate fix-updater-token-over-http --strict` | válido |
| Pruebas contra un GitHub real | no ejecutadas |

## Caminos del token examinados

| Camino | ¿Puede viajar sin cifrar? | Evidencia |
| :--- | :--- | :--- |
| `DownloadAsync`, `DownloadUpdateAsync`, `DownloadAssetAsync`, `SHA256SUMS.txt`, `GetReleasesAsync` | No | Todas pasan por `GitHubHttp.CreateRequest` (`GitHubHttp.cs:84`), que usa lista de permitidos (`== https`). |
| Redirecciones manuales de las descargas | No | El token se anula tras el primer salto y el destino debe ser `https` (`GitHubAssetDownloader.cs:419-429`). Los mutantes M3 y M4 mueren. |
| `GetLatestReleaseAsync` (`DefaultRequestHeaders`) | No | Comprueba el esquema de `API_URL` (`GitHubUpdateService.cs:157-162`). El cliente se crea en cada operación, así que no queda un `Authorization` de otra. La URL de la solicitud concatena `API_URL` con `/repos/{Owner}/{Repository}/releases` (línea 164). La comprobación mira solo `API_URL`, pero el esquema y el host de la URL final son los de `API_URL`: el `/` añadido cierra el host, y `Owner`/`Repository` no pueden cambiarlo. Una `API_URL` con `#` o `?` deja la solicitud en el mismo host `https`. |
| `GitHubIssueReporter` (`DefaultRequestHeaders`) | No | URL fija `https://api.github.com` (`GitHubIssueReporter.cs:84`); `Owner` y `Repository` no cambian esquema ni host. |
| Redirección automática (manejador propio de `GetLatestReleaseAsync` y `CreateIssueAsync`) | No | Prueba local con `SocketsHttpHandler`: tras un `302`, la segunda solicitud llega sin `Authorization`. La documentación de .NET indica además que nunca sigue `https` → `http`. |
| Manejadores inyectados | No en los casos cubiertos | `HttpHandlerGuard` recorre los `DelegatingHandler` (M12 muere). Un manejador propio que reescriba la URL o reenvíe encabezados queda fuera del control de la biblioteca (ya declarado en la proposal). |

Fuente de la garantía de .NET: <https://learn.microsoft.com/dotnet/api/system.net.http.socketshttphandler.allowautoredirect>.

El token por `https` hacia cualquier host es D2 (`P-31`) y no se evalúa aquí.

## Mutantes ejecutados

Uno a uno con `dotnet test --project KUtilitiesCore.GitHubUpdaterTests` (269 pruebas); cada archivo se restauró con `git checkout` y el árbol quedó limpio.

| Mutante | Resultado |
| :--- | :--- |
| M1 `CreateRequest`: `== https` → `!= http` | **Sobrevive** |
| M2 `CreateRequest`: `&&` del token → `\|\|` | Muere |
| M3 Redirecciones: conservar el token | Muere |
| M4 Redirecciones: permitir un destino que no es `https` | Muere |
| M5 `DownloadForLegacyAsync`: usar `asset.Url` sin exigir `https` | Muere |
| M6 `RequireApiUrl`: sin exigir `https` | Muere |
| M7 `GetLatestReleaseAsync`: sin comprobar el esquema | Muere |
| M8 `GetLatestReleaseAsync`: `== https` → `!= http` | **Sobrevive** |
| M9 `GetLatestReleaseAsync`: no autenticar nunca | Muere |
| M10 `BuildReleasesUrl`: rechazar solo `http` | **Sobrevive** |
| M11 `GitHubIssueReporter`: URL `http` | Muere |
| M12 `HttpHandlerGuard`: no recorrer `DelegatingHandler` | Muere |

Los mutantes del reporte de pruebas del change (quitar la comprobación, `StartsWith("http")`, invertirla) no se repitieron.

## Hallazgos

### Bloqueantes

Ninguno.

### Mayores

Ninguno.

### Menores

**H1. Ninguna prueba fija que la regla sea una lista de permitidos (M1, M8, M10).**
`SocketsHttpHandler` acepta `ws://` y lo envía en claro. Prueba local: `GET /ws HTTP/1.1 | Authorization: token SENTINEL`. Si alguien cambia `== https` por `!= http`, las 269 pruebas siguen en verde y el token vuelve a viajar sin cifrar por `ws://`. No es un mutante equivalente.
El código actual es correcto.
Arreglo sugerido (pruebas): añadir un caso `ws://` a `DownloadAsync_HttpUrlWithToken_...`, a la prueba de `GetLatestReleaseAsync` sin `https` y a la de `InvalidConfiguration` de `GetReleasesAsync`.

**H2. El error culpa al token que la biblioteca no envió.**
Con una URL `http`, un `401` produce «Verifique que el token sea válido, no haya expirado…» y un `404` produce «…que el token tenga acceso al repositorio privado» (`GitHubHttp.cs:152-181`). La omisión no se registra en `Trace` ni aparece en `DownloadProgress`. Quien actualice a la `3.0.1` con un servidor `http` verá que debe revisar o rotar un token que está bien. Solo `PITFALLS.md`, la wiki y los XML docs explican la causa.
No reabre D1. Arreglo sugerido: indicarlo en las notas de la versión; si se quiere un mensaje propio para la solicitud anónima, hacerlo en un change aparte.

**H3. La nota prevista para la `3.0.1` no avisa de la exposición.**
`PLAN.md` dice que las descargas heredadas a `http` «ya no envían el token». No dice que la `3.0.0` lo enviaba en claro ni que quien haya usado URL `http` con token debe **revocarlo**. La `2.0.1.1` también está afectada: `DownloadAsync` añadía `Authorization` sin mirar el esquema.
Arreglo sugerido (docs): incluir ambas cosas en las notas. Marcar la `3.0.0` como obsoleta en nuget.org es una decisión del desarrollador.

**H4. XML docs incompletos o falsos.**
`GetLatestReleaseAsync` promete «una consulta autenticada» (`GitHubUpdateService.cs:122-125`), pero con una `API_URL` que no es `https` es anónima. `IGitHubUpdateManager.DownloadUpdateAsync` no tiene la nota sobre `https` que sí tiene la clase, así que quien programa contra la interfaz no la ve.
Arreglo sugerido (XML docs).

**H5. Proposal y design siguen marcando D1 y D3 como SUPUESTO.**
`design.md` (decisiones 2 y 4) y `proposal.md` («What Changes») dicen que están pendientes, aunque `WORKLOG.md` registra la aprobación. Al archivar, el historial quedaría falso.
Arreglo sugerido (OpenSpec): marcarlas como decididas **antes de archivar**.

**H6. `DownloadAsync_HttpRedirectingToHttps_NeverSendsToken` no comprueba el resultado.**
Solo mira los encabezados (`TokenTransportTests.cs`); no afirma `Downloaded` ni el contenido del archivo, así que no demuestra que el salto anónimo siga funcionando.

**H7. `ARCHITECTURE.md` §4.5 describe las redirecciones de forma más amplia que el código (anterior a este change).**
«Las redirecciones se siguen a mano, solo a `https`, con 5 saltos como máximo» vale para las descargas. `GetLatestReleaseAsync` y `CreateIssueAsync` usan redirección automática con su manejador propio. El token no se filtra (.NET borra `Authorization`). El cambio de texto requiere aprobación porque el archivo está protegido.

**H8. Dos requisitos de la spec vigente se contradicen.**
«Token obtenido del proveedor en cada operación» (`openspec/specs/github-updater-credentials/spec.md:10`, no modificado por el change) obliga a llamar a `GetTokenAsync` «y usar el valor devuelto» en toda operación. El requisito modificado «El token nunca viaja sin cifrar» obliga a no usarlo cuando el destino no es `https`. El código hace lo correcto: consulta al proveedor y no usa el valor (design, decisión 3). Al sincronizar, la spec quedaría con dos `MUST` incompatibles.
Arreglo sugerido (spec): modificar también ese requisito («…y usar el valor devuelto, salvo que la regla de transporte lo impida») o añadir la excepción en el requisito nuevo.

### Preguntas

**P1.** La sección «Seguridad del token» de `KUtilitiesCore.GitHubUpdater/README.md` no dice que el token solo viaja por `https`. Es lo primero que ve un consumidor en NuGet y el cambio de comportamiento le afecta. ¿Se añade una línea?

## Comportamientos que cambian

El único cambio observable que encontré es el aprobado: sin `https`, la solicitud sale anónima. Alcanza también a un servidor `http` que antes aceptaba el token y devolvía una URL prefirmada `https`. `wss://` pasa a ser anónimo aunque va cifrado; no es un caso de uso real. Las firmas públicas no cambian.

## Seguimiento fuera de alcance (verificado, anterior a este change)

`CreateIssueAsync` usa redirección automática. Se probó un `SocketsHttpHandler` con la configuración por omisión contra un servidor local:

| Respuesta al `POST` | Lo que hace .NET | Resultado para el llamador |
| :--- | :--- | :--- |
| `301` o `302` | Repite la solicitud como `GET`, sin cuerpo y sin `Authorization` | `200`: `CreateIssueAsync` termina con éxito **sin crear el issue** |
| `307` | Repite el `POST` con el cuerpo y sin `Authorization` | Contra GitHub, previsiblemente `401` (no verificado contra GitHub) |

El token no se filtra en ningún caso. El fallo silencioso con `301` es plausible con un repositorio renombrado o transferido; está relacionado con m8 de `P-13`. Conviene anotarlo en el backlog. Posible arreglo: `AllowAutoRedirect = false` y tratar el `3xx` como error.

## Antes de archivar

1. Corregir H5 y H8 (artefactos de OpenSpec).
2. Recomendado en este mismo change, por ser un parche de seguridad: H1 (tres casos de prueba), H4 y H6.
3. Al redactar las notas de la `3.0.1`: H2 y H3.
