# Informe del paso N+1: pruebas unitarias y base de datos

- Fecha: 2026-12-03
- Cambio: fix-bulk-local-transaction
- Agente: Claude Code (Sonnet 5.5)
- Rama: `fix/fix-bulk-local-transaction`, desde `feature/sql-client-standards` (`a6e92be`) porque el PR 133 seguía abierto; resultados obtenidos antes del commit.
- Entorno: Windows 11, SDK 10.0.404, SQL Server local `MSSQLSERVER` 15.0.2210.4.
- Base usada: `tempdb` en `localhost`, autenticación integrada (`ALLOW_SNAPSHOT_ISOLATION OFF`, `READ_COMMITTED_SNAPSHOT OFF`).

## Comandos ejecutados

```powershell
$env:KUTILS_IT_SQL_CONNECTION = "Server=localhost;Database=tempdb;Integrated Security=true;TrustServerCertificate=true"
dotnet test --project KUtilitiesCore.DataAccessTests --filter "FullyQualifiedName~BulkOperationsServiceIntegrationTests"
dotnet test --project KUtilitiesCore.DataAccessTests
Remove-Item Env:KUTILS_IT_SQL_CONNECTION
dotnet test --project KUtilitiesCore.DataAccessTests
dotnet build KUtilitiesCore.sln --no-incremental
dotnet build KUtilitiesCore.sln --no-incremental -c Release
dotnet test --solution KUtilitiesCore.sln
```

## Línea base (antes del change)

- `dotnet build KUtilitiesCore.sln --no-incremental`: 0 warnings, 0 errores.
- `DataAccessTests`: 48 en total, 48 correctas, 0 omitidas, 0 fallidas.

## Rojo (pruebas nuevas, sin la corrección)

11 pruebas: 7 fallidas y 4 correctas.

| Prueba | Fallo |
| :--- | :--- |
| `BulkInsert_WithoutExternalTransaction_PersistsRows` | `SqlException` 3952 (snapshot no permitido en `tempdb`) |
| `BulkCopy_DataTableWithoutExternalTransaction_PersistsRows` | `SqlException` 3952 |
| `BulkInsert_SuccessfulLoadWithoutExternalTransaction_LeavesConnectionFree` | `SqlException` 3952 |
| `BulkInsert_FailedLoadWithoutExternalTransaction_LeavesConnectionFree` | Se esperaba `InvalidOperationException`; llegó `SqlException` 3952 |
| `BulkInsert_DatabaseWithoutSnapshotIsolation_PersistsRows` | `SqlException` 3952 |
| `BulkInsert_FailureMidLoadWithoutExternalTransaction_RollsBackEveryBatch` | Se esperaba `InvalidOperationException`; llegó `SqlException` 3952 |
| `BulkInsert_EmptyCollectionWithoutExternalTransaction_LeavesNoPendingTransaction` | `InvalidOperationException`: la conexión quedó con una transacción local pendiente |

Correctas en rojo (regresión): las tres de transacción externa y `BulkCopy_EmptyDataTableWithoutExternalTransaction_LeavesNoPendingTransaction`, porque un `DataTable` sin filas sale antes de abrir la transacción.

**Aislamiento de las pruebas.** En la primera ejecución del rojo, la prueba del `DataTable` vacío falló con el error 3952 y aislada pasaba: `sp_reset_connection` no restablece el nivel de aislamiento y la conexión del pool conservaba el `SNAPSHOT` de otra prueba. El ayudante usa ahora `Pooling = false` y el rojo de la tabla es el obtenido con ese ajuste.

## Verde

| Ejecución | Total | Correctas | Fallidas | Omitidas |
| :--- | :--- | :--- | :--- | :--- |
| Pruebas nuevas, con la variable | 11 | 11 | 0 | 0 |
| `DataAccessTests`, con la variable | 59 | 59 | 0 | 0 |
| `DataAccessTests`, sin la variable | 59 | 48 | 0 | 11 (`Inconclusive`) |
| Solución completa, sin la variable (`Debug`) | 486 | 470 | 0 | 16 |

La solución tenía 475 pruebas (470 correctas, 5 omitidas) según el informe de `eliminate-test-warnings`; las 11 añadidas explican la diferencia.

`dotnet build KUtilitiesCore.sln --no-incremental`: 0 warnings y 0 errores en `Debug` y `Release`.

## Comprobaciones adicionales (temporales, no versionadas)

- **Mutación sin `Commit` de la transacción local:** fallan 4 pruebas.
- **Mutación que confirma siempre (también la externa):** fallan 2 pruebas.
- **Error del servidor durante la carga** (clave primaria duplicada con `BatchSize = 1`, con y sin `SET XACT_ABORT ON` en la sesión), sin transacción externa: se propaga el `SqlException`, no persiste ninguna fila y el proceso en `Debug` no llega a `Debug.Fail`.

Con esto, el riesgo de `TransactionBase.Rollback` / `Debug.Fail` del design no se manifestó (tarea 2.3). No se probó una reversión con la conexión rota (por ejemplo, la sesión terminada desde el servidor).

## Pruebas existentes (paso N)

Ninguna prueba anterior usaba `BulkOperationsService`; no se modificó ni eliminó ninguna aserción.

## Base de datos

Cada prueba crea su tabla `dbo.BulkIt_<guid>` y la borra al terminar. Tras la última ejecución, `tempdb` no conserva ninguna tabla `BulkIt_*`. No se modificó la configuración de ninguna base.

## Qué no verifica la CI

- Sin `KUTILS_IT_SQL_CONNECTION`, las 11 pruebas nuevas quedan `Inconclusive`: la CI **no** demuestra la corrección. Solo se verificó en local.
- No se ejecutó contra una base con `ALLOW_SNAPSHOT_ISOLATION ON`, ni contra otra versión de SQL Server o Azure SQL.
- La sobrecarga `BulkCopy(IDataReader, ...)` no tiene prueba propia; comparte `ExecuteBulkOperation` con las otras dos.

## Resultado

- Estado del paso N+1: APROBADO
- Problemas de bloqueo: ninguno
