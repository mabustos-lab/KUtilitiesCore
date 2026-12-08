# dal-context-extensions Specification

## Purpose

Define el contrato de las extensiones asíncronas de `KUtilitiesCore.Dal` que consultan el servidor o configuran la sesión (`GetPublishedServerNameAsync`, `GetServerDateTimeAsync`, `SetSessionContextAsync`): cancelación de punta a punta y valores nulos en el contexto de sesión.

## Requirements

### Requirement: El token de cancelación llega a la ejecución
Las extensiones `GetPublishedServerNameAsync`, `GetServerDateTimeAsync` y `SetSessionContextAsync` DEBERÁN (SHALL) pasar el `CancellationToken` recibido tanto a la apertura de la conexión (si está cerrada) como a la ejecución del comando, de modo que cancelar el token detenga también la consulta ya enviada. Al cancelar durante la ejecución, la tarea termina con `OperationCanceledException`, según el contrato de `dal-async-cancellation`.

#### Scenario: Token pasado a la consulta del nombre publicado
- **WHEN** se llama a `GetPublishedServerNameAsync(token)` sobre un contexto con la conexión abierta
- **THEN** la consulta escalar del contexto se ejecuta con ese mismo `token`

#### Scenario: Token pasado a la consulta de la fecha del servidor
- **WHEN** se llama a `GetServerDateTimeAsync(token)` sobre un contexto con la conexión abierta
- **THEN** la consulta escalar del contexto se ejecuta con ese mismo `token`

#### Scenario: Token pasado al contexto de sesión
- **WHEN** se llama a `SetSessionContextAsync(par, token)` sobre un contexto con la conexión abierta
- **THEN** el comando `sp_set_session_context` se ejecuta con ese mismo `token`

#### Scenario: Token pasado a la apertura
- **WHEN** se llama a cualquiera de las tres extensiones con la conexión cerrada
- **THEN** la conexión se abre con ese mismo `token` antes de ejecutar el comando

#### Scenario: Token ya cancelado
- **WHEN** se llama a cualquiera de las tres extensiones con un token ya cancelado
- **THEN** la tarea termina cancelada con `OperationCanceledException` (o la excepción de cancelación del proveedor) y no se devuelve ningún resultado

#### Scenario: Cancelación durante la ejecución
- **WHEN** el token se cancela mientras el servidor ejecuta el comando de cualquiera de las tres extensiones sobre un `DaoContext`
- **THEN** el comando se detiene, la tarea termina en estado `Canceled` con `OperationCanceledException`, no se devuelve resultado y no se lanza `DataAccessException`; si el proveedor informó con una `DbException` (como SqlClient), su `CancellationToken` es el token recibido, y si lanzó su propia `OperationCanceledException`, el token es el del proveedor

#### Scenario: Sin token
- **WHEN** se llama a cualquiera de las tres extensiones sin token (valor por omisión)
- **THEN** el comportamiento y el resultado son los de hoy

### Requirement: Contexto de sesión con valor nulo
`SetSessionContextAsync` DEBERÁ (SHALL) aceptar un par cuyo valor es nulo y enviarlo como `NULL` a `sp_set_session_context`, sin lanzar `NotSupportedException`.

#### Scenario: Valor nulo
- **WHEN** se llama a `SetSessionContextAsync(new KeyValuePair<string, object>("Usuario", null))`
- **THEN** el comando se ejecuta con el parámetro `@value` igual a `DBNull.Value` y no se lanza excepción

#### Scenario: Valor de texto
- **WHEN** se llama a `SetSessionContextAsync(new KeyValuePair<string, object>("Usuario", "jPerez"))`
- **THEN** el comando se ejecuta con `@key = "Usuario"` y `@value = "jPerez"`, como hoy
