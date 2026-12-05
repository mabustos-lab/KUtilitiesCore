# Design

## Context

Motivación y alcance en `proposal.md`; comportamiento esperado en `specs/dal-parameters` y `specs/dal-context-extensions`. Estado actual (comprobado el 2026-12-05):

- `DaoParameterCollection` (`KUtilitiesCore.Dal/DaoParameterCollection.cs`) crea los parámetros con la fábrica del proveedor (`Func<DbParameter>`). Todas las sobrecargas de `Add` terminan en `AddCore(parameter, configure)`, que aplica `configure` y luego `Size = 500` si `DbType == String && Size == 0`. Como `SqlParameter.Size` devuelve la longitud del valor cuando no se fijó tamaño (incluso tras asignar 0), esa condición solo se cumple sin valor, con nulo o con cadena vacía. Las sobrecargas genéricas pasan antes por `CreateAndAdd(type, configure)`, que fija el `DbType` desde una tabla cerrada de tipos o lanza `NotSupportedException`. `ResolveClrType` usa el tipo real solo si `TType` es `object` **y** el valor no es nulo; con `null` queda `object` y la tabla lo rechaza.
- `GetParamValue<T>` hace `(T?)parameter.Value`: con `DBNull.Value` lanza `InvalidCastException`.
- `DaoContext.CreateCommand` copia los `DbParameter` tal cual al comando; no normaliza nada. `DaoContext` envuelve solo `DbException` en `DataAccessException` y deja pasar la cancelación (`docs/sql-client-standards.md` §4).
- `DaoContextExt` pasa el token a `OpenAsync`, pero llama a `ScalarAsync(sql)` y `ExecuteNonQueryAsync(sql, parámetros)` sin él.
- `Dal` tiene `Nullable enable`; `IDaoParameterCollection` vive en `Dal` (no en `DataAccess`), así que no afecta a las otras implementaciones.
- Comportamiento de SqlClient: un parámetro `nvarchar` de **salida** sin tamaño falla («Size property has an invalid size of 0»), y en la entrada un `Size` fijado limita lo que se envía (documentación de `SqlParameter.Size`). Por eso hoy el 500 protege las salidas sin valor y trunca los valores asignados después de `Add`.

## Goals / Non-Goals

**Goals:**
- Un único punto de normalización (`AddCore`) para el tamaño de las cadenas y la conversión de `null`, de modo que las seis sobrecargas de `Add` cumplan las specs sin repetir lógica.
- Firmas públicas binariamente compatibles: solo cambian anotaciones de nulabilidad.
- Pruebas unitarias sin base de datos para todo lo que se puede observar en el `DbParameter`, y pruebas de integración opcionales solo para lo que exige el servidor (persistencia del texto largo y del `NULL`, cancelación real).

**Non-Goals:**
- Normalizar parámetros en `DaoContext.CreateCommand` (los `DbParameter` del consumidor que no pasan por la colección quedan como están).
- Cambiar la tabla de tipos de `CreateAndAdd` o el comportamiento de `DbType.AnsiString`/`Binary`.

## Decisions

### D1. Normalización en `AddCore`, en este orden

1. `configure(parameter)` (como hoy).
2. **Tamaño de cadenas:** si `DbType == String` y el tamaño **pedido** en `Add` es 0 (las sobrecargas con `size` pasan ese argumento a `AddCore`; las demás, 0). No se lee `parameter.Size`, que ya devolvería la longitud del valor:
   - dirección `Output` o `InputOutput` → `Size = -1`;
   - dirección `Input` → `Size = 4000` si la longitud del valor es ≤ 4000, o `-1` si es mayor. La longitud se mide antes de convertir `null`: un valor `string` usa `Length`, un `char[]` su `Length`; `null`, `DBNull` u otro tipo cuentan como 0 (SqlClient los convierte).
3. **Nulos:** si la dirección es `Input` o `InputOutput` y `Value` es `null` → `Value = DBNull.Value`. `Output` y `ReturnValue` no se tocan.
4. Registrar en el diccionario (como hoy).

Un tamaño pedido distinto de 0 nunca se modifica (spec «Tamaño explícito respetado»).
- *Alternativa rechazada:* leer `parameter.Size == 0` (diseño inicial). No distingue un tamaño no indicado de uno inferido del valor.
- *Alternativa rechazada:* `Size = -1` siempre. Declara `nvarchar(max)` incluso en filtros cortos; un `max` no es comparable en todos los contextos (por ejemplo, índices) y el desarrollador eligió 4000/-1.
- *Alternativa rechazada:* dejar `Size = 0` para que SqlClient lo infiera. Genera un plan por cada longitud distinta y rompe las salidas.
- *Alternativa rechazada:* convertir `null` en `DaoContext.CreateCommand`. Arreglaría también los parámetros ajenos a la colección, pero cambia el contrato de ejecución de `DaoContext` (fuera del alcance de `P-16`) y deja la colección con valores que no reflejan lo que se envía.

### D2. `Add<object>(nombre, null)` sin inferencia

En `Add<TType>(nombre, valor, ...)`, cuando `TType` es `object` y el valor es `null`, se crea el parámetro sin fijar `DbType` (queda el del proveedor; en SqlClient, `String`) y se pasa directo a `AddCore`, que lo convierte en `DBNull.Value` (D1). Un `object` con valor sigue usando `ResolveClrType` y la tabla de tipos, así que un tipo no soportado sigue lanzando `NotSupportedException` con el mismo mensaje. Esto arregla también `SetSessionContextAsync` y `DaoRepository.MapParameters` sin tocarlos.
- *Alternativa rechazada:* añadir `object → DbType.Object` a la tabla. `DbType.Object` se traduce en `sql_variant` en SqlClient y cambiaría también el caso con valor.

### D3. `GetParamValue<T>` tolera `DBNull`

`value is null or DBNull ? default : (TValue)value`. La conversión de tipos incompatibles sigue lanzando `InvalidCastException`; no se añade `Convert.ChangeType` (cambiaría el contrato de conversión, fuera de alcance).

### D4. Anotaciones de nulabilidad (compatibles)

- `IDaoParameterCollection.Add(string, object value, DbType, ...)` y su implementación pasan a `object? value`.
- `DaoContextExt.SetSessionContextAsync` **conserva** `KeyValuePair<string, object>` (decisión del desarrollador, 2026-12-05). Con `object?`, quien pasa un `KeyValuePair<string, object>` recibe `CS8620`. Un valor nulo se envía como `NULL`; con nulabilidad activa se escribe `null!`.

El cambio es solo de metadatos de nulabilidad en un parámetro de entrada: no rompe la compatibilidad binaria ni de código para quien llama.

### D5. Token en las extensiones

`ScalarAsync<T>(sql, cancellationToken: cancellationToken)` y `ExecuteNonQueryAsync(sql, parámetros, cancellationToken: cancellationToken)`, con argumentos con nombre para no tocar los demás valores por omisión. `ConfigureAwait(false)` se mantiene. Con el token ya cancelado, la excepción de cancelación no se envuelve. Cancelada durante la ejecución, SqlClient lanza `SqlException` y `DaoContext` la envuelve en `DataAccessException`, contra §4 del estándar: se corrige aparte (`P-17`).

### D6. Pruebas

- **Unitarias (sin SQL Server), `KUtilitiesCore.DataAccessTests`:**
  - `DaoParameterCollectionTests`: colección con `() => new SqlParameter()` (`Microsoft.Data.SqlClient`, ya disponible por la referencia a `Dal`). Se aserta sobre `DbParameter.Size`, `DbType` y `Value` en cada escenario de `dal-parameters`, incluida la frontera 4000/4001.
  - `DaoContextExtTests`: `Mock<ISqlExecutorContext>` con `Connection` = `Mock<DbConnection>` (`State` abierto o cerrado). Se verifica que `ScalarAsync`/`ExecuteNonQueryAsync`/`OpenAsync` reciben **el mismo** token (`It.Is<CancellationToken>(t => t == token)`), y para la sesión se captura la `IDaoParameterCollection` (una `DaoParameterCollection` real devuelta por `CreateParameterCollection`) para comprobar `@value = DBNull.Value`.
- **Integración opcional (`KUTILS_IT_SQL_CONNECTION`, `Inconclusive` sin ella):** reutilizan `SqlIntegrationEnvironment.CreateContext()` sin modificarlo y trabajan sobre una tabla temporal `#ParamIt` del propio contexto (una sola conexión, sin limpieza). Cubren: texto de 10 000 caracteres persistido completo, `NULL` persistido, y las tres extensiones con un token ya cancelado, con la conexión abierta y cerrada (terminan canceladas, sin `DataAccessException`).
- *Alternativa rechazada:* probar el truncamiento solo con unitarias. El 500 → 4000/-1 se ve en el `DbParameter`, pero que el servidor reciba el texto entero solo lo demuestra SQL Server.

### Reutilización (`docs/reuse-first.md`)

| Componente | Opción | Motivo |
| :--- | :--- | :--- |
| Normalización de tamaño y `null` | Ampliar `DaoParameterCollection.AddCore` (opción A, código propio existente) | Es el único punto por el que pasan todas las sobrecargas; un helper nuevo duplicaría el recorrido |
| Regla 4000/-1 | Convención de EF Core (sin dependencia) | Probada en producción; se replica en 3 líneas, no justifica una referencia |
| Entorno de integración | `SqlIntegrationEnvironment` existente, sin cambios | Ya lee la variable, desactiva el pool y crea el `DaoContext` |
| Dobles de prueba | Moq (ADR-002) y `SqlParameter` real | Sin dependencias nuevas |

### Contratos, propiedad y hilos

- Sin tipos nuevos. XML docs en español (`<remarks>`) en `IDaoParameterCollection` y `DaoParameterCollection`: regla de tamaño por dirección, conversión de `null`, `Add<object>(n, null)` y `GetParamValue` con `NULL`; en `DaoContextExt`, que el token cancela también la ejecución.
- La colección sigue siendo propiedad del llamador y no es segura entre hilos (como hoy); el tamaño se decide al agregar el parámetro.

## Risks / Trade-offs

- [Un consumidor dependía del truncamiento a 500 de un valor asignado después de `Add`] → al guardar en una columna más corta recibe `DataAccessException` (error 2628); un parámetro de procedimiento más corto trunca sin error. Mitigación: sección de cambios incompatibles en las notas de la versión (Q-06) y regla en la wiki y en el estándar; el mensaje del servidor nombra la columna.
- [El consumidor cambia `DbParameter.Value` después de `Add` por un texto más largo] → con `Size = 4000` se truncaría a 4000. Mitigación: documentado en `<remarks>`; fuera de alcance (proposal).
- [Plan cache] → dos formas por parámetro (`nvarchar(4000)` y `nvarchar(max)`) en lugar de una (`nvarchar(500)`). Aceptado: es la misma convención de EF Core.
- [`Add<int>("id")` de entrada sin valor ahora envía `NULL` en lugar de fallar en el servidor] → coherente con la spec; se documenta.
- [Mocks de `ISqlExecutorContext` frágiles si la interfaz crece] → las pruebas configuran solo los miembros que usan las extensiones.

## Migration Plan

Sin migración de datos. Se publica con la siguiente versión de la suite (Q-06); las notas de la versión incluyen la sección de cambios incompatibles: valores asignados después de `Add` ya no truncados a 500, salidas de texto sin recorte, `null` enviado como `NULL` y cancelación efectiva. Reversión: revertir el commit `fix(KUtilitiesCore.Dal)`.
