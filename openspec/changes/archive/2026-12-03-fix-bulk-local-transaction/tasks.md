# Tasks: `fix-bulk-local-transaction`

## Encabezado

- **Change:** `fix-bulk-local-transaction` (primera parte de la propuesta `P-16`; brecha de `docs/sql-client-standards.md` §9).
- **Rama:** `fix/fix-bulk-local-transaction`, desde `Dev-NET10`. **SUPUESTO:** si el PR 133 (`feature/sql-client-standards`) aún no está fusionado, la rama sale de `feature/sql-client-standards` para poder actualizar el estándar y `PITFALLS.md`, y el PR lo indica.
- **Paquetes:** ninguno nuevo. Corrección de comportamiento sin cambio de firmas (PARCHE o parte de la siguiente versión).

## Visión general (SOLID)

Responsabilidad única: `BulkOperationsService` sigue siendo dueño solo de la transacción que él crea; la confirmación y la reversión se delegan en `TransactionBase` (contrato existente de `dal-transactions`). Sin tipos ni API nuevos.

## Contexto de arquitectura

| Capa | Proyecto | Qué cambia |
| :-- | :-- | :-- |
| Abstracción | `DataAccess` | Nada (`ITransaction` no cambia) |
| Implementación | `Dal` | `BulkOperationsService.ExecuteBulkOperation` y XML docs de `BulkCopy`/`BulkInsert` |
| Pruebas | `DataAccessTests` | Pruebas de integración opcionales (`KUTILS_IT_SQL_CONNECTION`) |
| UI | — | No se toca (sin checklist manual) |

## Modelo de errores

- Un error de la carga (`SqlException`, o `InvalidOperationException` de `SqlBulkCopy`, por ejemplo con tabla inexistente) se propaga **sin envolver**, como hoy.
- Conexión que no es `SqlConnection`: `InvalidOperationException` («BulkCopy requiere una conexión de SQL Server.»), sin cambios.
- Transacción externa ya finalizada: `InvalidOperationException` («La transacción asociada no está activa.»), sin cambios.

## 0. Configuración: crear la rama (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Crear `fix/fix-bulk-local-transaction` según el encabezado y verificar con `git branch --show-current`
- [x] 0.2 Línea base: `dotnet build KUtilitiesCore.sln --no-incremental` (0 warnings) y `dotnet test --project KUtilitiesCore.DataAccessTests` (anotar correctas, omitidas y fallidas)

## 1. Pruebas que fallan primero (`KUtilitiesCore.DataAccessTests`)

- [x] 1.1 Ayudante `SqlIntegrationEnvironment` que lee `KUTILS_IT_SQL_CONNECTION` con `Environment.GetEnvironmentVariable` y llama a `Assert.Inconclusive` (mensaje en español) si falta; crea y borra una tabla `dbo.BulkIt_<guid>` con columnas `Id int NOT NULL` y `Name nvarchar(50) NOT NULL`. Verificar que sin la variable las pruebas nuevas quedan `Inconclusive`
- [x] 1.2 `BulkOperationsServiceIntegrationTests` con un escenario por prueba de la spec `dal-transactions` (ADDED): carga correcta sin transacción externa (`BulkInsert` y `BulkCopy` con `DataTable`), conexión libre después de una carga correcta y de una fallida, base sin aislamiento snapshot (`Inconclusive` si la base lo tiene activo), fallo a mitad de carga con `BatchSize = 1` y fila final con `Name = NULL`, carga vacía, y transacción externa confirmada, revertida y con fallo (sigue viva: `GetTransactionObject()` no es `null`). La persistencia se cuenta con un `DaoContext` nuevo después de liberar el que cargó
- [x] 1.3 Ejecutar con `$env:KUTILS_IT_SQL_CONNECTION` apuntando a `tempdb` local y verificar el **rojo**: fallan las pruebas sin transacción externa y pasan las de transacción externa (regresión). Anotar los fallos para el reporte

## 2. Corrección (`KUtilitiesCore.Dal`)

- [x] 2.1 `ExecuteBulkOperation`: transacción local `ReadCommitted` con `using`, `Commit` al terminar la operación y transacción externa sin tocar (design D1-D2). Verificar que pasan todas las pruebas de 1.2
- [x] 2.2 XML docs en español del parámetro `externalTransaction` y `<remarks>` de `BulkCopy` (dos sobrecargas) y `BulkInsert`: quién es dueño de cada transacción, nivel `ReadCommitted` y alternativas rechazadas (`UseInternalTransaction`, `Snapshot`). Verificar `dotnet build KUtilitiesCore.Dal --no-incremental` con 0 warnings
- [x] 2.3 Si la prueba de reversión revela el riesgo de `TransactionBase.Rollback` / `Debug.Fail` (design, Riesgos), detenerse y actualizar los artefactos antes de seguir (regla post-apply)

## 3. Revisar y actualizar las pruebas unitarias existentes (OBLIGATORIO)

- [x] 3.1 Comprobar que ninguna prueba existente usa `BulkOperationsService` sin transacción esperando el comportamiento anterior (`ObjectDataReaderTests` y demás) y que no se modificó ni eliminó ninguna aserción

## 4. Ejecutar las pruebas (OBLIGATORIO)

- [x] 4.1 `dotnet test --project KUtilitiesCore.DataAccessTests` con y sin `KUTILS_IT_SQL_CONNECTION`: con ella, todas las nuevas en verde; sin ella, `Inconclusive`
- [x] 4.2 `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` (0 errores, 0 warnings) y `dotnet test --solution KUtilitiesCore.sln` sin regresiones respecto de 0.2
- [x] 4.3 Reporte `openspec/changes/fix-bulk-local-transaction/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias-y-bd.md`: comandos, rojo y verde, base usada (sin credenciales) y qué no verifica la CI

## 5. Documentación (OBLIGATORIO)

- [x] 5.1 `docs/sql-client-standards.md`: §5 (ya no hace falta pasar transacción para que persista; sigue siendo la forma de agrupar con otras operaciones) y quitar la fila de la carga masiva de §9. `docs/PITFALLS.md`: marcar resuelta «La carga masiva sin transacción externa no confirma». Verificar con una búsqueda que no queda la advertencia antigua fuera del histórico
- [x] 5.2 Wiki `docs/KUtilitiesCore.Dal.md`: ejemplo 4 y «Qué NO hacer» según el nuevo comportamiento
- [x] 5.3 `AGENTS.md` §6 y `docs/development_guide.md` §4: la variable `KUTILS_IT_SQL_CONNECTION` y cómo ejecutar las pruebas de integración de `Dal`
- [x] 5.4 `docs/adr/ARCHITECTURE.md` §4.3 (archivo protegido): **pedir aprobación al desarrollador** para corregir la frase «del que depende `BulkOperationsService`»; aplicarla solo si la aprueba (aprobada por el desarrollador el 2026-12-03)
- [x] 5.5 `docs/PLAN.md` (`P-16`: carga masiva hecha, quedan las demás brechas) y entrada en `docs/WORKLOG.md`

## Workflow follow-up

- Commit `fix(KUtilitiesCore.Dal): confirmar la transaccion local de la carga masiva` y PR contra `Dev-NET10`.
- `adversarial-review` en otra sesión antes de archivar.
- Archivar con `openspec-archive-change` y commit `docs(openspec): archivar cambio fix-bulk-local-transaction y sincronizar specs`.
