# Tasks: `fix-dal-mapping-followups`

## Encabezado

- **Change:** `fix-dal-mapping-followups`. Reúne los seguimientos de `Dal` decididos el 2026-12-08: propiedades mapeables, prefijos `null` o vacíos, `P-15` y `Q-13`.
- **Rama:** `fix/fix-dal-mapping-followups`, desde `Dev-NET10`.
- **Paquetes:** ninguno nuevo. Cambio de anulabilidad en firmas públicas (`P-15`) y de comportamiento con prefijos `null` o vacíos; detalle en la proposal (Compatibilidad).

## Visión general (SOLID)

- **Responsabilidad única:** `ColumnNameResolver` sigue siendo el único punto que decide qué propiedades se mapean y cómo se quitan los prefijos (design D1, D2). El arreglo de prefijos vive solo ahí.
- **Abierto/cerrado y Liskov:** `IDaoContext` declara `translate` anulable y `DaoContext` cumple exactamente lo declarado (design D3).
- **DRY:** el registro de la cancelación reutiliza el mensaje y el nivel de los `catch` existentes (design D4).

## Contexto de arquitectura

| Capa | Proyecto | Qué cambia |
| :-- | :-- | :-- |
| Abstracción | `DataAccess` | Nada |
| Contrato de `Dal` | `Dal` (`IDAOContext.cs`, `ISqlExecutorContext.cs`) | Firma de `translate` anulable; XML doc de cancelación |
| Implementación | `Dal` (`DaoContext.cs`, `Helpers/ColumnNameResolver.cs`) | `catch` de `OperationCanceledException` en los cuatro métodos asíncronos; prefijos `null` o vacíos |
| Pruebas | `DataAccessTests` | `DataReaderConverterTests`, `DataReaderTranslateTests`, `DaoContextTests`, `DaoContextCancellationTests`, `CancellationFakeProvider` |
| UI | — | No se toca (sin checklist manual de UI) |

## Modelo de errores

- Mapeo estricto de `WithResult<T>()`: sin cambios. `DataException` («Ocurrió un error al traducir los datos del IDataReader.») con `InvalidOperationException` interna («Mapeo estricto fallido: las propiedades {lista} de {Tipo} no tienen columna en el resultado.»).
- Mapeo estricto de `Translate<T>()`: sin cambios. `InvalidOperationException` («Property '{Nombre}' not found in the data reader.») al enumerar.
- Prefijo `null`: deja de lanzar `ArgumentNullException` (o `DataException` con ella dentro); se ignora.
- Cancelación con `DbException`: sin cambios. `OperationCanceledException` («Se canceló la ejecución del comando de base de datos.», token recibido, `InnerException` = la `DbException`).
- Cancelación con `OperationCanceledException` del proveedor: se propaga la misma instancia y se registra en `Debug`.
- Error del servidor: sin cambios. `DataAccessException`, registrado en `Error`.

## Dependencias

- Ninguna nueva. `Microsoft.Data.SqlClient` 7.1.2 (ya referenciado) para el helper de `SqlException` de pruebas.
- Sin SQL Server: todas las pruebas nuevas usan lectores o proveedores simulados.

## 0. Configuración: crear la rama (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Crear `fix/fix-dal-mapping-followups` desde `Dev-NET10` actualizado y verificar con `git status` que es la rama activa y está limpia

## 1. Propiedades mapeables: pruebas de caracterización (spec `dal-result-mapping`, «Propiedades mapeables»; design D1)

- [x] 1.1 En `DataReaderConverterTests` y `DataReaderTranslateTests`: propiedad con `private set` y con `init` llenadas desde su columna, y `private set` sin columna con mapeo estricto que falla con el error de cada ruta. Verificar que pasan (comportamiento existente)
- [x] 1.2 En `DataReaderTranslateTests`: propiedad de solo lectura sin columna con mapeo estricto no exigida (la ruta de `WithResult<T>()` ya la tiene). Verificar que pasa
- [x] 1.3 En las dos clases: propiedad heredada con `private set` declarado en la clase base, con columna (no se asigna) y sin columna con mapeo estricto (no se exige). Verificar el **SUPUESTO** de design D1; si el resultado difiere, detenerse y preguntar al desarrollador antes de seguir
- [x] 1.4 Mutantes sobre `GetMappableProperties`: cambiar `p.CanWrite` por `p.SetMethod?.IsPublic == true` (deben fallar las pruebas de `private set`) y quitar `p.CanWrite` (debe fallar al menos una prueba de solo lectura). Revertir cada mutante y anotar el resultado para el reporte del grupo 6
- [x] 1.5 XML doc de `ColumnNameResolver.GetMappableProperties` en español: enumerar los criterios (pública, de instancia, sin índice, con `set` público, `private` o `init`, sin `IgnoreMappingAttribute`) y la limitación de la clase base. Verificar con `dotnet build KUtilitiesCore.Dal` sin warnings

## 2. Prefijos `null` o vacíos (spec `dal-result-mapping`, «Prefijos nulos o vacíos»; design D2)

- [x] 2.1 Pruebas que fallan primero, en las dos rutas: `("", "Usr")` llena `UsrName` desde `Name`; `(null, "Usr")` no lanza y llena `UsrName`; `SetColumnPrefixesToRemove(null)` no lanza y mapea por coincidencia directa (en `Translate<T>(options)`, con `ColumnPrefixesToRemove` equivalente). Verificar el **rojo** de las dos primeras (el vacío anula a `Usr`; el `null` lanza `ArgumentNullException`)
- [x] 2.2 `ColumnNameResolver.RemovePrefixes`: saltar los prefijos `string.IsNullOrEmpty`. Verificar que pasan 2.1 y todo `DataReaderConverterTests` y `DataReaderTranslateTests`
- [x] 2.3 XML doc en español de `IDataReaderConverter.SetColumnPrefixesToRemove` y `TranslateOptions.ColumnPrefixesToRemove`: los prefijos `null` o vacíos se ignoran y se aplica el primero que coincide. Verificar con `dotnet build KUtilitiesCore.Dal` sin warnings

## 3. `P-15`: `translate` anulable (spec `dal-result-mapping`, «Convertidor por omisión»; design D3)

- [x] 3.1 Prueba que falla primero en `DaoContextTests` (o en la clase de `DataReaderConverterTests` que ya usa `ExecuteReaderCore` con un `DbDataReader` simulado): `ExecuteReaderCore(sql, null, dbDataReader: …)` con dos conjuntos de resultados devuelve dos `DataTable` con sus columnas y filas, y `ExecuteReaderAsyncCore(sql, null, …, dbDataReader: …)` con uno devuelve un `DataTable`. Verificar el **rojo** como warning `CS8625` en `dotnet build KUtilitiesCore.DataAccessTests` (la puerta es cero warnings)
- [x] 3.2 Contrato: `IDaoContext.ExecuteReader` y `ExecuteReaderAsync` con `IDataReaderConverter? translate` y XML doc de `translate` según design D3. Verificar con `dotnet build KUtilitiesCore.Dal`
- [x] 3.3 Implementación: `DaoContext.ExecuteReader`, `ExecuteReaderCore`, `ExecuteReaderAsync` y `ExecuteReaderAsyncCore` con la misma firma y XML doc. Verificar que 3.1 compila sin warnings y pasa

## 4. `Q-13`: cancelación con las dos formas del proveedor (spec `dal-async-cancellation`; design D4, D5)

- [x] 4.1 `CancellationFakeProviderFactory.Error` de `DbException` a `Exception`, con su XML doc. Verificar que `DaoContextCancellationTests` sigue en verde sin cambiar aserciones
- [x] 4.2 Helper de pruebas que crea una `SqlException` con un único `SqlError` de número 0 (reflexión sobre Microsoft.Data.SqlClient 7.1.2, design D5) y falla con un mensaje que nombra el miembro que falta si la reflexión no lo encuentra. Verificar con una prueba que comprueba el número y la severidad del error creado
- [x] 4.3 Pruebas en `DaoContextCancellationTests` para los cuatro métodos con esa `SqlException` y el token cancelado: `OperationCanceledException` con el mensaje propio, `CancellationToken == token` e `InnerException` igual a la `SqlException`. Verificar que pasan (caracterización de `IsExecutionCanceled`)
- [x] 4.4 Pruebas que fallan primero para los cuatro métodos con una `OperationCanceledException` del proveedor y el token cancelado: se lanza la misma instancia (`Assert.AreSame`), no `DataAccessException`, la tarea queda `Canceled` y el logger recibe una entrada `Debug` con el SQL y ninguna `Error`. Verificar el **rojo** en las aserciones del registro
- [x] 4.5 `DaoContext`: `catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)` con registro en `Debug` y `throw;`, antes de los `catch (DbException)`, en `ExecuteNonQueryAsync`, `ScalarAsync`, `ExecuteReaderAsyncCore` y `FillDataSetAsync`. Verificar que pasan 4.3, 4.4 y todo `DaoContextCancellationTests`
- [x] 4.6 XML doc en español de la cancelación en `ISqlExecutorContext`, `IDaoContext` y `DaoContext` (`<exception cref="OperationCanceledException">` y `<remarks>`): «la excepción del proveedor como interna, si la hay» y la propagación de la `OperationCanceledException` del proveedor. Verificar con `dotnet build KUtilitiesCore.Dal` sin warnings

## 5. Revisar y actualizar las pruebas unitarias existentes (OBLIGATORIO)

- [x] 5.1 Revisar `DataReaderConverterTests`, `DataReaderTranslateTests`, `DaoContextTests`, `DaoContextCancellationTests` y `DaoCancellationIntegrationTests` (su aserción de `InnerException` sigue valiendo con SqlClient 7.x). Verificar que ninguna aserción existente se eliminó ni se debilitó y anotar en el reporte las que se ajustaron

## 6. Ejecutar las pruebas (OBLIGATORIO)

- [x] 6.1 Pruebas del módulo: `dotnet test --project KUtilitiesCore.DataAccessTests` en verde
- [x] 6.2 Solución: `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` (0 errores, 0 warnings) y `dotnet test --solution KUtilitiesCore.sln` sin regresiones
- [x] 6.3 Reporte en `openspec/changes/fix-dal-mapping-followups/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias.md` con los comandos, los conteos y los mutantes de 1.4. Marcar el grupo solo cuando las pruebas pasen y el reporte exista

## 7. Documentación (OBLIGATORIO)

- [x] 7.1 Wiki `docs/KUtilitiesCore.Dal.md`: propiedades mapeables (incluidas `private set` e `init`, y la limitación de la clase base), prefijos `null` o vacíos, `translate` anulable y la cancelación con `OperationCanceledException` del proveedor. Verificar que la tabla de tipos públicos sigue entera
- [x] 7.2 `docs/adr/ARCHITECTURE.md` §4.1 (propiedades mapeables) y §4.7 (excepción del proveedor «si la hay» y propagación de la `OperationCanceledException`). Es un archivo protegido: la aprobación del desarrollador está registrada en `docs/WORKLOG.md` (2026-12-08: §4.1 explícita; §4.7 como consecuencia de `Q-13`). Si se duda del alcance de esa aprobación para §4.7, preguntar antes de editarla
- [x] 7.3 `docs/PITFALLS.md`: la propiedad heredada con `set` privado no se mapea; con un proveedor distinto de SqlClient la cancelación puede llegar sin el mensaje propio
- [x] 7.4 `docs/PLAN.md`: `P-15` hecho; seguimiento del PR 145 (propiedades de instancia, `private set`/`init`, prefijos) cerrado; `Q-13` implementado; líneas nuevas para las notas de la `3.0.0` (prefijos `null` o vacíos, `translate` anulable y `CS8767` para implementadores de `IDaoContext`). Entrada en `docs/WORKLOG.md`

## Orden de implementación

0 → 1 → 2 → 3 → 4 → 5 → 6 → 7. Los grupos 1 y 2 tocan `ColumnNameResolver` (en ese orden, para no mezclar caracterización con corrección); el 3 empieza por el contrato (`IDaoContext`) y sigue con la implementación; el 4 es independiente de los anteriores.

## Lista de comprobación de pruebas

- Rutas de error: mapeo estricto con `private set` sin columna; prefijo `null`; `SqlException` sin error del servidor; `OperationCanceledException` del proveedor; error del servidor con el token cancelado (existente).
- Colecciones vacías: lista de prefijos `null`; resultado vacío con mapeo estricto (existente en `DataReaderTranslateTests`).
- Varios resultados: `ExecuteReaderCore` con `null` y dos conjuntos de resultados.
- Concurrencia: no aplica (sin estado compartido nuevo; el proveedor simulado se registra con un nombre propio por instancia).
- Grandes volúmenes: no aplica (la selección de propiedades y prefijos se calcula una vez por resultado).

## Workflow follow-up

- Commits: `fix(Dal): seguimientos del mapeo y la cancelacion de dal` y, tras archivar, `docs(openspec): archivar cambio fix-dal-mapping-followups y sincronizar specs`.
- Antes de archivar, revisión independiente con `adversarial-review` en otra sesión.
- Archivar con la DoD de `AGENTS.md` §8 cumplida y el reporte del grupo 6 en `reports/`; PR con `gh` contra `Dev-NET10`.
