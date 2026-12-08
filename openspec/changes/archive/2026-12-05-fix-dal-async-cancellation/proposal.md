# Proposal

## Why

Cuando el `CancellationToken` se cancela mientras SQL Server ejecuta el comando, Microsoft.Data.SqlClient envía la señal de atención al servidor y la tarea falla con `SqlException`, que `DaoContext` captura como `DbException` y envuelve en `DataAccessException`. El llamador recibe un «error de acceso a datos» registrado como `LogError` en lugar de una cancelación, contra `docs/sql-client-standards.md` §4 («no envuelvas la cancelación»). Lo midió con una sonda (`WAITFOR DELAY`) la revisión adversarial de `fix-dal-sql-parameters` (hallazgo H1, archivado en `openspec/changes/archive/2026-12-05-fix-dal-sql-parameters`), y está registrado como `P-17` en `docs/PLAN.md` y como brecha en `docs/sql-client-standards.md` §9. Ese change dejó el escenario «Cancelación durante la ejecución» de `dal-context-extensions` redactado como comportamiento vigente «no deseado como contrato», a la espera de este change.

## What Changes

- **BREAKING (comportamiento observable, sin cambio de firmas):** en `ExecuteNonQueryAsync`, `ScalarAsync`, `ExecuteReaderAsync`/`ExecuteReaderAsyncCore` y `FillDataSetAsync` de `DaoContext`, una excepción del proveedor causada por la cancelación del token se relanza como `OperationCanceledException` (no `DataAccessException`):
  - la tarea termina en estado `Canceled`;
  - la excepción lleva el token recibido (`CancellationToken`) y la excepción del proveedor como `InnerException`;
  - se registra como cancelación (nivel `Debug`), no como `LogError`.
- Se distingue una cancelación real de un error de SQL que coincide con un token ya cancelado: si la `SqlException` trae un error del servidor (un `SqlError` con número distinto de 0 y severidad ≥ 11, por ejemplo 1205, 2627 o 50000) se sigue lanzando `DataAccessException` aunque el token esté cancelado (design D2; criterio decidido por el desarrollador el 2026-12-05).
- `DaoContext` no confirma, revierte ni libera una transacción activa al cancelar: la transacción queda como la dejó el servidor y la decide el llamador (su `using` sin `Commit` la revierte), como en cualquier otro fallo.
- La cancelación ya efectiva antes de ejecutar (token ya cancelado) sigue igual: `OperationCanceledException` del proveedor o del runtime, sin envolver.
- Se reescribe el escenario «Cancelación durante la ejecución» de `dal-context-extensions`, que pasa a remitir al contrato nuevo.
- XML docs en español (`<exception>` y `<remarks>`) de los métodos afectados en `IDaoContext`, `ISqlExecutorContext` y `DaoContext`.

**Compatibilidad (paquete NuGet `KUtilitiesCore.Dal`):** ninguna firma pública cambia y no hay dependencias nuevas, pero el tipo de excepción observable sí: quien capture `DataAccessException` para detectar una cancelación durante la ejecución deja de recibirla, y `Task.IsCanceled` pasa a ser `true` donde antes era `IsFaulted`. `DataAccessException` no deriva de `OperationCanceledException`, así que un `catch (DataAccessException)` ya no la intercepta. Va en la sección «Cambios incompatibles y migración» de las notas de la próxima versión (Q-06). No afecta a implementadores externos de `DataAccess` (la abstracción no cambia).

## Capabilities

### New Capabilities

- `dal-async-cancellation`: contrato de cancelación de los métodos asíncronos de `DaoContext`: tipo y estado de la tarea al cancelar durante la ejecución, distinción entre cancelación y error del servidor, transacciones activas y estado del contexto después de cancelar.

### Modified Capabilities

- `dal-context-extensions`: el requisito «El token de cancelación llega a la ejecución» cambia su escenario «Cancelación durante la ejecución» (de `DataAccessException` vigente a `OperationCanceledException`) y su texto, que remite a `dal-async-cancellation`.

## Impact

- **Código:** `KUtilitiesCore.Dal/DaoContext.cs` (bloques `catch` de cuatro métodos asíncronos y un predicado privado); XML docs en `IDAOContext.cs`, `ISqlExecutorContext.cs` y `DaoContextExt.cs`. Sin tipos públicos nuevos.
- **Pruebas:** `KUtilitiesCore.DataAccessTests` (MSTest + Moq): unitarias con un proveedor simulado registrado en `DbProviderFactories` y pruebas de integración opcionales con `KUTILS_IT_SQL_CONNECTION` (`Inconclusive` sin ella).
- **Proyectos por capa:**
  - `DataAccess` (abstracción): no se toca; la cancelación es un detalle de `Dal` y `IDaoContext` vive en `Dal`.
  - `Dal`: se modifica.
  - `DataAccess.EfCore` y `DataAccess.Http`: no se tocan (EF Core ya distingue la cancelación; `Http` no usa SqlClient). La brecha de `EfUnitOfWork.SaveChangesAsync` sin token sigue en §9 del estándar.
  - `Logger` (`SqlLogger`): no se toca; escribe de forma síncrona y sin token.
  - `Data`, `Data.Wizard`, `Data.Win`, `Data.WPF`, `MVVM`: no se tocan; sin UI, así que no hay checklist manual.
- **Documentación:** `docs/sql-client-standards.md` §4 y §9 (decisión del desarrollador), wiki `docs/KUtilitiesCore.Dal.md`, `docs/PITFALLS.md`, `docs/PLAN.md`, `docs/WORKLOG.md` y, solo con aprobación, `docs/adr/ARCHITECTURE.md` §4 (archivo protegido).
- **Parte de:** `openspec/changes/archive/2026-12-05-fix-dal-sql-parameters` (hallazgo H1 y design D5).

## Fuera de alcance

- **Carga masiva** (`BulkOperationsService.BulkInsert`/`BulkCopy`): solo tiene variantes síncronas (`WriteToServer`), sin token; no hay cancelación que traducir. Añadir variantes asíncronas sería otro change.
- **Métodos síncronos** (`ExecuteNonQuery`, `Scalar`, `ExecuteReader`, `FillDataSet`, `UpdateDataSet`): no reciben token; un `SqlCommand.Cancel()` externo sigue llegando como `DataAccessException`.
- **`UpdateDataSetAsync`:** el token solo se pasa a `Task.Run`, que ya lanza `OperationCanceledException` sin envolver si se cancela antes de empezar; `DbDataAdapter.Update` no observa el token, así que no hay cancelación durante la ejecución que traducir. Hacerlo cancelable es otro change.
- **Cancelación durante la lectura de filas o de result sets siguientes** en `ExecuteReaderAsync` y `FillDataSetAsync`: se leen de forma síncrona (`IDataReaderConverter`, `DataTable.Load`) después de que `ExecuteReaderAsync` devuelve el lector; el token no se observa en esa fase (SUPUESTO, design D5). Se propone como entrada nueva del backlog.
- **Apertura de la conexión:** `DaoContext` abre su conexión de forma síncrona (sin token); `DaoContextExt` llama a `OpenAsync` directamente, sin envolver nada.
- **`DaoUnitOfWork.SaveChangesAsync`** y los métodos asíncronos de `DaoRepository`: no reciben token (cambiar sus firmas afecta a `DataAccess`).
- Cancelación cooperativa con `SqlCommand.Cancel()` llamado por el consumidor sin token: sigue siendo `DataAccessException`.
