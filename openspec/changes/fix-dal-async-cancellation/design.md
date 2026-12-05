# Design

## Context

Motivación en `proposal.md` («Why»). Estado actual, leído en el código el 2026-12-05:

- Los métodos asíncronos de `DaoContext` (`KUtilitiesCore.Dal/DaoContext.cs`) siguen el mismo esqueleto: `CreateCommand` → `await command.Execute...Async(cancellationToken).ConfigureAwait(false)` → `catch (DbException ex)` que hace `LogError` y lanza `DataAccessException(mensaje, sql, providerName, ex)` → `finally` que devuelve el comando al pool (`ReturnToPool`). Una `OperationCanceledException` no es `DbException` y ya pasa sin envolver (token cancelado de antemano).
- Con Microsoft.Data.SqlClient 7.1.2, cancelar el token durante la ejecución hace que el proveedor llame a `SqlCommand.Cancel()` (señal de atención) y la tarea falla con `SqlException`, no con `OperationCanceledException` (medido por H1 con `WAITFOR DELAY`). La documentación de `SqlCommand.ExecuteReaderAsync` no describe la forma de esa excepción.
- Métodos con token y su fase cancelable:

  | Método | Llamada que recibe el token | Fase posterior sin token |
  | :-- | :-- | :-- |
  | `ExecuteNonQueryAsync` | `ExecuteNonQueryAsync` | — |
  | `ScalarAsync<T>` | `ExecuteScalarAsync` | conversión del valor |
  | `ExecuteReaderAsync` → `ExecuteReaderAsyncCore` | `ExecuteReaderAsync` | lectura síncrona de filas y result sets (`IDataReaderConverter`) |
  | `FillDataSetAsync` | `ExecuteReaderAsync` | `DataTable.Load` síncrono |
  | `UpdateDataSetAsync` | solo `Task.Run` | `DbDataAdapter.Update` síncrono (no cancelable) |

- `DaoContextExt` (nombre publicado, fecha, contexto de sesión) delega en `ScalarAsync`/`ExecuteNonQueryAsync` con el token desde `fix-dal-sql-parameters` (D5): hereda el comportamiento de `DaoContext` sin cambiar.
- `BulkOperationsService` es solo síncrono; `DaoUnitOfWork.SaveChangesAsync` y los métodos asíncronos de `DaoRepository` no tienen token (ver proposal, «Fuera de alcance»).
- `TransactionBase.Dispose` sin `Commit` llama a `Rollback`, que captura cualquier excepción y llama a `Debug.Fail`.
- `Dal` tiene `Nullable enable` y referencia `Microsoft.Data.SqlClient` (ya usado por `BulkOperationsService` y `SqlConnectionLogger`): reconocer `SqlException` no añade dependencias.

## Goals / Non-Goals

**Goals:**
- Un único criterio (privado de `DaoContext`) que decide si una `DbException` capturada es una cancelación, aplicado igual en los cuatro métodos con fase cancelable.
- Sin tipos públicos nuevos, sin cambiar firmas ni la abstracción `DataAccess`.
- Pruebas unitarias deterministas sin SQL Server para todo lo que no depende del formato de `SqlException`, e integración opcional para lo que solo demuestra el servidor (señal de atención, estado de la transacción y de la conexión).

**Non-Goals:**
- Cambiar `UpdateDataSetAsync` o los métodos síncronos: aplicar el criterio donde el token no llega al proveedor solo podría reclasificar errores reales.
- Observar el token durante la lectura de filas (`ReadAsync`/`NextResultAsync`): cambia `IDataReaderConverter`; va al backlog.
- Extraer el esqueleto try/log/envolver/devolver al pool que se repite en unos diez métodos de `DaoContext` (ver «Repetición detectada»).

## Decisions

### D1. Filtro de excepción antes del envoltorio

En los `try` de `ExecuteNonQueryAsync`, `ScalarAsync`, `ExecuteReaderAsyncCore` y `FillDataSetAsync` se añade, **antes** del `catch (DbException ex)` actual:

```csharp
catch (DbException ex) when (IsExecutionCanceled(ex, cancellationToken))
{
    stopwatch.Stop();
    _logger?.LogDebug("Ejecución cancelada en {Metodo}: {Sql}", nameof(ScalarAsync), sql);
    throw new OperationCanceledException(CanceledMessage, ex, cancellationToken);
}
```

`IsExecutionCanceled` es `private static` y `CanceledMessage` una constante privada («Se canceló la ejecución del comando de base de datos.»). El `catch (DbException)` existente no cambia. `ExecuteReaderAsync` delega en `ExecuteReaderAsyncCore`, así que hereda el cambio.

- *Por qué un filtro (`when`):* no desenrolla la pila si no aplica, deja intacto el bloque de error y hace que el `finally` siga devolviendo el comando al pool.
- *Alternativa rechazada:* un ayudante genérico `ExecuteAsync<T>(Func<DbCommand, Task<T>>)` para los cuatro métodos. Reduce la repetición, pero toca el flujo de métricas y logs de cada método: es una refactorización oportunista (`AGENTS.md` §2.4).
- *Alternativa rechazada:* relanzar la `SqlException` sin envolver. Rompe el contrato de envoltorio (`docs/sql-client-standards.md` §4) y sigue sin ser una cancelación para el llamador.

### D2. Criterio: token cancelado y sin error del servidor (decidido por el desarrollador el 2026-12-05)

`IsExecutionCanceled(ex, token)` devuelve `true` solo si:

1. `token.IsCancellationRequested` es `true` cuando se evalúa el filtro, **y**
2. `ex` no es una `SqlException` con algún `SqlError` de `Number != 0` y `Class >= 11` en `Errors` (un error del servidor real: 1205, 2627, 50000…; también el tiempo de espera `-2`). Una `DbException` de otro proveedor con el token cancelado cuenta como cancelación.

Se recorre `Errors` y no solo `SqlException.Number`, que refleja únicamente el primer error; los mensajes informativos (`PRINT`, severidad 0) que el proveedor añade al final de `Errors` no cuentan.

- **Opción elegida (la de arriba):** nunca oculta un error del servidor; un interbloqueo o una violación de clave que llega a la vez que la cancelación sigue siendo `DataAccessException`.
- *Rechazada (B), solo el token:* cualquier `DbException` con el token cancelado es cancelación (como el respaldo por token de `IExceptionDetector.IsCancellation` de EF Core). Es más simple y no depende de la forma de `SqlException`, pero un error real que coincide con la cancelación se pierde como tal. El desarrollador eligió no ocultar errores del servidor.
- *Rechazada:* comparar el texto «Operation cancelled by user.»: está localizado y la documentación de SqlClient pide decidir por número, no por mensaje.
- *Rechazada:* `SqlException` con `Number == 0` sin mirar el token: el número 0 también lo usan otros errores del cliente.
- **SUPUESTO S1:** la `SqlException` que produce SqlClient 7.1.2 al cancelar con el token solo contiene errores con `Number == 0` (o de severidad menor que 11). H1 midió el tipo, no los números. La tarea 1.1 lo comprueba contra SQL Server y anota `Number`/`Class` de cada error en el reporte; si una cancelación trae un número distinto de 0 con severidad ≥ 11, se detiene la implementación y se revisa D2 (`openspec/config.yaml`, guía de apply).

### D3. `OperationCanceledException` con el token y la excepción del proveedor

`new OperationCanceledException(mensaje, ex, cancellationToken)`: al salir de un método `async`, el generador de la tarea la marca `Canceled` y al esperarla se relanza la misma instancia, con `CancellationToken` y `InnerException` (spec «Cancelación durante la ejecución termina cancelada»).

- *Rechazada:* un tipo público `DataAccessCanceledException : OperationCanceledException` con `Sql` y `ProviderName`. YAGNI: la `InnerException` conserva el diagnóstico y un tipo nuevo amplía la API pública.
- *Rechazada:* `TaskCanceledException`: está pensada para tareas, no para operaciones; quien la espere sigue capturándola como `OperationCanceledException`.
- El mensaje es un literal en español, como el resto de mensajes de excepción de `Dal` (los `.resx` son para textos de UI).

### D4. Registro y métricas

La cancelación se registra con `LogDebug` y el texto SQL (sin valores de parámetros, §7 del estándar) y sin la excepción, porque no es un fallo. No se registra métrica de tiempo, igual que en la ruta de error. Precedente: EF Core 7 separa en sus logs la cancelación del fallo. El nivel `Debug` es un SUPUESTO (S5) razonable: si el desarrollador prefiere `Information`, solo cambia D4 y el escenario de registro.

### D5. Fases sin token

En `ExecuteReaderAsyncCore` y `FillDataSetAsync` el filtro cubre todo el `try`, también la lectura síncrona posterior. **SUPUESTO S2:** SqlClient deja de observar el token cuando `ExecuteReaderAsync` termina, así que cancelarlo durante la lectura no tiene efecto y la operación acaba normalmente. Si en esa fase surgiera una `DbException` sin error del servidor con el token ya cancelado (por ejemplo, un fallo de transporte), D2 la trataría como cancelación; se acepta (ver Risks). No se añade comprobación del token entre result sets (Non-Goals).

### D6. Transacciones y estado del contexto

`DaoContext` no toca la transacción en la ruta de cancelación (spec «La cancelación no finaliza la transacción del llamador»).

- **SUPUESTO S3:** con `XACT_ABORT OFF` (valor por omisión), la señal de atención aborta el lote pero la transacción sigue abierta (`@@TRANCOUNT = 1`); liberar la `ITransaction` sin `Commit` la revierte. La tarea 4.3 lo comprueba.
- **SUPUESTO S4:** tras la atención, la conexión sigue `Open` y el comando vuelve al pool; la tarea 4.4 lo comprueba ejecutando otro comando en el mismo contexto.
- Con `XACT_ABORT ON`, el servidor revierte la transacción al recibir la atención y la `SqlTransaction` queda inutilizable; `TransactionBase.Rollback` captura el `InvalidOperationException` y llama a `Debug.Fail` (comportamiento previo, fuera de alcance; ver Risks).
- El Unit of Work no cambia: su chequeo de vitalidad (`ARCHITECTURE.md` §4.3) anula una transacción que el servidor ya terminó.

### D7. Pruebas

- **Unitarias (sin SQL Server), `KUtilitiesCore.DataAccessTests`, clase nueva `DaoContextCancellationTests`:**
  - Dobles manuales (ADR-002 los admite; un `Mock<DbCommand>` exige simular miembros protegidos y la colección de parámetros): `CancellationFakeProviderFactory`, `FakeDbConnection` (abre sin red, `State = Open`), `FakeDbCommand` (su `ExecuteNonQueryAsync`, `ExecuteScalarAsync` y `ExecuteDbDataReaderAsync` esperan con `Task.Delay(Timeout.Infinite, token)` y, al cancelarse, lanzan la `DbException` configurada; usa la colección de un `SqlCommand` interno para `Parameters`) y `FakeDbException : DbException`.
  - El proveedor se registra con un nombre propio de pruebas (`DbProviderFactories.RegisterFactory`) y el contexto se crea con un `IConnectionString` mínimo, como el de `SqlIntegrationEnvironment`.
  - Cubren: los cuatro métodos con cancelación durante la ejecución (`IsCanceled`, token, `InnerException`, `DataSet` sin tablas), la `DbException` de otro proveedor, la regresión sin token y sin cancelación (`DataAccessException`), el registro (`Mock<ILogger<DaoContext>>`: `Debug` y ningún `Error`) y una extensión (`GetServerDateTimeAsync`) sobre el contexto simulado para el escenario modificado de `dal-context-extensions`.
- **Integración opcional (`KUTILS_IT_SQL_CONNECTION`, `Inconclusive` sin ella), `DaoCancellationIntegrationTests`:** `WAITFOR DELAY '00:00:30'` con `CancelAfter(200 ms)` en los cuatro métodos (y tiempo transcurrido muy inferior a 30 s); forma de la `SqlException` interna (S1); error del servidor con el token cancelado: una `SqlException` real capturada de `THROW 50000` se lanza desde `FakeDbCommand` después de cancelar el token (determinista, sin carreras); transacción (S3, con `#CancelIt` y `Pooling = false` por `PITFALLS.md`) y contexto reutilizable (S4).
- *Alternativa rechazada:* construir `SqlException` por reflexión en pruebas unitarias: depende de miembros internos de SqlClient que cambian entre versiones.

### Reutilización (`docs/reuse-first.md`)

| Componente | Opción | Motivo |
| :-- | :-- | :-- |
| Señal de cancelación | `OperationCanceledException` de la BCL | Es la que esperan `await`, `Task.IsCanceled` y el estándar §4; sin tipo propio (D3) |
| Detección de error del servidor | `SqlException.Errors` (`Number`, `Class`) de Microsoft.Data.SqlClient, ya referenciado | Fuente estructurada que la documentación recomienda; sin dependencia nueva |
| Entorno de integración | `SqlIntegrationEnvironment` sin modificar | Ya resuelve la variable, el `Inconclusive` y la limpieza |
| Dobles del proveedor | Dobles manuales nuevos en el proyecto de pruebas | No existe un proveedor simulado en la solución; Moq no cubre bien los miembros protegidos de `DbCommand` |

### Repetición detectada (`AGENTS.md` §2.3)

El esqueleto cronómetro → `CreateCommand` → ejecutar → `LogError` + `DataAccessException` → `ReturnToPool` se repite en unos diez métodos de `DaoContext`, y este change le añade un filtro en cuatro. Se propone su extracción como tarea aparte (entrada nueva del backlog en `docs/PLAN.md`), no en este change.

### Contratos, propiedad y hilos

- Sin cambios de firma ni de propiedad: el comando sigue volviendo al pool en `finally`; la transacción es del llamador.
- XML docs en español: `<exception cref="OperationCanceledException">` y un `<remarks>` en los cuatro métodos de `IDaoContext`/`ISqlExecutorContext` (cancelación durante la ejecución, error del servidor que no se oculta, la transacción no se finaliza, la lectura de filas no observa el token); en `UpdateDataSetAsync`, que el token solo evita empezar; en `DaoContextExt`, que la cancelación durante la ejecución llega como `OperationCanceledException`.

## Risks / Trade-offs

- [S1 falso: SqlClient marca la cancelación con un número distinto de 0 y severidad ≥ 11] → D2 la seguiría envolviendo. Mitigación: la tarea 1.1 lo mide antes de implementar y detiene el change si falla.
- [Un fallo de transporte (`Number = 0`) coincide con la cancelación] → se reporta como cancelación; la conexión puede quedar cerrada. Mitigación: documentado en `<remarks>`; el siguiente uso del contexto falla con `DataAccessException` como hoy, y el estándar §2 ya pide comprobar el estado.
- [Consumidores que capturan `DataAccessException` para detectar la cancelación] → dejan de hacerlo. Mitigación: sección de cambios incompatibles en las notas de la versión (Q-06) y wiki.
- [`XACT_ABORT ON` + cancelación + `Dispose` de la transacción] → `TransactionBase.Rollback` llama a `Debug.Fail` con una transacción ya revertida por el servidor (comportamiento previo, no lo introduce este change). Mitigación: se registra en `docs/PITFALLS.md` (preventiva) y se propone como entrada del backlog; las pruebas no usan `XACT_ABORT ON`.
- [Pruebas de integración dependientes del tiempo] → `CancelAfter(200 ms)` frente a 30 s deja un margen amplio; se usa `Pooling = false` para no heredar el aislamiento de otra prueba.

## Migration Plan

Sin migración de datos. Se publica con la siguiente versión de la suite (Q-06); las notas incluyen, en «Cambios incompatibles y migración»: «cancelar durante la ejecución lanza `OperationCanceledException` (la tarea queda `Canceled`); captura `OperationCanceledException` en lugar de `DataAccessException`; la `SqlException` original está en `InnerException`». Reversión: revertir el commit `fix(KUtilitiesCore.Dal)`.
