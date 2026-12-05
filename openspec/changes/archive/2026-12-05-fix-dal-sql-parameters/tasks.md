# Tasks: `fix-dal-sql-parameters`

## Encabezado

- **Change:** `fix-dal-sql-parameters` (segunda parte de la propuesta `P-16`; brechas de `docs/sql-client-standards.md` §9 en `DaoContextExt` y `DaoParameterCollection`). El change hermano `fix-sqllogger-sql-client` cubre `SqlLogger` y es independiente: puede aplicarse antes o después.
- **Rama:** `fix/fix-dal-sql-parameters`, desde `Dev-NET10`.
- **Paquetes:** ninguno nuevo. Sin cambios de firma binaria; cambio de comportamiento observable documentado como incompatible en las notas de la versión (proposal, Compatibilidad).

## Visión general (SOLID)

- **Responsabilidad única:** `DaoParameterCollection.AddCore` es el único punto que normaliza el tamaño de las cadenas y los nulos (design D1); las sobrecargas solo configuran.
- **Abierto/cerrado:** la tabla de tipos no cambia; `Add<object>(n, null)` se resuelve antes de consultarla (D2).
- **Sustitución:** la anotación `object?` no cambia el contrato binario de `IDaoParameterCollection` (D4).

## Contexto de arquitectura

| Capa | Proyecto | Qué cambia |
| :-- | :-- | :-- |
| Abstracción | `DataAccess` | Nada |
| Implementación | `Dal` | `DaoParameterCollection`, `IDaoParameterCollection` (anotaciones y XML docs), `DaoContextExt` |
| Pruebas | `DataAccessTests` | `DaoParameterCollectionTests`, `DaoContextExtTests` (unitarias) y pruebas de integración opcionales |
| UI | — | No se toca (sin checklist manual) |

## Modelo de errores

- `NotSupportedException` («Tipo '{Nombre}' no soportado.»): tipo sin mapeo con valor no nulo, sin cambios.
- `ArgumentNullException`: `GetParamValue` con nombre nulo o vacío, sin cambios.
- `InvalidCastException`: `GetParamValue<T>` con un valor de tipo incompatible (ya no con `DBNull`).
- `DataAccessException`: errores del servidor al ejecutar (incluido el 2628 por texto más largo que la columna), sin cambios en el envoltorio.
- `OperationCanceledException` (o la del proveedor): token ya cancelado; no se envuelve. Cancelado durante la ejecución llega como `DataAccessException` (`P-17`).

## 0. Configuración: crear la rama (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Crear `fix/fix-dal-sql-parameters` desde `Dev-NET10` y verificar con `git branch --show-current`
- [x] 0.2 Línea base: `dotnet build KUtilitiesCore.sln --no-incremental` (0 warnings) y `dotnet test --project KUtilitiesCore.DataAccessTests` (anotar correctas, omitidas y fallidas)

## 1. Parámetros: pruebas que fallan primero (`KUtilitiesCore.DataAccessTests`)

- [x] 1.1 `DaoParameterCollectionTests` con fábrica `() => new SqlParameter()`: un método por escenario de los requisitos «Cadenas de entrada sin tamaño explícito», «Cadenas de salida sin tamaño explícito» y «Tamaño explícito respetado» (spec `dal-parameters`), incluida la frontera de 4000 y 4001 caracteres. Verificar el **rojo** (hoy el `Size` es la longitud del valor, o 500 sin valor)
- [x] 1.2 Pruebas de los requisitos «Un valor nulo de entrada se envía como NULL» y «Valor nulo sin tipo conocido»: cadena nula, `int?` nulo, sobrecarga con `DbType`, propiedad nula, entrada sin valor, salida sin valor (sigue nula), `Add<object>` nulo, con valor y con tipo no soportado (mensaje exacto). Verificar el rojo de los casos nuevos y el verde de los que ya funcionan (regresión)
- [x] 1.3 Pruebas del requisito «Lectura de un valor NULL» de `GetParamValue<T>` (`DBNull` con `string`, `int?` e `int`; valor presente; inexistente; nombre vacío). Verificar el rojo con `DBNull`

## 2. Parámetros: corrección (`KUtilitiesCore.Dal`)

- [x] 2.1 `AddCore`: regla de tamaño por dirección y longitud, y conversión de `null` a `DBNull.Value` en `Input`/`InputOutput` (design D1). Verificar que pasan 1.1 y 1.2 salvo `Add<object>` nulo
- [x] 2.2 `Add<TType>` con `TType = object` y valor nulo sin inferencia de `DbType` (D2). Verificar que pasa todo 1.2
- [x] 2.3 `GetParamValue<T>` devuelve `default` ante `null` o `DBNull` (D3). Verificar 1.3
- [x] 2.4 Anotación `object? value` en `Add(string, object, DbType, ...)` de la interfaz y la clase (D4). Verificar `dotnet build KUtilitiesCore.Dal --no-incremental` con 0 warnings
- [x] 2.5 XML docs en español de `IDaoParameterCollection` y `DaoParameterCollection`: `<remarks>` con la regla 4000/-1, salidas a -1, `null` → `NULL`, `Add<object>(n, null)`, `GetParamValue` con `NULL` y el límite de cambiar `Value` después de `Add`

## 3. Extensiones: pruebas que fallan primero y corrección

- [x] 3.1 `DaoContextExtTests` con `Mock<ISqlExecutorContext>` y `Mock<DbConnection>`: un método por escenario del requisito «El token de cancelación llega a la ejecución» que se puede observar con dobles (token pasado a la consulta del nombre publicado, a la de la fecha, a `sp_set_session_context` y a la apertura con la conexión cerrada; sin token). Verificar el **rojo** en la ejecución
- [x] 3.2 Pruebas del requisito «Contexto de sesión con valor nulo»: capturar la colección pasada a `ExecuteNonQueryAsync` y comprobar `@value = DBNull.Value` con valor nulo y `@key`/`@value` con texto
- [x] 3.3 `DaoContextExt`: pasar el token a `ScalarAsync`/`ExecuteNonQueryAsync` con argumentos con nombre (D5); `SetSessionContextAsync` conserva su firma (D4); XML docs del token. Verificar que pasan 3.1 y 3.2

## 4. Pruebas de integración opcionales (`KUTILS_IT_SQL_CONNECTION`)

- [x] 4.1 `DaoParameterIntegrationTests`, con `SqlIntegrationEnvironment.CreateContext()` y una tabla temporal `#ParamIt (Texto nvarchar(max) NULL)`: «Texto largo persistido completo» (10 000 caracteres leídos de vuelta) y «NULL persistido» (`Add<string>(n, null)` guarda `NULL`)
- [x] 4.2 «Token ya cancelado»: las tres extensiones con un token cancelado, con la conexión abierta y cerrada, terminan canceladas y no lanzan `DataAccessException` (ampliada por 8.2)
- [x] 4.3 Verificar que sin la variable las pruebas de integración quedan `Inconclusive` (8 casos tras 8.2) y, con ella (por ejemplo, `tempdb` local), pasan

## 5. Revisar y actualizar las pruebas unitarias existentes (OBLIGATORIO)

- [x] 5.1 Revisar `DaoContextOnConnectionOpenedTests` (usa `SetSessionContextAsync`) y cualquier prueba que dependa de `Size = 500` o de `null` sin convertir; comprobar que ninguna aserción existente se eliminó ni se debilitó y que siguen en verde

## 6. Ejecutar las pruebas (OBLIGATORIO)

- [x] 6.1 `dotnet test --project KUtilitiesCore.DataAccessTests` con y sin `KUTILS_IT_SQL_CONNECTION`
- [x] 6.2 `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` (0 errores, 0 warnings) y `dotnet test --solution KUtilitiesCore.sln` sin regresiones respecto de 0.2
- [x] 6.3 Reporte `openspec/changes/fix-dal-sql-parameters/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias-y-bd.md`: comandos, rojo y verde, base usada para la integración (sin credenciales) y qué no verifica la CI

## 7. Documentación (OBLIGATORIO)

- [x] 7.1 `docs/sql-client-standards.md`: reescribir §1.3 (regla 4000/-1 y salidas a -1) y §1.4 (`null` se envía como `NULL`; `DBNull.Value` sigue siendo válido) y quitar de §9 las filas de `DaoContextExt` y `DaoParameterCollection.AddCore`
- [x] 7.2 `docs/PITFALLS.md`: marcar resuelta «Parámetros de texto truncados y `null` sin convertir» con el nombre del change
- [x] 7.3 Wiki `docs/KUtilitiesCore.Dal.md`: «Qué NO hacer» (quitar la advertencia de `null` y de 500 caracteres; añadir que un texto más largo que la columna ahora da error) y la tabla de `IDaoParameterCollection`
- [x] 7.4 `docs/adr/ARCHITECTURE.md` §4 (archivo protegido): **pedir aprobación al desarrollador** para añadir el contrato de parámetros de `Dal` (regla de tamaño y `NULL`); aplicarlo solo si la aprueba
- [x] 7.5 `docs/PLAN.md` (`P-16`: parámetros y cancelación hechos; queda `SqlLogger` si su change no se aplicó) y entrada en `docs/WORKLOG.md`

## 8. Hallazgos de la revisión adversarial (2026-12-05)

- [x] 8.1 (H2) Prueba de `null` en `InputOutput`, comprobada por mutación
- [x] 8.2 (H5) «Token ya cancelado» en las tres extensiones y con la conexión cerrada (integración opcional)
- [x] 8.3 (H3, H4, H7 y H1 documentado) Corregir estándar, wiki, `PLAN.md` (con `P-17`), `MEMORY.md` y `WORKLOG.md`
- [x] 8.4 `dotnet build` en `Debug` y `Release` y `dotnet test --solution`; actualizar el reporte

## 9. Hallazgos de la segunda revisión adversarial (2026-12-05)

- [x] 9.1 Redactar «Cancelación durante la ejecución» como comportamiento vigente y anotarlo en `P-17`
- [x] 9.2 Actualizar D6 y las tareas 4.2 y 4.3
- [x] 9.3 XML docs: `DBNull.Value` en las sobrecargas genéricas lanza `NotSupportedException`; compilar con 0 warnings

## Workflow follow-up

- Commit `fix(KUtilitiesCore.Dal): corregir tamano y nulos de parametros y propagar la cancelacion` y PR contra `Dev-NET10`, con la sección de cambios incompatibles en la descripción.
- `adversarial-review` en otra sesión antes de archivar.
- Archivar con `openspec-archive-change` y commit `docs(openspec): archivar cambio fix-dal-sql-parameters y sincronizar specs`.
