# Tasks: `fix-dal-async-cancellation`

## Encabezado

- **Change:** `fix-dal-async-cancellation` (`P-17` de `docs/PLAN.md`; hallazgo H1 de la revisión adversarial de `fix-dal-sql-parameters`; brecha de `docs/sql-client-standards.md` §9).
- **Rama:** `fix/fix-dal-async-cancellation`, desde `Dev-NET10`.
- **Paquetes:** ninguno nuevo. Sin cambios de firma; **cambio de comportamiento observable** (tipo de excepción y estado de la tarea al cancelar durante la ejecución), documentado como incompatible en las notas de la versión (proposal, Compatibilidad).
- **Decisión (2026-12-05):** criterio de design D2 = token cancelado y sin error del servidor (el desarrollador descartó la alternativa «solo el token»).

## Visión general (SOLID)

- **Responsabilidad única:** un predicado privado de `DaoContext` (`IsExecutionCanceled`) decide qué es una cancelación; cada método solo añade el filtro `catch ... when` (design D1, D2).
- **Abierto/cerrado:** el `catch (DbException)` existente y su mensaje no cambian; la ruta nueva va antes.
- **Sustitución:** `IDaoContext`/`ISqlExecutorContext` conservan sus firmas; solo cambia la excepción documentada.

## Contexto de arquitectura

| Capa | Proyecto | Qué cambia |
| :-- | :-- | :-- |
| Abstracción | `DataAccess` | Nada |
| Implementación | `Dal` | `DaoContext` (filtro en `ExecuteNonQueryAsync`, `ScalarAsync`, `ExecuteReaderAsyncCore`, `FillDataSetAsync`); XML docs en `IDAOContext.cs`, `ISqlExecutorContext.cs`, `DaoContextExt.cs` |
| Pruebas | `DataAccessTests` | `DaoContextCancellationTests` y dobles manuales del proveedor (unitarias); `DaoCancellationIntegrationTests` (integración opcional) |
| UI | — | No se toca (sin checklist manual) |

## Orden de implementación

Rama y línea base → comprobación de S1 contra SQL Server → pruebas unitarias en rojo → corrección en `Dal` → integración opcional → revisión de pruebas existentes → ejecución y reporte → documentación.

## Modelo de errores

- `OperationCanceledException` («Se canceló la ejecución del comando de base de datos.», `CancellationToken` = token recibido, `InnerException` = excepción del proveedor): token cancelado durante la ejecución y sin error del servidor (spec `dal-async-cancellation`). Tarea en estado `Canceled`.
- `OperationCanceledException` (o derivada) del proveedor o del runtime: token cancelado de antemano; sin cambios.
- `DataAccessException` (mensajes actuales, con la `SqlException` como interna): error del servidor, también si coincide con el token cancelado; y toda `DbException` sin el token cancelado. Sin cambios.
- `ArgumentException`, `ObjectDisposedException`, `InvalidOperationException`: errores de uso, sin cambios.

## Dependencias

- Ningún paquete nuevo. Microsoft.Data.SqlClient 7.1.2 ya está referenciado por `Dal`.
- Las pruebas de integración necesitan `KUTILS_IT_SQL_CONNECTION` (por ejemplo, `tempdb` local); sin ella quedan `Inconclusive`. S1, S3 y S4 (design) solo se verifican con ella.

## 0. Configuración: crear la rama (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Crear `fix/fix-dal-async-cancellation` desde `Dev-NET10` y verificar con `git branch --show-current` (carpeta compartida: confirmar antes que ninguna otra sesión trabaja en ella; `docs/PITFALLS.md`)
- [x] 0.2 Línea base: `dotnet build KUtilitiesCore.sln --no-incremental` (0 warnings) y `dotnet test --project KUtilitiesCore.DataAccessTests` (anotar correctas, omitidas y fallidas)

## 1. Comprobación previa contra SQL Server (SUPUESTO S1)

- [x] 1.1 En `DaoCancellationIntegrationTests` (con `SqlIntegrationEnvironment`), prueba que ejecuta `WAITFOR DELAY '00:00:30'` con un `SqlCommand` del contexto y `CancelAfter(200 ms)`, captura la `SqlException` y comprueba que ningún `SqlError` tiene `Number != 0` y `Class >= 11`. Anotar `Number`, `Class` y mensaje de cada error para el reporte. Verificación: la prueba pasa con `KUTILS_IT_SQL_CONNECTION`; si falla, detener el change y revisar D2 con el desarrollador

## 2. Pruebas unitarias que fallan primero (`KUtilitiesCore.DataAccessTests`)

- [x] 2.1 Dobles manuales del proveedor (design D7): `CancellationFakeProviderFactory`, `FakeDbConnection`, `FakeDbCommand` (espera el token y lanza la `DbException` configurada; también puede lanzar sin esperar) y `FakeDbException`, registrados con `DbProviderFactories.RegisterFactory` bajo un nombre de pruebas, y un `IConnectionString` mínimo. Verificación: compila con 0 warnings y un `DaoContext` creado con ellos ejecuta `ScalarAsync` sin red
- [x] 2.2 `DaoContextCancellationTests`: un método por escenario de «Cancelación durante la ejecución termina cancelada» observable con dobles (`ExecuteNonQueryAsync`, `ScalarAsync`, `ExecuteReaderAsync`, `FillDataSetAsync` con el `DataSet` sin tablas, y `DbException` de otro proveedor): `Task.IsCanceled`, mensaje exacto, `CancellationToken == token` e `InnerException`. Verificar el **rojo** (hoy `DataAccessException`)
- [x] 2.3 Escenarios «Error del proveedor sin token» y `DbException` sin cancelación con token: siguen siendo `DataAccessException`. Verificar el **verde** (regresión)
- [x] 2.4 Escenarios de «La cancelación no se registra como error» con `Mock<ILogger<DaoContext>>`: cancelación → `Debug` con el SQL y ningún `Error`; error → `Error`. Verificar el rojo de la cancelación
- [x] 2.5 Escenario «Cancelación durante la ejecución» de `dal-context-extensions`: `GetServerDateTimeAsync(token)` y `SetSessionContextAsync(par, token)` sobre el contexto simulado terminan `Canceled` con `OperationCanceledException`. Verificar el rojo

## 3. Corrección (`KUtilitiesCore.Dal`)

- [x] 3.1 `DaoContext`: constante del mensaje, `private static bool IsExecutionCanceled(DbException, CancellationToken)` según D2 y filtro `catch (DbException ex) when (...)` antes del `catch (DbException)` en los cuatro métodos, con `LogDebug` (D1, D3, D4). `UpdateDataSetAsync` y los métodos síncronos no cambian. Verificación: pasan 2.2 a 2.5
- [x] 3.2 XML docs en español (design «Contratos»): `<exception cref="OperationCanceledException">` y `<remarks>` en los cuatro métodos de `IDaoContext`/`ISqlExecutorContext`, en `UpdateDataSetAsync` (el token solo evita empezar) y en las tres extensiones de `DaoContextExt`. Verificación: `dotnet build KUtilitiesCore.Dal --no-incremental` con 0 warnings

## 4. Pruebas de integración opcionales (`KUTILS_IT_SQL_CONNECTION`)

- [x] 4.1 `DaoCancellationIntegrationTests`: los cuatro escenarios con `WAITFOR DELAY '00:00:30'` y `CancelAfter(200 ms)` de «Cancelación durante la ejecución termina cancelada»: `OperationCanceledException` con el token, `SqlException` interna y menos de 10 s transcurridos
- [x] 4.2 «Error del servidor con el token ya cancelado»: capturar una `SqlException` real de `THROW 50000, N'Fallo controlado.', 1`, lanzarla desde `FakeDbCommand` después de cancelar el token y comprobar `DataAccessException` con ella como interna; y «Error del servidor sin cancelación» contra SQL Server con el mensaje exacto
- [x] 4.3 «Cancelación dentro de una transacción» y «Liberar sin Commit después de cancelar» (SUPUESTO S3), con `#CancelIt` y `Pooling = false`: tras cancelar, `SELECT @@TRANCOUNT` en la transacción devuelve 1; tras liberar `tx` sin `Commit`, la fila no existe
- [x] 4.4 «Comando siguiente en el mismo contexto» (SUPUESTO S4): tras una cancelación, `ScalarAsync<int>("SELECT 1")` devuelve 1
- [x] 4.5 Verificar que sin la variable todas las pruebas de integración nuevas quedan `Inconclusive` y que con ella pasan

## 5. Revisar y actualizar las pruebas unitarias existentes (OBLIGATORIO)

- [x] 5.1 Revisar `DaoContextExtTests`, `DaoParameterIntegrationTests` (`AssertEndsCanceledAsync`), `DaoContextTests` y cualquier prueba que espere `DataAccessException` al cancelar; comprobar que ninguna aserción se eliminó ni se debilitó y que siguen en verde

## 6. Ejecutar las pruebas (OBLIGATORIO)

- [x] 6.1 `dotnet test --project KUtilitiesCore.DataAccessTests` con y sin `KUTILS_IT_SQL_CONNECTION`
- [x] 6.2 `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` (0 errores, 0 warnings) y `dotnet test --solution KUtilitiesCore.sln` sin regresiones respecto de 0.2
- [x] 6.3 Reporte `openspec/changes/fix-dal-async-cancellation/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias-y-bd.md`: comandos, rojo y verde, forma medida de la `SqlException` (S1), resultado de S3 y S4, base usada para la integración (sin credenciales) y qué no verifica la CI

## 7. Documentación (OBLIGATORIO)

- [x] 7.1 `docs/sql-client-standards.md` (se actualiza solo por decisión del desarrollador: **pedir confirmación**): en §4, el criterio de cancelación frente a error del servidor; en §9, quitar la fila de `P-17`
- [x] 7.2 Wiki `docs/KUtilitiesCore.Dal.md`: reescribir el punto de «Qué NO hacer» sobre la cancelación (hoy dice que llega `DataAccessException`), la fila de `DaoContextExt` y la nota de las variantes asíncronas (cancelación, transacción del llamador, lectura sin token, `UpdateDataSetAsync`)
- [x] 7.3 `docs/PITFALLS.md`: entrada «SqlClient informa la cancelación como `SqlException`» (resuelta, con el nombre del change y la forma medida en 1.1) y entrada preventiva sobre `XACT_ABORT ON` + `TransactionBase.Rollback` → `Debug.Fail` (design Risks)
- [x] 7.4 `docs/adr/ARCHITECTURE.md` §4 (archivo protegido): **pedir aprobación al desarrollador** para añadir «4.7 Dal: cancelación de los métodos asíncronos» (criterio, `OperationCanceledException` con token e interna, la transacción no se finaliza); aplicarlo solo si la aprueba
- [x] 7.5 `docs/PLAN.md`: `P-17` hecho y entradas nuevas del backlog (cancelación durante la lectura de filas; `UpdateDataSetAsync` cancelable; extraer el esqueleto repetido de `DaoContext`; `Debug.Fail` con transacción revertida por el servidor). Entrada en `docs/WORKLOG.md`

## Checklist de pruebas (casos límite)

- Rutas de error: cancelación frente a error del servidor (1205/2627/50000), timeout (`-2`), proveedor distinto de SqlClient, token cancelado de antemano y sin token.
- Transacciones: activa al cancelar (sigue abierta, la revierte el llamador); sin transacción.
- Estado: comando devuelto al pool y contexto reutilizable; `DataSet` sin tabla parcial.
- Concurrencia: no aplica (un `DaoContext` no se comparte entre hilos, estándar §2); la cancelación llega desde otro hilo por el token y se cubre en 2.2 y 4.1.
- Colecciones vacías y grandes volúmenes: no aplican al tipo de excepción; la lectura de filas queda fuera de alcance (design D5).

## Workflow follow-up

- Commit `fix(KUtilitiesCore.Dal): lanzar operationcanceledexception al cancelar durante la ejecucion` y PR contra `Dev-NET10`, con la sección de cambios incompatibles en la descripción.
- `adversarial-review` en otra sesión antes de archivar.
- Archivar con `openspec-archive-change` y commit `docs(openspec): archivar cambio fix-dal-async-cancellation y sincronizar specs`.
