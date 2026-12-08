# Revisión adversarial — `fix-dal-mapping-followups` (2026-12-08)

- **Alcance:** commits `ce4df3f` y `cee3972` de `fix/fix-dal-mapping-followups`, comparados con `Dev-NET10` (`a246850`); 25 archivos.
- **Fuentes:** `proposal.md`, `design.md`, `tasks.md`, specs delta `dal-result-mapping` y `dal-async-cancellation`, spec viva `openspec/specs/dal-async-cancellation/spec.md`, `docs/adr/ARCHITECTURE.md` §4.1 y §4.7, `docs/KUtilitiesCore.Dal.md`, `docs/PITFALLS.md`.
- **Método:** verificación propia de compilación y pruebas; sondas temporales (archivo de pruebas borrado al terminar); 17 mutantes reales, cada uno revertido con `git checkout`. El árbol de trabajo quedó limpio.

## Verificación propia

| Comando | Resultado |
| :--- | :--- |
| `dotnet build KUtilitiesCore.sln --no-incremental -c Debug` | 0 warnings, 0 errores |
| `dotnet build KUtilitiesCore.sln --no-incremental -c Release` | 0 warnings, 0 errores |
| `dotnet test --solution KUtilitiesCore.sln` | 800 pruebas: 733 correctas, 67 omitidas, 0 con error |
| `dotnet test --project KUtilitiesCore.DataAccessTests` | 192 pruebas: 162 correctas, 30 omitidas, 0 con error |

Coincide con el reporte del change. Las omitidas son de integración (`KUTILS_IT_*`): no se ejecutó nada contra un SQL Server real.

## Sondas de comportamiento

Todas con el proveedor simulado `CancellationFakeProviderFactory`.

| Sonda | Resultado observado | Lectura |
| :--- | :--- | :--- |
| `ScalarAsync` con el token ya cancelado | `OperationCanceledException` con el token recibido; **la conexión se abre, `OnConnectionOpened` se ejecuta** y se registra `Debug` «Ejecución cancelada en ScalarAsync» | El registro es nuevo de este change (antes la excepción salía sin log). La apertura y el hook con el token ya cancelado ya ocurrían antes |
| `OnConnectionOpened` cancela el token y lanza `OperationCanceledException` | `DataAccessException` → `DataAccessException` → `OperationCanceledException`, dos entradas `Error` | Anterior al change: la apertura es síncrona dentro de `CreateCommand` y no observa el token. Los nuevos `catch` no lo cubren porque la excepción ya llega envuelta |
| El convertidor lanza `TaskCanceledException` durante la lectura y el token está cancelado | Se propaga la misma instancia, con un registro `Debug` de cancelación | Lo atrapa el nuevo `catch` (derivada de OCE). Es coherente, aunque la XML doc dice que la lectura «no observa el token» |
| El convertidor lanza una `DbException` durante la lectura y el token está cancelado | `OperationCanceledException` con el mensaje propio y la `DbException` como interna | Anterior al change: un fallo de lectura se oculta como cancelación si el token coincide en estar cancelado |
| `SqlExceptionFactory` (reflexión sobre internos de SqlClient) | Construye una `SqlException` con un error de número 0 y severidad 11; si falta un miembro, falla con su nombre | Aceptable al ser solo de pruebas. La prueba `SqlExceptionFactory_CreateCancellation_HasSingleErrorWithoutNumber` detecta cualquier cambio de forma al actualizar el paquete |
| Propiedad `protected set` heredada | Se mapea por las dos rutas | Confirma la recomendación de `PITFALLS.md`, que ninguna prueba fija |
| Propiedad `init` heredada | Se mapea por las dos rutas | Coherente con la spec |
| `override` que solo declara `get` sobre una base `virtual` con `set` público | **No se mapea** por ninguna de las dos rutas (`CanWrite == false` en el `PropertyInfo` derivado) | Contradice la letra del requisito «set visible desde el tipo del modelo»: el `set` público de la base es visible |
| Propiedad ocultada con `new` (base `string Code`, derivada `new int Code`) | `GetProperties` devuelve las dos y **ambas se asignan** desde la misma columna. Con tipos incompatibles (base `int`, derivada `new string`, valor `"ABC"`): `Translate<T>()` lanza `FormatException` y `WithResult<T>()` lanza `DataException` | Anterior al change, pero el change fija ahora por escrito qué se mapea y no lo menciona |

## Análisis de mutación

Filtro: `DaoContextCancellationTests`, `DataReaderConverterTests`, `DataReaderTranslateTests`, `ColumnNameResolver*` y `ReaderResultSet*`.

| Id | Mutante | Resultado |
| :--- | :--- | :--- |
| M1 | Quitar `when (cancellationToken.IsCancellationRequested)` en `ExecuteNonQueryAsync` | **Sobrevive** |
| M2 | Ídem en `ScalarAsync` | Muere |
| M3 | Ídem en `ExecuteReaderAsyncCore` | **Sobrevive** |
| M4 | Ídem en `FillDataSetAsync` | **Sobrevive** |
| M5–M8 | Borrar el `catch (OperationCanceledException)` de cada uno de los cuatro métodos | Mueren los cuatro |
| M9 | `throw;` → `throw new OperationCanceledException(CanceledMessage, cancellationToken)` en `FillDataSetAsync` | Muere |
| M10 | `LogDebug` → `LogError` en el nuevo `catch` de `ExecuteNonQueryAsync` | Muere |
| M11 | `nameof(ExecuteReaderAsync)` → `nameof(ExecuteReaderAsyncCore)` en el registro | Sobrevive (casi equivalente: la prueba busca la subcadena) |
| M12 | Quitar el convertidor por omisión en `ExecuteReaderAsyncCore` | Muere |
| M13 | Quitar el convertidor por omisión en `ExecuteReaderCore` | Muere |
| M14 | `!string.IsNullOrEmpty(prefix)` → `prefix != null` | Muere |
| M15 | `!string.IsNullOrEmpty(prefix)` → `prefix != string.Empty` | Muere |
| M16 | `p.CanWrite` → `p.SetMethod?.IsPublic == true` | Muere |
| M17 | `p.CanWrite` → `true` | Muere |

Puntuación: 13 de 17 muertos; 1 sobreviviente casi equivalente (M11); 3 sobrevivientes reales (M1, M3, M4), todos del mismo hueco.

## Alineación con la spec y las tareas

- **D1, propiedades mapeables:** el código no cambia y la XML doc enumera los criterios. Hay pruebas de `private set`, `init`, solo lectura, `private set` sin columna con mapeo estricto y `private set` heredado, en las dos rutas. Los casos `override` y `new` quedan fuera de la redacción (ver hallazgos).
- **D2, prefijos:** correcto; M14 y M15 mueren.
- **D3, `P-15`:** `IDataReaderConverter?` en `IDAOContext`, `DaoContext` (`ExecuteReader`, `ExecuteReaderCore`, `ExecuteReaderAsync`, `ExecuteReaderAsyncCore`). Relajar un parámetro de entrada no rompe a los llamadores, ni en binario ni en fuente. Un consumidor que **implemente** `IDAOContext` con el parámetro no anulable recibirá el warning CS8767; es un warning de fuente, no una ruptura. La spec cita `IDaoContext`, pero el tipo real es `IDAOContext`.
- **D4/D5, `Q-13`:** los cuatro `catch` están presentes, son idénticos y van antes del `catch (DbException)`. Las jerarquías no se solapan, así que el orden es correcto. Se propaga la misma instancia y se registra en `Debug`.
- **Documentación:** `ARCHITECTURE.md` §4.1 y §4.7 y la wiki dicen lo que hace el código. La wiki incluso aclara «con su mensaje y su token». La XML doc y los escenarios MODIFIED de la spec delta no lo aclaran (hallazgo Mayor). La edición de `ARCHITECTURE.md` está registrada en `WORKLOG.md`.
- **Límites y archivos protegidos:** solo cambian `Dal`, `DataAccessTests` y `docs/`. No hay paquetes nuevos ni cambios en `*.csproj` ni en `global.json`.

## Hallazgos

| Severidad | Área | Hallazgo | Evidencia | Arreglo sugerido |
| :--- | :--- | :--- | :--- | :--- |
| **Mayor** | Contrato (spec delta y XML doc pública) | Los escenarios MODIFIED de «Cancelación durante la ejecución termina cancelada» (`Consulta escalar`, `Lector`, `Llenado de DataSet`) y la frase inicial de la `<exception>` de la XML doc afirman sin condición que la excepción lleva el token recibido. Si el proveedor lanza su propia `OperationCanceledException`, se propaga con **su** token, que puede ser `CancellationToken.None`. La prueba del change lo demuestra con `new OperationCanceledException("Cancelado por el proveedor.")`. Quien escriba `catch (OperationCanceledException e) when (e.CancellationToken == token)` siguiendo la XML doc no captura esa excepción. La wiki y §4.7 ya lo dicen bien, así que la spec que se archivaría y la XML doc contradicen la documentación del propio change | `specs/dal-async-cancellation/spec.md` líneas 25, 29 y 33; `IDAOContext.cs` (dos `<exception>`), `ISqlExecutorContext.cs` (dos), `DaoContext.cs` (`ExecuteReaderAsyncCore`); `DaoContextCancellationTests.AsyncMethod_ProviderOperationCanceled_PropagatesItAndLogsDebug` | Spec: condicionar `CancellationToken == token` a que el proveedor informe con `DbException`, como ya se hace con el mensaje y la `InnerException`. XML doc: decir que en ese caso el token es el del proveedor. `PITFALLS.md`: cambiar «por tu token» por «comprobando `token.IsCancellationRequested`». No hay que cambiar código (D4) |
| Menor | Pruebas / mutación | El filtro `when (cancellationToken.IsCancellationRequested)` solo está probado en `ScalarAsync`: M1, M3 y M4 sobreviven. Sin el filtro, una `OperationCanceledException` ajena al token del llamador (por ejemplo, un tiempo de espera interno) se registraría como «Ejecución cancelada» | `ScalarAsync_ProviderOperationCanceledWithoutTokenCancellation_IsNotLogged` es la única prueba de ese camino | Parametrizar esa prueba con el `DataRow` de los cuatro métodos |
| Menor | Registro | Con el token ya cancelado al empezar, ahora se registra `Debug` «Ejecución cancelada en {Metodo}» aunque no se ejecutó nada. Antes no había entrada. La spec de registro habla de la cancelación «durante la ejecución» y ninguna prueba fija ni excluye este caso | Sonda con token cancelado en `ScalarAsync` | Aceptarlo y documentarlo (un escenario o una línea en la wiki), o decidir que el caso previo no se registra |
| Menor | Spec / mapeo | La letra «con descriptor `set` visible desde el tipo del modelo» no describe dos casos. (a) Un `override` que solo declara `get` sobre una base con `set` público **no** se mapea, aunque ese `set` es visible. (b) Una propiedad ocultada con `new` hace que se asignen **las dos** desde la misma columna; con tipos incompatibles falla la conversión (`FormatException` en `Translate<T>()`, `DataException` en `WithResult<T>()`). Las dos cosas son anteriores al change, pero el change fija ahora el criterio por escrito | Sondas `override` y `new` con las dos rutas | Spec: decir que el criterio es `PropertyInfo.CanWrite` del `PropertyInfo` que devuelve `GetProperties`, y documentar el caso `new` (o abrir un seguimiento para quedarse solo con la propiedad más derivada) |
| Menor | Pruebas | `PITFALLS.md` recomienda `protected set` para modelos con herencia. La sonda confirma que funciona, pero ninguna prueba lo fija | Sonda `protected set` heredado | Añadir una prueba por ruta, o quitar la recomendación |
| Menor | Pruebas | El escenario «Lector sin convertidor» habla de `ExecuteReader(sql, null)`, pero se prueba a través de `ExecuteReaderCore(..., dbDataReader:)`. El método público síncrono con `null` no se ejecuta en ninguna prueba; solo delega, así que el riesgo es bajo | `DataReaderConverterTests.ExecuteReaderCore_NullTranslate_ReturnsOneDataTablePerResultSet` | Opcional: ajustar el escenario o añadir la llamada pública |
| Menor | Spec (nombre) | La spec delta dice `IDaoContext`, pero el tipo es `IDAOContext` | `specs/dal-result-mapping/spec.md` línea 46 | Corregir el nombre |
| Menor | Docs | `WORKLOG.md` («Sin commit del código») y `PLAN.md` («pendiente de commit») no reflejan el commit `cee3972` | `docs/WORKLOG.md` y `docs/PLAN.md`, entradas del 2026-12-08 | Actualizarlo al archivar |
| Pregunta | Comportamiento anterior | Con el token ya cancelado, `DaoContext` abre la conexión y ejecuta `OnConnectionOpened`/`OnConnectionOpenedAsync` antes de que el proveedor observe el token. Un hook que ejecute SQL (`SetSessionContextAsync`) llega al servidor. Además, una `OperationCanceledException` dentro del hook sale como `DataAccessException` doble con dos registros `Error`. La spec viva promete «sin enviar el comando al servidor»: el comando no se envía, pero el hook sí | Sondas con token previo y con hook cancelado | ¿Se abre un seguimiento con `cancellationToken.ThrowIfCancellationRequested()` antes de `CreateCommand` en los cuatro métodos? |
| Pregunta | Comportamiento anterior | Una `DbException` durante la **lectura** de filas (después de la ejecución) se convierte en cancelación si el token está cancelado en ese momento, aunque la documentación dice que la lectura no observa el token | Sonda con un convertidor que lanza `FakeDbException` | ¿Se acepta, o se limita `IsExecutionCanceled` a la fase de ejecución? |
| Pregunta | Prefijos | «Aplicar los demás prefijos en el orden recibido» frente al código, que se queda con el primer prefijo que coincide aunque la columna resultante no exista. Con `("U", "Usr")`, `UsrName` pasa a `srName` y `Usr` nunca se prueba. Es anterior al change | `ColumnNameResolver.RemovePrefixes` | Aclarar en la spec «el primero que coincide» o abrir un seguimiento |
| Pregunta | Proceso | `ce4df3f` (`docs(plan)`, que cambia la regla de archivos protegidos de `AGENTS.md`) solo existe en esta rama, así que entrará en el PR como tercer commit | `git log a246850..HEAD` | ¿Va en este PR o se integra antes en `Dev-NET10`? |

## Veredicto

**RECHAZADO**, por un hallazgo Mayor de contrato. La spec delta que se archivaría y la XML doc pública prometen `CancellationToken == token` sin condición, y la propia prueba del change demuestra que con una `OperationCanceledException` del proveedor no se cumple. El arreglo es solo de texto (spec, XML doc y `PITFALLS.md`).

El código compila sin warnings en Debug y Release y la suite pasa. La mutación confirma pruebas sólidas, salvo el filtro `when` en tres de los cuatro métodos. Tras corregir el Mayor y, de preferencia, parametrizar esa prueba, el change estaría en condiciones de archivarse. Conviene repetir esta revisión, centrada en el texto corregido, antes de `openspec-archive-change`.
