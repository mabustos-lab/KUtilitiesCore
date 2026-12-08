# Proposal

## Why

`docs/sql-client-standards.md` §9 registra dos brechas de `KUtilitiesCore.Dal` (propuesta `P-16`, segunda parte; la carga masiva ya se corrigió en `fix-bulk-local-transaction`). Las dos se comprobaron en el código el 2026-12-05:

- **Cancelación.** `GetPublishedServerNameAsync`, `GetServerDateTimeAsync` y `SetSessionContextAsync` (`DaoContextExt`) pasan el `CancellationToken` a `OpenAsync`, pero no a `ScalarAsync` ni a `ExecuteNonQueryAsync`: una vez abierta la conexión, la consulta no se puede cancelar.
- **Parámetros.** `DaoParameterCollection.AddCore` asigna `Size = 500` a un `DbType.String` cuyo `Size` lee 0. `SqlParameter.Size` devuelve la longitud del valor cuando no se fijó un tamaño (comprobado con Microsoft.Data.SqlClient 7.1.2 contra SQL Server), así que el 500 solo se aplica a parámetros sin valor, nulos o vacíos:
  - Un texto pasado en `Add` llega completo hoy, pero cada longitud distinta declara un tamaño distinto (un plan por longitud).
  - Un valor asignado a `Value` después de `Add` y las salidas se cortan en silencio a 500 caracteres.
  - Un `InputOutput` con valor inicial queda con el tamaño de ese valor, y la salida se corta a esa longitud (comprobado: con `"abc"` vuelven 3 caracteres).
  Además, ninguna sobrecarga convierte `null` en `DBNull.Value`: `Add<string>("p", null)` falla en el servidor («expects the parameter ... which was not supplied»), y `Add<object>("p", null)` lanza `NotSupportedException` («Tipo 'Object' no soportado.»). Eso rompe `SetSessionContextAsync` con un valor `null` y `DaoRepository.MapParameters` con un valor `null` en la especificación.
- Hallazgo relacionado: `GetParamValue<T>` hace `(T)parameter.Value`, que lanza `InvalidCastException` si el valor es `DBNull.Value` (por ejemplo, un parámetro de salida que el servidor devuelve como `NULL`).

## What Changes

- Las tres extensiones de `DaoContextExt` pasan el token también a la ejecución (`ScalarAsync` / `ExecuteNonQueryAsync`).
- Cadenas (`DbType.String`) **sin tamaño** (decisión del desarrollador, 2026-12-05):
  - Entrada: `Size = 4000` si el texto cabe en 4000 caracteres (o es `null`), y `Size = -1` (`nvarchar(max)`) si es más largo, como hace EF Core. Así hay solo dos formas de plan y no se trunca nada.
  - Salida o entrada/salida: `Size = -1`, que sustituye al búfer de 500 caracteres.
  - Un tamaño explícito distinto de 0 se respeta, como hoy.
- `null` → `NULL` (decisión del desarrollador, 2026-12-05):
  - En las direcciones `Input` e `InputOutput`, un valor `null` se convierte en `DBNull.Value` en todas las sobrecargas de `Add`.
  - `Add<object>(nombre, null)` deja de lanzar: envía `NULL` con el `DbType` por omisión del proveedor.
  - `GetParamValue<T>` devuelve `default` cuando el valor es `DBNull.Value`.
- XML docs en español de `IDaoParameterCollection` y `DaoParameterCollection` con las reglas nuevas.

**Compatibilidad (paquete NuGet `KUtilitiesCore.Dal`):** no cambia ninguna firma pública, pero sí el comportamiento observable:

- Una cadena de entrada sin tamaño pasa a declararse como 4000 o -1 en lugar de la longitud del valor. Un texto pasado en `Add` llega completo, como hoy.
- Un texto de más de 500 caracteres asignado a `Value` **después** de `Add` sobre un parámetro agregado sin valor, nulo o vacío ya no se corta a 500: ahora el límite es 4000. Si se guarda en una columna más corta, el servidor responde con un error (2628) envuelto en `DataAccessException`; si es un parámetro más corto de un procedimiento, SQL Server lo trunca sin error. **Es incompatible para quien dependía de ese truncamiento.**
- Un parámetro de salida o de entrada/salida de texto sin tamaño ya no se corta (ni a 500 ni a la longitud del valor inicial).
- `sp_set_session_context` recibe un `sql_variant`, que no admite `nvarchar(max)`: un valor de sesión de más de 4000 caracteres produce ahora un error del servidor (15600, comprobado); antes ya se enviaba completo y fallaba igual si se pasaba en `Add`.
- `null` deja de fallar: se envía `NULL`.
- La cancelación de las tres extensiones ahora sí detiene la consulta. Con el token ya cancelado se lanza `OperationCanceledException`; si se cancela durante la ejecución, `DaoContext` envuelve la excepción del proveedor en `DataAccessException` (se corrige en otro change, `P-17`).

No afecta a implementadores externos de `DataAccess` (la abstracción no cambia).

## Capabilities

### New Capabilities

- `dal-parameters`: contrato de `IDaoParameterCollection`/`DaoParameterCollection`: tamaño de las cadenas sin tamaño explícito, conversión de `null` en `NULL` y lectura de valores `NULL` con `GetParamValue`.
- `dal-context-extensions`: contrato de las extensiones asíncronas de `DaoContextExt` (`GetPublishedServerNameAsync`, `GetServerDateTimeAsync`, `SetSessionContextAsync`): propagación del `CancellationToken` hasta la ejecución y valor `null` en el contexto de sesión.

### Modified Capabilities

Ninguna. `dal-connection-lifecycle` describe los hooks de apertura, no la utilidad de sesión en sí; sus requisitos no cambian.

## Impact

| Proyecto | Efecto |
| :--- | :--- |
| `KUtilitiesCore.Dal` | `DaoParameterCollection.cs` (`AddCore`, `CreateAndAdd`/`ResolveClrType`, `GetParamValue`), `IDaoParameterCollection.cs` (XML docs), `DaoContextExt.cs` |
| `KUtilitiesCore.DataAccessTests` | Pruebas unitarias nuevas (`DaoParameterCollectionTests`, `DaoContextExtTests`) con `SqlParameter` real y `Moq`; sin SQL Server |
| `KUtilitiesCore.DataAccess` | Sin cambios: la abstracción no se toca |
| `DataAccess.EfCore`, `DataAccess.Http` | Sin cambios: no usan `DaoParameterCollection` |
| `Logger` | Sin cambios aquí: `SqlLogger` va en el change `fix-sqllogger-sql-client` |
| `Data*`, `MVVM*`, UI | Sin cambios: no hablan con SQL Server |

Sin paquetes nuevos. Documentación: `docs/sql-client-standards.md` §1.3, §1.4 y §9; `docs/PITFALLS.md`; wiki `docs/KUtilitiesCore.Dal.md`; `docs/adr/ARCHITECTURE.md` §4.6 (archivo protegido, aprobado el 2026-12-05).

## Fuera de alcance

- Traducir a `OperationCanceledException` la cancelación durante la ejecución en `DaoContext` (afecta a todos sus métodos asíncronos): `P-17`.

- `SqlLogger` (`AddWithValue`, `]` sin duplicar, validación de tabla por tipo): change `fix-sqllogger-sql-client`.
- `P-15` (nulabilidad de `translate` en `ExecuteReader`) y los menores m4/m5/m7 de la revisión de `fix-bulk-local-transaction`.
- `DbType.AnsiString` y otros tipos de longitud variable (`Binary`): conservan la inferencia de SqlClient.
- `Add<TSource, TValue>(obj, expresión)` con una propiedad de tipo `object`: sigue lanzando `NotSupportedException`, como hoy, porque esa sobrecarga infiere el tipo de `TValue` y no del valor.
- Recalcular el tamaño si el consumidor cambia `DbParameter.Value` después de `Add`.
- `DaoContext.ConnectionTimeout` (tiempo de espera del comando) y los valores por omisión de transacciones: contratos vigentes.
