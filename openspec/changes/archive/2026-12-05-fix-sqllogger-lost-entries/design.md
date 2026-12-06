# Design

## Context

Motivación y decisiones de producto en `proposal.md`; comportamiento esperado en `specs/sql-logger`. Estado actual (comprobado en el código el 2026-12-05, tras el change archivado `fix-sqllogger-sql-client`):

- `SqlLogger<T>.WriteLog` (`KUtilities.Logger/SqlLogger.cs`, `netstandard2.0`, `Nullable enable`) abre una `SqlConnection` corta, arma el `INSERT` con ocho parámetros tipados y llama a `GetSafeResolveduser()` **dentro** del `try` general. Ese método no captura nada: si `ResolveUser` (o `Environment.UserName`) lanza, el `catch (Exception)` de `WriteLog` escribe en `Debug` y la entrada se pierde.
- `SqlLogTableRegistry` (interno, estático) guarda en un `HashSet<string>` las claves `cadena + "\0" + [esquema].[tabla]` ya validadas. Un candado (`ValidationLock`) serializa las validaciones y otro protege el conjunto. Solo `EnsureDatabaseCreated` lo usa, y solo desde el constructor (con `AutoCreateTable`) o si el consumidor lo llama: ninguna escritura vuelve a comprobar la tabla.
- `CreateTableIfMissing` ejecuta `IF OBJECT_ID(@objectName, N'U') IS NULL CREATE TABLE ...`: es idempotente.
- `SqlLoggerServiceProvider` comparte una instancia de `SqlLoggerOptions` entre todos los loggers; `ConnectionString`, `ApplicationName`, `ResolveUser` y `AutoCreateTable` se leen en cada uso; esquema y tabla, al construir.
- Sin `InternalsVisibleTo` y `LogEntry` es interno: las pruebas solo observan la base de datos (`SqlLoggerIntegrationEnvironment`, opcional con `KUTILS_IT_SQL_CONNECTION`).
- `System.Diagnostics.Debug.WriteLine` es `[Conditional("DEBUG")]`: en el paquete compilado en `Release` no se emite nada (hallazgo; fuera de alcance, ver `proposal.md`).

## Goals / Non-Goals

**Goals:**
- Ninguna entrada se pierde por un fallo de `ResolveUser` ni por una tabla borrada (con `AutoCreateTable = true`).
- Cero consultas adicionales en una escritura que termina bien; el coste nuevo solo aparece en la ruta del error 208.
- Seguro entre hilos: un solo `CREATE` efectivo por recuperación y sin entradas duplicadas.
- Sin cambios de API pública ni de esquema.

**Non-Goals:**
- Tratar errores distintos del 208 (ver `proposal.md`, «Fuera de alcance»).
- Más de un reintento, reintentos con espera o detección de errores transitorios.

## Decisions

### D1. El usuario se resuelve una vez por entrada, antes de conectar, y un fallo da `NULL`

`WriteLog` calcula primero todos los valores de la entrada (usuario, reporte de excepción, nivel, categoría) y después escribe. La resolución del usuario se envuelve en su propio `try/catch (Exception)`:

- Si lanza, el valor es `null` (se envía `NULL`, como ya hace `AddText`) y se escribe en `Debug`: «No se pudo resolver el usuario del registro SQL ({tipo de la excepción}); la entrada se guarda sin usuario.».
- El fallo no se recuerda: la siguiente entrada vuelve a llamar al delegado (spec «Delegado que falla solo una vez»).
- El valor calculado se reutiliza en el reintento de D3, así que el delegado se llama una vez por entrada (spec «El usuario se resuelve una vez por entrada»). Resolver antes de abrir la conexión evita retenerla mientras corre código del consumidor.
- El método privado conserva su nombre `GetSafeResolveduser` (ahora sí es seguro); renombrarlo sería una refactorización oportunista.

Alternativas rechazadas:
- *`Environment.UserName` como respaldo:* atribuiría la entrada a la cuenta del proceso (por ejemplo, la de un servicio) en lugar del usuario real. El desarrollador eligió `NULL` (2026-12-05).
- *Un texto fijo («desconocido»):* no se distingue de un usuario real con ese nombre; `NULL` ya significa «sin usuario» en la spec vigente.
- *Escribir el mensaje de la excepción en `Debug`:* el delegado es código del consumidor y su mensaje puede llevar datos personales o de identidad (`docs/sql-client-standards.md` §7). **SUPUESTO:** basta con el tipo para diagnosticar; el consumidor puede depurar su propio delegado.

### D2. El destino desaparecido se reconoce por el error 208

Se trata como «tabla desaparecida» una `SqlException` que contiene algún `SqlError` con `Number == 208` («Invalid object name»), y solo con `AutoCreateTable = true` en ese momento. Se decide por número, nunca por el texto (los mensajes están localizados; `docs/PITFALLS.md`, «SqlClient informa la cancelación como `SqlException`»).

- El `INSERT` solo nombra la tabla de registro, así que un 208 significa que falta esa tabla o su esquema.
- El 208 se produce al compilar la instrucción: el `INSERT` no llegó a ejecutarse, de modo que reintentarlo no puede duplicar la entrada.
- **Excepción conocida** (revisión adversarial, hallazgo 3): el 208 también puede venir de un trigger del consumidor sobre la tabla de registro que nombre un objeto inexistente. En ese caso el `INSERT` sí llegó a ejecutarse, pero la transacción se revierte, así que el reintento no duplica; cada escritura entra en la revalidación y el reintento sin ganar nada y la entrada se pierde. Se acepta sin cambiar el código.
- No entran: 4060 (la base no existe o no se puede abrir), errores de conexión, 207 (columna inexistente), 229/262 (permisos) ni 2760 (esquema inexistente al crear). Siguen el camino de hoy: `Debug` y entrada perdida.

Alternativas rechazadas:
- *Comprobar `OBJECT_ID` antes de cada escritura:* un viaje más por entrada en el caso normal.
- *Comprobación periódica con temporizador:* sigue perdiendo las entradas entre comprobaciones y añade un hilo de fondo a una biblioteca.
- *Revalidar ante cualquier `SqlException`:* con el servidor caído, cada escritura entraría en el candado global de validación y las esperas de conexión (15 s por omisión) se encadenarían entre todos los hilos que registran; además ocultaría errores reales.
- *Solo olvidar el destino:* los loggers ya creados no vuelven a validar; el desarrollador eligió recrear y reintentar (2026-12-05).

### D3. Revalidación en el registro y un único reintento

`SqlLogTableRegistry` gana una operación interna `Revalidate(connectionString, qualifiedTableName, validate)`: bajo `ValidationLock`, quita la clave del conjunto, ejecuta `validate` **sin** la doble comprobación y, si termina bien, vuelve a agregar la clave. Si `validate` lanza, la clave queda fuera y la excepción sube al llamador.

Flujo de `WriteLog`:

1. Calcula los valores (D1) e inserta (`InsertEntry`, que abre su propia conexión).
2. Si falla con 208 y `AutoCreateTable`: escribe en `Debug` «La tabla del registro SQL no existe; se vuelve a crear.», llama a `Revalidate(..., CreateTableIfMissing)` e inserta **una vez más** con los mismos valores (misma marca de tiempo).
3. Cualquier excepción del paso 1 (que no sea 208), de la revalidación o del reintento: `Debug` (mensaje actual) y la entrada se pierde. No hay un tercer intento.

Concurrencia:
- Varios hilos que reciben el 208 a la vez se serializan en `ValidationLock`. El primero crea la tabla; los demás ejecutan cada uno un `IF OBJECT_ID ...` que ya no crea nada (un viaje corto, solo en la ruta del error). Cada hilo reintenta su propia entrada: ni pérdidas ni duplicados (spec «Varios hilos escriben tras el borrado»).
- Quitar la clave antes de validar hace que una revalidación fallida no quede como hecha: el siguiente logger que se construya vuelve a comprobar en su constructor (spec «Una recuperación fallida no se recuerda»). Mientras otro hilo revalida, un `EnsureValidated` concurrente puede ver la clave ausente un instante y esperar el candado: es la misma espera que ya existe.
- Las escrituras que no fallan no tocan el registro ni sus candados.
- **Entre procesos** `ValidationLock` no protege, y `IF OBJECT_ID ... CREATE TABLE` no es atómico entre sesiones: en una prueba con dos sesiones simultáneas, la perdedora recibió 2714 en 36 de 40 intentos, con la tabla ya creada. Por eso `CreateTableIfMissing`, si el `CREATE` lanza `SqlException`, comprueba con una conexión propia si la tabla existe: si existe, la da por creada; si no, propaga el error (revisión adversarial, hallazgo 1). Vale también para la validación del constructor. Se decide por el estado resultante y no por el número de error, que además cubre un interbloqueo entre creadores. Rechazado: reintentar el `INSERT` aunque la revalidación lance (dejaría el destino sin recordar y añade un viaje cuando la tabla no se puede crear) y un `sp_getapplock` (más estado en el servidor para una ruta excepcional).

Alternativas rechazadas:
- *Usar `EnsureValidated` tras quitar la clave en dos pasos:* entre ambos, otro hilo podría volver a agregarla sin que la tabla exista; hacerlo todo bajo `ValidationLock` es atómico.
- *Contador de generación para que solo un hilo revalide:* ahorra unas consultas `OBJECT_ID` en una ruta excepcional a cambio de más estado; YAGNI.
- *Reintentar en bucle o con espera:* convierte un log en una operación de duración imprevisible.
- *Reutilizar la conexión del primer intento para el reintento:* sigue abierta tras un 208, pero la validación abre la suya y `InsertEntry` ya encapsula conexión y comando; el pool absorbe el costo.

### D4. Pruebas de integración opcionales

Como en `fix-sqllogger-sql-client` (design D4), las pruebas viven en `SqlLoggerIntegrationTests` y se activan con `KUTILS_IT_SQL_CONNECTION` (sin ella, `Inconclusive`); el desarrollador eligió no añadir costuras públicas (2026-12-05). `SqlLoggerIntegrationEnvironment` gana lo mínimo:

- `DropTable(schema, table)` y `CreateSchema(name)` (registra el esquema para borrarlo en `Dispose`, después de las tablas y antes de las bases, intentando todos los borrados como hoy);
- una forma de crear una tabla de registro sin la columna `ApplicationName` (spec «Otro error de escritura»).

Una prueba por escenario de la spec. La de concurrencia arranca los 20 hilos con una `Barrier` para que el borrado se observe a la vez (`docs/PITFALLS.md`: la contención debe ser real, no una ráfaga). Mutantes que cada prueba debe matar (se verifican en la tarea correspondiente):

| Mutante | Prueba que falla |
| :--- | :--- |
| Sin reintento tras recrear | «Tabla borrada después de validarla» (cero filas) |
| Sin `try/catch` en la resolución del usuario | «Delegado que lanza» |
| Fallo de resolución recordado | «Delegado que falla solo una vez» |
| Resolver el usuario de nuevo en el reintento | «El usuario se resuelve una vez por entrada» |
| `Revalidate` sin quitar la clave | «Una recuperación fallida no se recuerda» |
| Revalidar también con `AutoCreateTable = false` | «Creación automática desactivada y tabla borrada» |
| Sin tolerar el `CREATE` fallido | «Otra sesión crea la tabla a la vez» |
| Tolerarlo sin comprobar que la tabla existe | «Una recuperación fallida no se recuerda» |
| Sin usuario de respaldo (`Environment.UserName`) | Requisito vigente del usuario sin `ResolveUser` (`Log_WithoutResolveUser_StoresEnvironmentUserName`) |

La carrera entre procesos no se puede forzar con bloqueos (los que detienen el `CREATE` detienen también `OBJECT_ID`). La prueba la simula en una base reservada con un trigger DDL que deshace el `CREATE` del logger, ejecuta la misma instrucción y falla: el logger recibe un error y la tabla existe, que es lo que ve el perdedor.

Mutante que **no** detectan las pruebas: revalidar ante cualquier `SqlException`. Con 207 la tabla existe, la revalidación no hace nada y el reintento vuelve a fallar: el resultado observable es el mismo y solo cambia el coste. Queda cubierto por revisión de código y por el `<remarks>` del método.

### Reutilización (`docs/reuse-first.md`)

| Componente | Opción | Motivo |
| :--- | :--- | :--- |
| Registro de destinos | A: extender `SqlLogTableRegistry` (interno) | Ya guarda los destinos y serializa las validaciones |
| Creación de la tabla | A: `CreateTableIfMissing` existente | Idempotente; se reutiliza tal cual |
| Reintento | C: un solo reintento en `WriteLog` | Polly u otra biblioteca sería una dependencia nueva para `netstandard2.0` por una línea de lógica |
| Detección del 208 | C: método privado sobre `SqlException.Errors` | No hay helper equivalente en `Logger`, y `Logger` no puede depender de `Dal` (ciclo) |
| Entorno de integración | A: `SqlLoggerIntegrationEnvironment` existente | Se amplía con esquemas y borrado de tablas |

### Contratos, propiedad y hilos

- Sin miembros públicos nuevos. XML docs en español: `<remarks>` de `SqlLogger<T>` (usuario `NULL` si la resolución falla; recreación y un reintento ante una tabla desaparecida, solo con `AutoCreateTable`) y de `EnsureDatabaseCreated` (la validación se repite cuando una escritura informa que la tabla no existe). Se corrige además el `<remarks>` de `ResolveUser` en `SqlLoggerOptions` para decir que se llama una vez por entrada y que una excepción deja el usuario en `NULL`.
- `WriteLog` sigue creando y liberando conexión y comando por intento (`using`). El registro sigue siendo estático y seguro entre hilos.

## Risks / Trade-offs

- [Una tabla borrada a propósito reaparece] → es el comportamiento pedido; se documenta en la wiki y en las notas de la versión, con `AutoCreateTable = false` como forma de evitarlo.
- [Con el esquema borrado, cada escritura que recibe el 208 intenta recrear la tabla (tres viajes que fallan rápido) y pasa por el candado global] → solo mientras dure ese estado; el servidor responde enseguida, así que no hay esperas de conexión encadenadas. Se documenta en `<remarks>`.
- [Durante una revalidación, los constructores de loggers de **otros** destinos pendientes de validar esperan el candado global] → mismo compromiso aceptado en `fix-sqllogger-sql-client` (D3); la revalidación es corta porque el servidor respondió.
- [Una entrada guardada sin usuario puede pasar desapercibida en una auditoría] → el `NULL` ya existía para un delegado que devuelve `null`; el diagnóstico queda en `Debug` (que en `Release` no existe; ver hallazgo).
- [La CI no tiene `KUTILS_IT_SQL_CONNECTION`] → las pruebas nuevas quedan `Inconclusive` en la CI; el reporte del paso N+1 lo declara y se ejecutan contra el SQL Server local del desarrollador.

## Migration Plan

Sin migración de esquema ni de datos. Se publica con la siguiente versión de la suite (Q-06). Notas de la versión: entradas que antes se perdían (resolución de usuario que lanza, tabla borrada o ausente tras un arranque con el servidor caído) y que una tabla borrada se vuelve a crear con `AutoCreateTable = true`. Reversión: revertir el commit `fix(KUtilitiesCore.Logger)`.
