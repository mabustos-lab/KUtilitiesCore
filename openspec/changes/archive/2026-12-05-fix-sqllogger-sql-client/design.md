# Design

## Context

Motivación y alcance en `proposal.md`; comportamiento esperado en `specs/sql-logger`. Estado actual (comprobado el 2026-12-05):

- `SqlLogger<TCategoryName>` (`KUtilities.Logger/SqlLogger.cs`, `netstandard2.0`, `Nullable enable`) hereda de `LoggerServiceAbstract`, que crea un `LogEntry` (interno) con `DateTime.Now` y llama a `internal override WriteLog(entry)`. `CategoryName` es `typeof(T).Name`.
- `WriteLog` abre una `SqlConnection` corta por entrada, interpola `[{SchemaName}].[{TableName}]` y añade ocho parámetros con `AddWithValue`. Cualquier excepción se escribe en `Debug` y se descarta (regla de los destinos de logging, `docs/sql-client-standards.md` §4).
- `EnsureDatabaseCreated` (público, de `ISqlLoggerService<T>`) usa `private static bool _tableValidated` y `private static readonly object _lock`. En un tipo genérico, cada tipo cerrado tiene sus propios estáticos, así que el indicador es **por categoría**, no por destino. Interpola el nombre también dentro de `OBJECT_ID(N'...')`.
- `SqlLoggerServiceProvider` comparte una misma instancia de `SqlLoggerOptions` entre todos los loggers que crea; el constructor de `SqlLogger` llama a `EnsureDatabaseCreated` si `AutoCreateTable`.
- No hay `InternalsVisibleTo` y `LogEntry` es interno: las pruebas solo pueden observar el resultado en la base de datos.

## Goals / Non-Goals

**Goals:**
- Escrituras con parámetros tipados idénticos al esquema creado, `NULL` explícito y textos acotados al tamaño de la columna.
- Identificadores delimitados y escapados en un solo lugar; `OBJECT_ID` parametrizado.
- Validación de tabla recordada por destino, compartida entre tipos de categoría y segura entre hilos.
- Cero cambios de API pública y de esquema.

**Non-Goals:**
- Cambiar la política de tragarse los errores, la conexión corta por entrada o la escritura síncrona.
- Revalidar la tabla si el consumidor muta `SqlLoggerOptions` después de crear el logger (hoy tampoco se revalida). El esquema y la tabla donde se escribe quedan fijos al construir el logger (antes se leían en cada escritura); la cadena de conexión, `ApplicationName` y `ResolveUser` se siguen leyendo en cada escritura.

## Decisions

### D1. Parámetros tipados en `WriteLog`

`command.Parameters.Add(nombre, SqlDbType, tamaño).Value = valor ?? DBNull.Value` para cada columna:

| Parámetro | `SqlDbType` | Tamaño / escala |
| :--- | :--- | :--- |
| `@Timestamp` | `DateTime2` | `Scale = 7` |
| `@LogLevel` | `NVarChar` | 50 |
| `@Category` | `NVarChar` | 255 |
| `@EventId` | `Int` | — |
| `@UserName` | `NVarChar` | 255 |
| `@Message` | `NVarChar` | -1 |
| `@Exception` | `NVarChar` | -1 |
| `@ApplicationName` | `NVarChar` | 100 |

Con `Size` declarado, SqlClient envía como mucho `Size` caracteres (documentación de `SqlParameter.Size`), así que un valor más largo se recorta sin error del servidor (spec «Textos más largos que su columna se recortan»). Los tamaños viven en un solo lugar (constantes privadas) que también usa el `CREATE TABLE`, para que no se desalineen.
- *Alternativa rechazada:* recortar a mano con `Substring`. Hace lo mismo que `Size` con más código.
- *Alternativa rechazada:* no recortar y dejar que falle (error 2628). Se perdería la entrada entera, justo lo que el logger debe evitar. El desarrollador eligió recortar (2026-12-05).
- *Alternativa rechazada:* reutilizar `DaoParameterCollection` de `Dal`. `Logger` no puede depender de `Dal` (`Dal` depende de `Logger`; ciclo y `netstandard2.0`).

### D2. Identificadores delimitados

Un método privado `QuoteIdentifier(string nombre) => "[" + nombre.Replace("]", "]]") + "]"` construye `[esquema].[tabla]` una sola vez por logger (en el constructor). Los dos comandos usan ese nombre calificado. `OBJECT_ID` recibe el nombre calificado como parámetro `@objectName` (`nvarchar(max)`, valor `[esquema].[tabla]` ya escapado), así que el `'` deja de importar. `CREATE TABLE` usa el mismo nombre delimitado (los identificadores no se pueden parametrizar; el escapado cumple `docs/sql-client-standards.md` §1.5).
- *Alternativa rechazada:* `QUOTENAME` en el servidor con SQL dinámico (`EXEC sp_executesql`). Añade una capa de SQL dinámico solo para el `CREATE`, y `QUOTENAME` limita el nombre a 128 caracteres, el mismo límite que ya impone SQL Server.
- *Alternativa rechazada:* validar con una lista de caracteres permitidos. Rompería a consumidores con nombres válidos (espacios, acentos) y no es lo que pide el estándar.

### D3. Registro de destinos validados

Un tipo interno no genérico, `SqlLogTableRegistry`, guarda en un `HashSet<string>` (con `lock`) las claves de los destinos ya validados. La clave es la cadena de conexión, el esquema y la tabla, unidos con un separador que no aparece en una cadena de conexión normal (`\0`), y se comparan en forma ordinal. El esquema y la tabla entran en la clave como el nombre calificado ya delimitado (`[esquema].[tabla]`), que no es ambiguo. Un candado protege el conjunto y otro serializa las validaciones, de modo que un destino lento no bloquea a los ya validados. `EnsureDatabaseCreated`:

1. Si la clave está registrada, vuelve.
2. Bajo el `lock` del registro, comprueba otra vez, abre la conexión y ejecuta `IF OBJECT_ID(@objectName, N'U') IS NULL CREATE TABLE ...`.
3. Si termina bien, agrega la clave; si falla, escribe en `Debug` (en español, sin la cadena de conexión) y **no** la agrega.

- *Alternativa rechazada:* un indicador por instancia. Cada `CreateLogger<T>()` haría un viaje al servidor.
- *Alternativa rechazada:* `ConcurrentDictionary` sin `lock`. Dos hilos podrían ejecutar el `CREATE` a la vez; el `IF` no es atómico y el segundo fallaría (aunque sin consecuencia, porque el error se traga). Con el `lock` hay un solo `CREATE` por destino. Es el mismo patrón de doble comprobación que hoy, pero sobre una clave.
- La cadena de conexión solo se guarda en memoria dentro de la clave: nunca se registra ni se expone (`docs/sql-client-standards.md` §7).
- Un `lock` global serializa las validaciones pendientes. Con éxito ocurre una vez por destino y proceso. Un destino que falla se reintenta en cada logger nuevo, y mientras el servidor no responde los loggers que aún no están validados esperan en fila, cada uno hasta el tiempo de conexión (15 s por omisión). Se acepta y se documenta: un candado por destino no acortaría la espera de varias categorías con el mismo destino, que es el caso habitual.

### D4. Pruebas de integración opcionales

`KUtilitiesCore.LoggerTests` gana `SqlLoggerIntegrationEnvironment` (interno de pruebas), que:

- lee `KUTILS_IT_SQL_CONNECTION` (si falta, `Assert.Inconclusive` con mensaje en español);
- desactiva el pool (`Pooling = false`) y genera nombres únicos `LogIt_<guid>`;
- borra en `Dispose` todas las tablas que creó, con `DROP TABLE IF EXISTS` y el nombre escapado.

Las pruebas usan el `SqlLoggerServiceProvider` público y leen las filas con `SqlCommand` parametrizado. Una prueba por escenario de `specs/sql-logger`, incluidas:

- la de precisión: tres entradas, con la ventana antes/después y al menos una que no sea un valor redondeado a `datetime` (comprobar solo la fracción bajo 1 ms no detecta el fallo: `datetime` convertido a `datetime2(7)` queda como `.1233333`);
- la de inyección: crea una tabla centinela y comprueba que sigue existiendo.

«Servidor inaccesible» no necesita la variable: usa `Server=127.0.0.1,1;Connect Timeout=1` y solo comprueba que no hay excepción.

- Es la **segunda** copia del patrón de entorno de integración (la primera es `SqlIntegrationEnvironment` de `DataAccessTests`, en otro proyecto de pruebas). A la tercera se propone extraerlo (`AGENTS.md` §2.3); por ahora no hay un proyecto de pruebas compartido donde ponerlo.
- *Alternativa rechazada:* una costura pública para probar sin base de datos. El desarrollador eligió no añadir API pública (2026-12-05).

### Reutilización (`docs/reuse-first.md`)

| Componente | Opción | Motivo |
| :--- | :--- | :--- |
| Parámetros tipados | API de `SqlParameterCollection.Add(nombre, SqlDbType, tamaño)` (BCL del proveedor) | Ya está en la dependencia; nada que construir |
| Escapado de identificadores | Método privado de 1 línea | Trivial; `Logger` no puede usar `Dal` |
| Registro de destinos | Tipo interno nuevo con `HashSet` + `lock` | No existe nada equivalente en `Logger` ni en `KUtilitiesCore` (y `Logger` no depende de `KUtilitiesCore`) |
| Entorno de integración | Copia adaptada de `SqlIntegrationEnvironment` | Proyectos de pruebas separados; segunda repetición, sin extraer todavía |

### Contratos, propiedad y hilos

- Sin miembros públicos nuevos. XML docs en español: `<remarks>` de `SqlLogger<T>` (tipos de columna, recorte, nombres delimitados) y de `EnsureDatabaseCreated` (una vez por destino y proceso; un fallo no se recuerda).
- `WriteLog` sigue creando y liberando su conexión y su comando por entrada (`using`). El registro de destinos es estático y seguro entre hilos; la escritura de entradas no comparte estado.

## Risks / Trade-offs

- [El recorte oculta parte de un `Category` o `UserName` largo] → es preferible a perder la entrada (decisión del desarrollador, 2026-12-05). Se documenta en los `<remarks>` de `SqlLogger<T>` y en la wiki.
- [Tablas creadas a mano por el consumidor con tipos distintos] → el servidor convierte los parámetros tipados como convertía los inferidos; un `datetime` en la columna recibe `datetime2` convertido. Sin cambio de esquema.
- [Clave con la cadena de conexión en memoria] → mismo dato que ya guarda `SqlLoggerOptions`; no se registra.
- [Pruebas solo con SQL Server] → la CI no tiene la variable y las deja `Inconclusive`. El reporte del paso N+1 declara qué no verifica la CI.

## Migration Plan

Sin migración de esquema ni de datos. Se publica con la siguiente versión de la suite (Q-06). Las notas de la versión mencionan: marca de tiempo con precisión `datetime2`, entradas que antes se perdían (usuario nulo, textos largos) y nombres con caracteres especiales. Reversión: revertir el commit `fix(KUtilitiesCore.Logger)`.
