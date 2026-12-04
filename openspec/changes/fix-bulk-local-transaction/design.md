# Design

## Context

Motivación en `proposal.md` (Why). Estado actual de `BulkOperationsService.ExecuteBulkOperation` (`KUtilitiesCore.Dal/BulkInsert/BulkOperationsService.cs`):

1. Exige que `context.Connection` sea `SqlConnection` (si no, `InvalidOperationException`) y la abre si está cerrada.
2. `ITransaction transaction = externalTransaction ?? context.BeginTransaction();` → sin transacción externa abre una en `Snapshot` (valor por omisión de `IDaoContext.BeginTransaction`).
3. Crea `SqlBulkCopy` con la `SqlTransaction` subyacente (`TransactionBase.GetTransactionObject()`) y ejecuta la operación.
4. En `finally` solo cierra la conexión si la abrió él. La transacción local nunca se confirma ni se libera.

`TransactionBase` ya da la semántica que hace falta: `Commit` confirma y libera la `DbTransaction`; `Dispose` sin `Commit` revierte (contrato «Finalización explícita con reversión automática» de `dal-transactions`). El bloque comentado del mismo archivo muestra que la intención original era confirmar la transacción local y revertirla ante error.

## Goals / Non-Goals

**Goals:**
- La transacción local tiene el ciclo completo: crear (`ReadCommitted`) → operar → `Commit` → liberar; ante error, liberar sin `Commit` (reversión) y relanzar la excepción original.
- La transacción externa no se toca.
- Pruebas que reproduzcan el defecto contra un SQL Server real sin añadir dependencias.

**Non-Goals:**
- Envolver los errores de la carga en `DataAccessException` (hoy se propagan sin envolver; cambiarlo sería otro cambio de comportamiento).
- Corregir `TransactionBase` (ver Riesgos) o el cierre de la conexión abierta localmente.

## Decisions

### D1. Ciclo de la transacción local con `using` y `Commit` al final

```csharp
using ITransaction? localTransaction = externalTransaction is null
    ? context.BeginTransaction(IsolationLevel.ReadCommitted)
    : null;
ITransaction transaction = externalTransaction ?? localTransaction!;
// ... SqlBulkCopy y operation(bulkCopy) ...
localTransaction?.Commit();
```

Si `operation` lanza, el `using` libera la transacción local sin `Commit` y `TransactionBase.Dispose` la revierte; la excepción sale intacta. La transacción local se libera antes del `finally` que cierra la conexión.
- *Alternativa rechazada:* `try/catch` con `Rollback()` explícito y `throw;`. Repite lo que `Dispose` ya garantiza y añade una ruta más que probar.
- *Alternativa rechazada:* `SqlBulkCopyOptions.UseInternalTransaction` sin transacción local. Cada lote se confirma por separado, así que un fallo a mitad de carga deja filas parciales; además no se puede combinar con una transacción externa.

### D2. `ReadCommitted` para la transacción local

Decisión del desarrollador (2026-12-03). Funciona en cualquier base (no exige `ALLOW_SNAPSHOT_ISOLATION`), coincide con el valor por omisión de `DaoUnitOfWork.BeginTransaction` y para una inserción `Snapshot` no aporta nada. `IDaoContext.BeginTransaction` conserva su valor por omisión `Snapshot` (spec viva «Creación explícita de transacciones»); solo cambia el nivel que pide el servicio.
- *Alternativas rechazadas:* mantener `Snapshot` (la carga seguiría fallando en la mayoría de las bases) y hacerlo configurable en `BulkOperationsConfig` (amplía la API pública sin una necesidad concreta; YAGNI).

### D3. Pruebas de integración opcionales con `KUTILS_IT_SQL_CONNECTION`

`BulkOperationsService` exige una `SqlConnection` real y `SqlBulkCopy` no se puede simular, así que la corrección solo se demuestra contra SQL Server (decisión del desarrollador, 2026-12-03). Se sigue el patrón de `GitHubUpdaterTests`: sin la variable, `Assert.Inconclusive`.
- La variable lleva una cadena de conexión completa a una base de pruebas (por ejemplo, `Server=localhost;Database=tempdb;Integrated Security=true;TrustServerCertificate=true`). Se lee con `Environment.GetEnvironmentVariable`: no se añade `DotNetEnv` a `DataAccessTests`.
- Cada prueba crea su tabla `dbo.BulkIt_<guid>` y la borra en la limpieza; nada depende del orden ni de datos previos.
- La persistencia se comprueba **después de liberar** el contexto que cargó, con un contexto nuevo: así una transacción sin confirmar se revierte al cerrar y el conteo no se bloquea esperando sus bloqueos.
- La reversión se prueba con `BatchSize = 1` y una fila inválida al final (`NULL` en una columna `NOT NULL`): sin transacción, los lotes anteriores quedarían persistidos; con ella, el conteo es 0.
- El escenario «base sin aislamiento snapshot» se comprueba consultando `snapshot_isolation_state` de `DB_NAME()`; si la base lo tiene activado, esa prueba queda `Inconclusive`.
- *Alternativa rechazada:* esperar a `P-06` (Testcontainers), que necesita ADR y una dependencia nueva.
- Las pruebas son de integración, no reemplazan SQL Server por SQLite ni por proveedores en memoria (`AGENTS.md` §6).

### Contrato y propiedad de recursos

Sin cambios de firma. XML docs de `BulkCopy`/`BulkInsert` (parámetro `externalTransaction`) en español: sin transacción externa, el servicio crea, confirma o revierte y libera una transacción `ReadCommitted` propia; con ella, la transacción es del llamador y el servicio no la confirma, revierte ni libera. Sin cambios de hilos: la operación sigue siendo síncrona y usa la conexión del contexto (un contexto no se comparte entre hilos, `docs/sql-client-standards.md` §2).

## Reutilización

| Componente | Opción elegida | Motivo |
| :--- | :--- | :--- |
| Confirmación y reversión | `TransactionBase` existente (`Commit`, `Dispose` → reversión) | Ya cumple el contrato de `dal-transactions`; no se escribe lógica transaccional nueva |
| Nivel de aislamiento | `IDaoContext.BeginTransaction(IsolationLevel)` existente | Sin API nueva |
| Pruebas opcionales | Patrón `KUTILS_IT_*` + `Assert.Inconclusive` de `GitHubUpdaterTests` | Coherencia con la suite; sin paquetes nuevos |

## Risks / Trade-offs

- [Si SQL Server aborta la transacción por el error, `TransactionBase.Rollback` captura la excepción de `SqlTransaction.Rollback` y llama a `Debug.Fail`, que en `Debug` sin depurador puede terminar el proceso de pruebas] → la prueba de reversión lo pone en evidencia; si ocurre, se actualizan los artefactos (regla post-apply) antes de tocar `TransactionBase`.
- [Cambia el comportamiento observable sin transacción externa: ahora persiste] → es la corrección del defecto; se anota en las notas de la versión y en la wiki de `Dal`.
- [Las pruebas de integración no corren en CI sin la variable] → quedan `Inconclusive` y el desarrollador las ejecuta en local; el reporte del change registra su ejecución.
- [`docs/adr/ARCHITECTURE.md` es un archivo protegido y su §4.3 dice que `BulkOperationsService` depende del `Snapshot` por omisión] → la tarea de documentación pide aprobación expresa para corregir esa frase.

## Migration Plan

Sin migración de datos ni de API. Quien hoy llama sin transacción externa empieza a persistir; quien pasa la suya no nota cambios. Reversión: revertir el commit.
