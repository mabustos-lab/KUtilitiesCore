# sql-client-standards.md — Estándar de código cliente de SQL Server

> **Uso (agente):** léelo antes de crear o modificar código que hable con SQL Server: `KUtilitiesCore.Dal`, el proveedor SQL de `KUtilitiesCore.Logger` (`SqlLogger`) y `KUtilitiesCore.DataAccess.EfCore`. Actualízalo solo por decisión del desarrollador.
> **Origen (2026-12-03, `Q-01`, tarea `P-14`):** sacado de lo que `Dal` y `Logger` ya hacen. Se aplica al código **nuevo o modificado**; no obliga a refactorizar lo existente. Las desviaciones del código actual se listan en §9 y se corrigen solo en changes aprobados.
> **Relación:** los contratos de comportamiento vigentes (`docs/adr/ARCHITECTURE.md` §4.1-4.3 y §4.7) prevalecen sobre esta guía; aquí no se repiten, se enlazan.

## 1. Parámetros y SQL dinámico

1. **Todo valor viaja como parámetro.** Nunca concatenes ni interpoles valores en el texto SQL. En `Dal`, usa `IDaoParameterCollection` (`context.CreateParameterCollection()`).
2. **Tipo explícito.** Prefiere `Add<TType>(nombre, valor)`, que infiere el `DbType` de una tabla cerrada de tipos (un tipo fuera de la tabla lanza `NotSupportedException`), o `Add(nombre, valor, DbType, size, scale, precision)`. En código nuevo no uses `AddWithValue`.
3. **Cadenas con tamaño.** La colección declara una cadena (`DbType.String`) sin tamaño, o con tamaño 0, así: de entrada, 4000 si el texto tiene hasta 4000 caracteres y `-1` (`nvarchar(max)`) si tiene más; de salida o de entrada/salida, `-1`. Un tamaño explícito se respeta: indícalo cuando conozcas el de la columna. El tamaño se fija en `Add`: no cambies `Value` después por un texto más largo, porque SqlClient lo trunca en silencio.
4. **`NULL`.** En las direcciones `Input` e `InputOutput`, la colección envía un `null` como `NULL` (`DBNull.Value` solo se admite en la sobrecarga con `DbType`: con las genéricas, incluida `SetSessionContextAsync`, lanza `NotSupportedException`) y `GetParamValue<T>` devuelve `default` ante `NULL`. Con `DbParameter` creados fuera de la colección, pasa `DBNull.Value`.
5. **Identificadores fuera de la entrada del usuario.** Tablas, esquemas y columnas no se pueden parametrizar: solo pueden venir del código o de la configuración del consumidor, siempre entre corchetes y con `]` duplicado (o `QUOTENAME` en el servidor).
6. **Procedimientos almacenados** con `CommandType.StoredProcedure`, el nombre como texto y los argumentos como parámetros; un `EXEC` en texto solo con parámetros (como `SetSessionContextAsync`).

## 2. Ciclo de vida de la conexión

- **Una conexión lógica por `DaoContext`.** Se crea y abre en el primer uso (`Lazy`) y vive hasta `Dispose`. Crea el contexto por unidad de trabajo y libéralo con `using`; el pool de ADO.NET reutiliza la conexión física.
- **Sin uso concurrente.** Un `DaoContext` no se comparte entre hilos ni operaciones simultáneas (una sola conexión). Para trabajo paralelo, un contexto por tarea.
- **Inicialización de sesión** solo en los hooks `OnConnectionOpened`/`OnConnectionOpenedAsync` (por ejemplo, `SetSessionContextAsync` para RLS o auditoría). Si un hook falla, el contexto queda inutilizable y hay que crear otro (`ARCHITECTURE.md` §4.2).
- **Componentes sin contexto** (como `SqlLogger`): `using` de una `SqlConnection` corta por operación; el pool absorbe el costo. `SqlLogger` valida (y crea si falta) su tabla una vez por destino —cadena de conexión, esquema y tabla— en el proceso, y otra vez cuando una escritura informa que la tabla no existe (error 208, solo con `AutoCreateTable`), con un único reintento; un fallo no se recuerda.
- **Tiempos de espera.** El de conexión va en la cadena (`ConnectionBuilderBase.ConnectionTimeout`, 30 s); el de comando, en `DaoContext.ConnectionTimeout` (30 s, a pesar del nombre; §9); el de carga masiva, en `BulkOperationsConfig.BulkCopyTimeout` (600 s).
- **Comandos.** `DaoContext` mantiene un pool interno de hasta 20 `DbCommand` que limpia al devolverlos: no guardes un comando más allá de la operación ni cambies su conexión.

## 3. Transacciones

- **Solo explícitas.** El Unit of Work de `Dal` nunca abre transacciones implícitas: `DaoUnitOfWork.BeginTransaction()` (por omisión `ReadCommitted`), `ITransaction` en cada operación y `SaveChanges` para confirmar (`ARCHITECTURE.md` §4.3).
- **`using` siempre.** Liberar una `ITransaction` sin `Commit` la revierte.
- **Aislamiento explícito en código nuevo.** `IDaoContext.BeginTransaction()` usa por omisión `Snapshot`, que exige `ALLOW_SNAPSHOT_ISOLATION ON` en la base del consumidor; el UoW usa `ReadCommitted`. Indica el nivel en la llamada para no depender del valor por omisión.
- **Misma conexión.** Una transacción de otra conexión se rechaza antes de ejecutar; no la reutilices entre contextos.
- **Sin `TransactionScope`** ni transacciones distribuidas: el código actual solo usa `DbTransaction`; introducirlas requiere ADR.

## 4. Errores

- **Envuelve los fallos del proveedor.** Captura `DbException` (no `Exception`) en la frontera de ejecución, regístrala con `LogError(ex, ...)` y lanza `DataAccessException(mensaje en español, sql, providerName, ex)` conservando la excepción interna.
- **No envuelvas** los errores de uso del llamador (`ArgumentException`, `ObjectDisposedException`), que se lanzan antes de tocar la base, ni la cancelación (`OperationCanceledException`).
- **Cancelación durante la ejecución.** SqlClient la informa como `SqlException`: trátala como cancelación (`OperationCanceledException` con el token y la excepción del proveedor como interna) solo si el token está cancelado **y** la excepción no trae un error del servidor (número distinto de 0 y severidad 11 o mayor). Decide por número y severidad, nunca por el mensaje, y regístrala en `Debug` (`ARCHITECTURE.md` §4.7).
- **Nunca te tragues un error**, salvo en un destino de logging: `SqlLogger` no lanza y escribe el fallo en `Debug`, porque registrar no debe romper la aplicación.
- **Mensajes del servidor** (`PRINT`, `RAISERROR` de severidad baja): llegan por `SqlConnectionLogger`/`EnableSqlLogging`, con el error 5701 («Changed database context») ignorado.
- Para conflictos de concurrencia existe `ConcurrencyException`; no crees otra excepción para el mismo caso.

## 5. Carga masiva

- Usa `BulkOperationsService` con `BulkOperationsConfig` (`BatchSize` 1000 y `BulkCopyTimeout` 600 por omisión). Solo funciona con `SqlConnection`; con otro proveedor lanza `InvalidOperationException`.
- **Sin transacción externa**, el servicio crea una transacción local `ReadCommitted` propia: la confirma si la carga termina bien, la revierte si falla y la libera siempre. Esa transacción cubre **toda** la carga: `BatchSize` no limita el log ni la duración de los bloqueos (con `TableLock`, la tabla queda bloqueada hasta el final), y la sesión queda en `READ COMMITTED`, que el pool no restablece.
- **Pasa una transacción externa** para confirmar la carga junto con otras operaciones (o con otro nivel de aislamiento): el servicio no la confirma, revierte ni libera, tampoco si la carga falla; hazlo tú.
- Declara `ColumnMappings` cuando los nombres no coinciden; sin mapeos se emparejan por nombre de columna o propiedad. De `Options` solo se respetan `TableLock` y `KeepIdentity`.
- Para grandes volúmenes, transmite con `IDataReader` u `ObjectDataReader<T>` (`BulkInsert`) en lugar de materializar un `DataTable`.

## 6. Asincronía

- Toda operación pública de E/S tiene variante `...Async` con `CancellationToken cancellationToken = default` como último parámetro, y el token llega hasta el método de ADO.NET.
- En código de biblioteca, `ConfigureAwait(false)` en cada `await`.
- Sin sync-over-async nuevo. Los dos casos existentes están documentados (hook asíncrono de apertura, `SaveChangesAsync`; `ARCHITECTURE.md` §4.2-4.3).
- `ExecuteReader(Async)` materializa todos los result sets en memoria: para volúmenes grandes, pagina en SQL.
- `Logger` (`netstandard2.0`) escribe de forma síncrona.

## 7. Qué no se registra

- **Nunca:** cadenas de conexión, contraseñas, tokens ni **valores de parámetros** (pueden contener datos personales). El código actual registra el texto SQL (en `Debug` y en `Error`) y el proveedor; `DataAccessException.Sql` lleva el texto, no los valores.
- Las credenciales del constructor de conexión solo se persisten cifradas (`SecureConnectionBuilder` con `IEncryptionService`). La clave AES por omisión es solo ofuscación: inyecta un servicio con clave propia o DPAPI (Windows).
- Los mensajes del servidor se truncan a `SqlLoggingOptions.MaxMessageLength` (4000).
- Mensajes de log y de excepción en español (`docs/base-standards.md` §3).

## 8. Pruebas

- `Dal`: MSTest + Moq con `DbDataReader` simulado (`CallBase = true`, `Read()`/`NextResult()` finitos) y un `SecureConnectionBuilder` real con `localhost` (`docs/PITFALLS.md`).
- **Nunca** sustituyas SQL Server por SQLite ni por proveedores en memoria para probar comportamiento de `Dal` (`AGENTS.md` §6). Las pruebas contra SQL Server real son la propuesta `P-06`.
- Cada regla de §1-§6 que toque un change lleva su prueba: parámetros (tipo, tamaño, `NULL`), rutas de error envueltas, cancelación y reversión al liberar sin `Commit`.

## 9. Brechas conocidas del código actual

No se corrigen con este estándar; cada una necesita aprobación y su propio change.

| Brecha | Dónde | Seguimiento |
| :--- | :--- | :--- |
| `DaoContext.ConnectionTimeout` fija el tiempo de espera del **comando**, no el de conexión | `DaoContext` | Documentado aquí |
| `ReadCommitted` en el UoW frente a `Snapshot` en `IDaoContext.BeginTransaction` | `DaoUnitOfWork`, `DaoContext` | Contrato vigente (§4.3) |
| Nulabilidad de `translate` en `ExecuteReader` | `DaoContext` | `P-15` |
| `TrustServerCertificate = true` y clave AES compilada por omisión | `ConnectionBuilderBase.Reset`, `SecureConnectionBuilder` | Configuración del consumidor |
| `SaveChangesAsync` sin `CancellationToken` ni `ConfigureAwait(false)` | `EfUnitOfWork` | Cambio de contrato de `DataAccess` |

## 10. Lista de comprobación

- [ ] ¿Todos los valores van como parámetros con tipo, y las cadenas largas con tamaño?
- [ ] ¿`NULL` enviado por la colección (o `DBNull.Value` fuera de ella) y los identificadores fuera de la entrada del usuario?
- [ ] ¿Contexto liberado con `using` y sin uso concurrente?
- [ ] ¿Transacción explícita, con nivel de aislamiento indicado, `using` y `Commit`?
- [ ] ¿`DbException` envuelta en `DataAccessException`, sin tragarse errores?
- [ ] ¿Variante asíncrona con `CancellationToken` propagado y `ConfigureAwait(false)`?
- [ ] ¿Nada de credenciales ni valores de parámetros en logs o excepciones?
- [ ] ¿Pruebas sin SQLite ni proveedores en memoria?
