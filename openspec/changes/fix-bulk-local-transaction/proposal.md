# Proposal

## Why

`BulkOperationsService` abre una transacción local cuando el llamador no le pasa una (`context.BeginTransaction()`), pero nunca la confirma, la revierte ni la libera. Además la abre en `Snapshot`, el valor por omisión de `IDaoContext.BeginTransaction`, que falla en las bases con `ALLOW_SNAPSHOT_ISOLATION OFF` (comprobado el 2026-12-03 en `tempdb`, `SiomaxDB` y `KUtilitiesLogTest` del servidor local). Resultado: la carga sin transacción externa falla o no persiste nada y deja la conexión del contexto con una transacción pendiente. Es la brecha prioritaria de `docs/sql-client-standards.md` §9 (propuesta `P-16`); el ejemplo de la wiki de `Dal` llamaba al servicio justo así.

## What Changes

- Cuando no recibe transacción externa, `BulkOperationsService` abre una transacción local **`ReadCommitted`** (decisión del desarrollador, 2026-12-03), la **confirma** si la operación termina bien, la **revierte** si falla (y relanza la excepción original) y la **libera** siempre.
- Con transacción externa nada cambia: el servicio la usa y no la confirma, revierte ni libera; sigue siendo del llamador.
- Pruebas de integración **opcionales** contra un SQL Server real en `KUtilitiesCore.DataAccessTests`, activadas con la variable `KUTILS_IT_SQL_CONNECTION` y `Inconclusive` sin ella (mismo patrón que `KUTILS_IT_*` de `GitHubUpdaterTests`, sin dependencias nuevas).
- Documentación: §5 y §9 de `docs/sql-client-standards.md`, wiki de `Dal`, `docs/adr/ARCHITECTURE.md` §4.3 (la nota «`Snapshot` ... del que depende `BulkOperationsService`» deja de ser cierta), `AGENTS.md` §6, `docs/development_guide.md` (variable nueva) y `docs/PITFALLS.md`.

**Compatibilidad:** no cambia ninguna firma pública. Sí cambia el comportamiento observable de `BulkCopy`/`BulkInsert` **sin** transacción externa: antes no persistían (o fallaban con `Snapshot`), ahora persisten con `ReadCommitted`. Es la corrección de un defecto, no un cambio incompatible para consumidores que pasan su propia transacción. No afecta a implementadores externos de `DataAccess` (la abstracción no cambia).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `dal-transactions`: se añade el requisito de la transacción local de la carga masiva (alcance, nivel de aislamiento, confirmación, reversión y liberación) y su relación con la transacción externa. Parte del change archivado `dal-explicit-transactions`.

## Impact

| Proyecto | Efecto |
| :--- | :--- |
| `KUtilitiesCore.Dal` | `BulkInsert/BulkOperationsService.cs` (`ExecuteBulkOperation`) y sus XML docs |
| `KUtilitiesCore.DataAccessTests` | Pruebas de integración opcionales nuevas y un ayudante para leer `KUTILS_IT_SQL_CONNECTION` |
| `KUtilitiesCore.DataAccess` | Sin cambios: la abstracción `ITransaction` no se toca |
| `DataAccess.EfCore`, `DataAccess.Http`, `Logger`, `Data*`, UI | Sin cambios: no usan `BulkOperationsService` |

Sin paquetes nuevos (`DotNetEnv` no se añade a `DataAccessTests`: la variable se lee del entorno).

## Fuera de alcance

- El resto de `P-16`: `CancellationToken` en `DaoContextExt`, `Size = 500` y `null` en `DaoParameterCollection`, y `SqlLogger`.
- El cierre de la conexión cuando el servicio la abrió (`connectionOpenedLocally`); con `DaoContext` la conexión ya llega abierta.
- Hacer configurable el nivel de aislamiento de la transacción local.
- El valor por omisión `Snapshot` de `IDaoContext.BeginTransaction`, que no cambia.
- Variantes asíncronas de la carga masiva y la propuesta `P-06` (Testcontainers / ADR).
