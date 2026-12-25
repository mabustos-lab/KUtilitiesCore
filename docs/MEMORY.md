# MEMORY.md — Memoria del proyecto

> **Uso (agente):** léela al iniciar cada sesión (junto con `PLAN.md` y `PITFALLS.md`); agrega decisiones, hallazgos y preferencias en cuanto aparezcan, y mueve a «Resueltas» las preguntas que el desarrollador conteste.
> **Formato:** entradas breves y fechadas; lo que ya registran el código, el historial de Git o los ADR no se duplica aquí, se enlaza.

## Contexto vigente

- Rama de integración: `Dev-NET10` (la rama principal de PR históricos es `master`). Migración a .NET 10 completa (change `migrate-to-dotnet10`, archivado el 2026-10-02).
- `v3.0.0` publicada en nuget.org el 2026-12-08 (etiqueta sobre `master`, `8ced46e`); `v3.0.1`, corrección del token por `http`, el mismo día (`eac73c9`); `v3.0.2`, actualización de dependencias, el 2026-12-24 (`1f23887`).
- AI Harness inicializado el 2026-11-30 desde `IA-Harness` (ver `WORKLOG.md`, «Curación del Harness»).

## Decisiones técnicas

| Fecha | Decisión | Dónde |
| :--- | :--- | :--- |
| 2026-11-30 | Pruebas con MSTest + Moq en lugar de xUnit + NSubstitute del Harness | ADR-002 |
| 2026-11-30 | Fuente única de skills `IA-Specs/skills/` con enlaces por agente | ADR-003 |
| 2026-11-30 | Las versiones de los skills del base reemplazan a las copias anteriores de `.agents/skills/` (eran versiones genéricas previas, sin contenido propio del proyecto) | `WORKLOG.md` |
| 2026-12-01 | `GitHubUpdater` 3.0: el token sale de la configuración y se obtiene con `IGitHubTokenProvider` en cada operación (nunca se guarda ni persiste en la biblioteca); `AppUpdateInfo` sin token ni clave literal | `openspec/changes/archive/2026-12-03-github-updater-private-releases` |
| 2026-12-01 | Ningún canal de releases ofrece `Draft`; gana la mayor versión SemVer propia (`SemanticVersion`), no la fecha | `openspec/changes/archive/2026-12-03-github-updater-private-releases` |
| 2026-12-01 | DPAPI en `Encryption` se compila en `net10.0` con `[SupportedOSPlatform("windows")]` (sin `#if` ni TFM `-windows`) | `openspec/changes/archive/2026-12-03-github-updater-private-releases` |
| 2026-12-01 | La suite se publica como `v3.0.0` (SemVer, Q-06); Encryption y GitHubUpdater juntos | `docs/development_guide.md` §7 |
| 2026-12-03 | La transacción local de la carga masiva es `ReadCommitted` (no configurable; `IDaoContext.BeginTransaction` sigue en `Snapshot`) y las pruebas contra SQL Server real son opcionales con `KUTILS_IT_SQL_CONNECTION`, sin dependencias nuevas | `openspec/changes/fix-bulk-local-transaction` |
| 2026-12-05 | Resto de `P-16` en dos changes (`fix-dal-sql-parameters`, `fix-sqllogger-sql-client`). En `Dal`: cadena de entrada sin tamaño → 4000 o -1 según longitud, salidas → -1; `null` → `NULL` en todas las sobrecargas (incluido `Add<object>`) y `GetParamValue` devuelve `default` ante `DBNull`. En `SqlLogger`: parámetros tipados que recortan los textos más largos que su columna en lugar de perder la entrada, y pruebas solo de integración opcional (sin costura pública) | `openspec/changes/archive/2026-12-05-fix-dal-sql-parameters`, `openspec/changes/archive/2026-12-05-fix-sqllogger-sql-client` |
| 2026-12-05 | `P-17`: al cancelar durante la ejecución, los métodos asíncronos de `DaoContext` lanzan `OperationCanceledException` solo si el token está cancelado **y** la `SqlException` no trae un error del servidor (número distinto de 0 y severidad ≥ 11); si lo trae, sigue `DataAccessException`. Se descartó decidir solo por el token | `openspec/changes/archive/2026-12-05-fix-dal-async-cancellation` (design D2) |
| 2026-12-05 | `P-18` (decisión del desarrollador): si falla la resolución del usuario en `SqlLogger` (`ResolveUser` o `Environment.UserName`), la entrada se guarda con `UserName` nulo; sin respaldo a la cuenta del proceso | `openspec/changes/archive/2026-12-05-fix-sqllogger-lost-entries` (design D1) |
| 2026-12-05 | `P-19` (decisión del desarrollador): con `AutoCreateTable = true`, ante el error 208 `SqlLogger` recrea la tabla y reintenta esa entrada una sola vez; sin costuras públicas para probarlo | `openspec/changes/archive/2026-12-05-fix-sqllogger-lost-entries` (design D2-D4) |
| 2026-12-08 | Mapeo de `Dal`: las propiedades con `private set` o `init` se siguen mapeando (se documenta); un prefijo de columna `null` o vacío se ignora; `translate` pasa a `IDataReaderConverter?` (`P-15`) | `openspec/changes/fix-dal-mapping-followups` |
| 2026-12-08 | Los cambios de comportamiento del asistente de importación salen en la versión mayor `3.0.0` | `PLAN.md` |
| 2026-11-30 | Perfil del proyecto: LIB + WPF (componentes de librería) + WinForms + cliente SQL Server; sin API, sin WEB, sin proyecto de BD | `WORKLOG.md` |

## Hallazgos

- La solución completa (librerías y pruebas) compila con cero warnings en `Debug` y `Release` desde el change `eliminate-test-warnings` (2026-12-03); cualquier warning es una regresión.
- Línea base de pruebas (2026-11-30): 225 en total, 223 correctas, 1 omitida, 1 fallida (`GitHubUpdateServiceTest`, 401 sin `GITHUB_TOKEN`, preexistente).
- Los textos de UI de `Data.WPF` salen de `Properties/Strings.resx` (change `data-wpf-localize-ui-texts`); `FieldMappingItem.IgnoreSourceColumn` se mantiene como constante por decisión del desarrollador (2026-12-03).

## Preferencias del desarrollador

- Documentación, comentarios, commits y PR en español; asuntos de commit sin acentos (`importacion`, `anadir`).
- Dos commits por change: `feat(<proyecto>)` y `docs(openspec): archivar cambio <nombre> y sincronizar specs`.
- Instalar herramientas globales sin preguntar (p. ej. CLI de OpenSpec): autorizado en la inicialización del Harness.

## Preguntas abiertas

- Ninguna.

## Resueltas

| ID | Respuesta | Fecha |
| :--- | :--- | :--- |
| Q-13 | Se relaja la spec `dal-async-cancellation` («la excepción del proveedor, si la hay») y se cubren con un proveedor simulado la `SqlException` y la `OperationCanceledException` directa. Pendiente de implementar en `fix-dal-mapping-followups`. | 2026-12-08 |
| Q-14 | Los contratos de comportamiento de `ARCHITECTURE.md` §4 se cambian con aprobación del desarrollador registrada en `WORKLOG.md`; el ADR se exige para proyectos, dependencias o límites nuevos. Aplicado en `AGENTS.md` §4. | 2026-12-08 |
| Q-08 | `docs/superpowers/` se movió a `docs/archive/superpowers/` como histórico no vigente; `docs/briefs/` se mantiene como entrada de ideas para nuevos changes (documentado en `docs/README.md`). | 2026-12-03 |
| Q-07 | Sí: archivado el 2026-12-03 tras el checklist manual de UI (aprobado por el desarrollador), con las specs sincronizadas. | 2026-12-03 |
| Q-01 | Sí: estándar propio y corto en `docs/sql-client-standards.md`, sacado de lo que `Dal` y `Logger` ya hacen, sin obligar a refactorizar, y enlazado desde `AGENTS.md` §5. Se redacta como tarea aparte (`P-14`). | 2026-12-03 |
| Q-02 | WinForms aplica por analogía las reglas de WPF, recogidas en `docs/ia-harness-winforms.md`, con copia genérica en `IA-Harness` para mejorarla con el uso. | 2026-12-03 |
| Q-03 | Sí: los textos de `Data.WPF` se migran a un `.resx` neutro en español, sin traducciones por ahora, en un change propio (`P-08`) con checklist manual de UI. | 2026-12-03 |
| Q-05 | Sí: se corrigen los 30 warnings de las pruebas en un change propio y la puerta pasa a ser «cero warnings» en toda la solución. Obligarlo por compilación (`TreatWarningsAsErrors`) se valora después con `P-04`. | 2026-12-03 |
| Q-11 | `.claude/settings.json` se mantiene versionado (modelo por omisión `sonnet`, sin secretos); las preferencias personales van en `settings.local.json`, ignorado por git. | 2026-12-03 |
| Q-06 | SemVer de tres partes (`vMAYOR.MENOR.PARCHE[-pre]`) y una sola versión para toda la suite. Notas generadas por GitHub; en cada versión mayor se añade a mano una sección de cambios incompatibles y migración. Se descartaron las cuatro partes y `CHANGELOG.md`. | 2026-12-03 |
| Q-12 | Los paquetes se publican en **nuget.org** (la fuente que ya usa `NuGet.yml`). Se descartaron GitHub Packages (exige token a los consumidores) y el modelo mixto. | 2026-12-03 |
| Q-10 | El desarrollador eliminó el token antiguo en GitHub. El historial no se reescribió: la cadena sigue en commits antiguos, pero ya no es válida. | 2026-12-03 |
| Q-04 | Sí: los workflows usan el SDK de `global.json` (.NET 10) y `dotnet.yml` se dispara también en `Dev-NET10`. | 2026-12-03 |
| Q-09 | Los comandos `.opencode/commands/opsx-*.md` los retiró `openspec update` (OpenSpec 2.x instala solo skills). | 2026-11-30 |

## Checkpoints

- 2026-11-30 — Inicialización del AI Harness (fases 1-9).
