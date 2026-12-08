## ADDED Requirements

### Requirement: Excepción de cancelación según el proveedor
Si el proveedor informa la cancelación durante la ejecución con una `DbException`, la `OperationCanceledException` DEBERÁ (SHALL) llevar el mensaje «Se canceló la ejecución del comando de base de datos.», el token recibido y esa `DbException` en `InnerException`. Si el proveedor lanza él mismo `OperationCanceledException`, DEBERÁ (SHALL) propagarse esa misma instancia, sin envolverla: su mensaje y su `CancellationToken` son los del proveedor y pueden no coincidir con el token recibido.

#### Scenario: SqlException sin error del servidor
- **WHEN** un proveedor simulado lanza durante la ejecución una `SqlException` cuyos errores tienen todos el número 0 y el token recibido ya está cancelado cuando el método la captura, en cualquiera de los cuatro métodos
- **THEN** se lanza `OperationCanceledException` con el mensaje «Se canceló la ejecución del comando de base de datos.», `CancellationToken == token` y esa `SqlException` como `InnerException`

#### Scenario: El proveedor lanza OperationCanceledException
- **WHEN** un proveedor simulado lanza durante la ejecución una `OperationCanceledException` propia con el token recibido ya cancelado, en cualquiera de los cuatro métodos
- **THEN** la tarea termina en estado `Canceled`, al esperarla se lanza esa misma instancia de `OperationCanceledException` y no se lanza `DataAccessException`

## MODIFIED Requirements

### Requirement: Cancelación durante la ejecución termina cancelada
Cuando el token recibido se cancela mientras el servidor ejecuta el comando, `ExecuteNonQueryAsync`, `ScalarAsync`, `ExecuteReaderAsync` y `FillDataSetAsync` de `DaoContext` DEBERÁN (SHALL) terminar con la tarea en estado `Canceled` y lanzar `OperationCanceledException`, sin devolver resultado ni lanzar `DataAccessException`. El mensaje y la `InnerException` dependen de cómo informe el proveedor la cancelación (requisito «Excepción de cancelación según el proveedor»).

#### Scenario: Comando sin resultados cancelado
- **WHEN** se llama a `ExecuteNonQueryAsync("WAITFOR DELAY '00:00:30'", cancellationToken: token)` y `token` se cancela a los 200 ms
- **THEN** la tarea termina en estado `Canceled` antes de 30 s, al esperarla se lanza `OperationCanceledException`; si el proveedor informó la cancelación con una `DbException`, la excepción lleva `CancellationToken == token`, el mensaje «Se canceló la ejecución del comando de base de datos.» y esa `DbException` en `InnerException`

#### Scenario: Consulta escalar cancelada
- **WHEN** se llama a `ScalarAsync<int>("WAITFOR DELAY '00:00:30'; SELECT 1", cancellationToken: token)` y `token` se cancela durante la espera
- **THEN** se lanza `OperationCanceledException` (con `CancellationToken == token` si el proveedor informó con una `DbException`) y no se devuelve ningún valor

#### Scenario: Lector cancelado antes del primer resultado
- **WHEN** se llama a `ExecuteReaderAsync` con `"WAITFOR DELAY '00:00:30'; SELECT 1"` y el token se cancela durante la espera
- **THEN** se lanza `OperationCanceledException` (con `CancellationToken == token` si el proveedor informó con una `DbException`) y no se devuelve ningún `IReaderResultSet`

#### Scenario: Llenado de DataSet cancelado
- **WHEN** se llama a `FillDataSetAsync` con `"WAITFOR DELAY '00:00:30'; SELECT 1 AS Uno"`, un `DataSet` vacío y la tabla `"T"`, y el token se cancela durante la espera
- **THEN** se lanza `OperationCanceledException` (con `CancellationToken == token` si el proveedor informó con una `DbException`) y el `DataSet` sigue sin tablas

#### Scenario: Excepción de un proveedor distinto de SqlClient
- **WHEN** el proveedor del contexto lanza una `DbException` que no es `SqlException` y el token recibido ya está cancelado cuando el método la captura
- **THEN** se lanza `OperationCanceledException` con `CancellationToken == token` y esa `DbException` como `InnerException`

### Requirement: La cancelación no se registra como error
Una cancelación durante la ejecución NO DEBERÁ (MUST NOT) escribirse en el `ILogger` del contexto con nivel `Error`; DEBERÁ (SHALL) registrarse con nivel `Debug` y el texto SQL, sin valores de parámetros, tanto si el proveedor la informa con una `DbException` como si lanza `OperationCanceledException`. Un error del servidor DEBERÁ (SHALL) seguir registrándose con nivel `Error`, como hoy.

#### Scenario: Registro de una cancelación
- **WHEN** un método asíncrono termina con `OperationCanceledException` por una cancelación durante la ejecución y el contexto tiene un `ILogger<DaoContext>`
- **THEN** el logger recibe una entrada de nivel `Debug` con el texto SQL y ninguna de nivel `Error`

#### Scenario: Registro de una OperationCanceledException del proveedor
- **WHEN** el proveedor lanza `OperationCanceledException` durante la ejecución con el token recibido ya cancelado y el contexto tiene un `ILogger<DaoContext>`
- **THEN** el logger recibe una entrada de nivel `Debug` con el texto SQL y ninguna de nivel `Error`

#### Scenario: Registro con el token ya cancelado al empezar
- **WHEN** se llama a un método asíncrono con un token ya cancelado, el proveedor lanza `OperationCanceledException` sin enviar el comando y el contexto tiene un `ILogger<DaoContext>`
- **THEN** el logger recibe una entrada de nivel `Debug` de cancelación con el texto SQL y ninguna de nivel `Error`

#### Scenario: Cancelación ajena al token recibido
- **WHEN** el proveedor lanza `OperationCanceledException` sin que el token recibido esté cancelado
- **THEN** se propaga esa misma instancia y no se registra como cancelación

#### Scenario: Registro de un error del servidor
- **WHEN** un método asíncrono termina con `DataAccessException` por un error del servidor
- **THEN** el logger recibe una entrada de nivel `Error` con la excepción, como hoy
