# sql-logger Specification

## Purpose

Define el contrato del proveedor de logging a SQL Server de `KUtilitiesCore.Logger` (`SqlLogger`): qué se escribe y con qué tipos, cómo se tratan los nulos y los textos largos, cómo se protegen los nombres de esquema y tabla, y cuándo se valida o crea la tabla destino.

## Requirements

### Requirement: Valores escritos con el tipo de su columna
Cada entrada DEBERÁ (SHALL) enviarse con parámetros declarados con el tipo y tamaño de la columna que crea el logger: `Timestamp` `datetime2(7)`, `EventId` `int`, `LogLevel` `nvarchar(50)`, `Category` y `UserName` `nvarchar(255)`, `ApplicationName` `nvarchar(100)`, `Message` y `Exception` `nvarchar(max)`. La marca de tiempo NO DEBERÁ (MUST NOT) perder precisión por debajo del milisegundo.

#### Scenario: Marca de tiempo con precisión completa
- **WHEN** se registran tres entradas seguidas
- **THEN** cada `Timestamp` guardado está entre las horas locales tomadas antes y después de registrar, y al menos uno no es un valor redondeado a `datetime` (pasos de 1/300 s: dentro de cada 10 ms, `.0000000`, `.0033333` o `.0066667`) y al menos uno tiene fracción por debajo del milisegundo

#### Scenario: Identificador de evento
- **WHEN** se registra una entrada con un `EventId` distinto de cero
- **THEN** la columna `EventId` guarda ese número

#### Scenario: Columnas de la tabla creada
- **WHEN** el logger crea la tabla
- **THEN** sus columnas tienen los nombres, tipos, tamaños y nulabilidad declarados: `Id` `int` y `Timestamp` `datetime2(7)`, `LogLevel` `nvarchar(50)`, `Category` `nvarchar(255)` obligatorias; `EventId` `int`, `UserName` `nvarchar(255)`, `Message` y `Exception` `nvarchar(max)`, `ApplicationName` `nvarchar(100)` opcionales

#### Scenario: Mensaje largo
- **WHEN** se registra un mensaje de 10 000 caracteres
- **THEN** la columna `Message` guarda los 10 000 caracteres

#### Scenario: Excepción
- **WHEN** se registra una entrada con una excepción
- **THEN** la columna `Exception` guarda el reporte de la excepción completo

### Requirement: Los valores nulos se guardan como NULL
Un valor nulo en `Message`, `Exception` o `UserName` (por ejemplo, cuando `ResolveUser` devuelve `null`) DEBERÁ (SHALL) guardarse como `NULL`, y la entrada DEBERÁ (SHALL) registrarse.

#### Scenario: Usuario nulo
- **WHEN** `SqlLoggerOptions.ResolveUser` devuelve `null` y se registra una entrada
- **THEN** la fila existe y su `UserName` es `NULL`

#### Scenario: Sin excepción
- **WHEN** se registra una entrada sin excepción
- **THEN** la fila existe y su `Exception` es `NULL`

### Requirement: Textos más largos que su columna se recortan
Un valor de `LogLevel`, `Category`, `UserName` o `ApplicationName` más largo que su columna DEBERÁ (SHALL) recortarse al tamaño de la columna, y la entrada DEBERÁ (SHALL) registrarse en lugar de perderse.

#### Scenario: Nombre de aplicación largo
- **WHEN** `ApplicationName` tiene 150 caracteres y se registra una entrada
- **THEN** la fila existe y su `ApplicationName` son los primeros 100 caracteres

#### Scenario: Usuario largo
- **WHEN** `ResolveUser` devuelve 300 caracteres y se registra una entrada
- **THEN** la fila existe y su `UserName` son los primeros 255 caracteres

### Requirement: Nombres de esquema y tabla seguros
`SchemaName` y `TableName` DEBERÁN (SHALL) tratarse siempre como identificadores delimitados, de modo que cualquier carácter (incluidos `]`, `'` y espacios) forme parte del nombre y nunca del texto SQL. Ningún valor de configuración DEBERÁ (MUST NOT) poder ejecutar SQL adicional.

#### Scenario: Tabla con corchete de cierre y apóstrofo
- **WHEN** `TableName` es `Log]It'<guid>` con `AutoCreateTable = true` y se registra una entrada
- **THEN** existe la tabla de nombre exacto `Log]It'<guid>` en el esquema configurado y contiene la entrada

#### Scenario: Intento de inyección en el nombre
- **WHEN** `TableName` es `X<guid>]; DROP TABLE [dbo].[Centinela<guid>]; --` con `AutoCreateTable = true` y se registra una entrada
- **THEN** la tabla centinela sigue existiendo y, si se creó, la tabla del logger tiene exactamente ese nombre

#### Scenario: Nombres simples
- **WHEN** se usan los valores por omisión (`dbo`, `ApplicationLogs`) o cualquier nombre sin caracteres especiales
- **THEN** la tabla y las escrituras son las de hoy

### Requirement: La tabla se valida una vez por destino
Con `AutoCreateTable = true`, la existencia de la tabla DEBERÁ (SHALL) comprobarse (y crearse si falta) una vez por destino distinto en el proceso, definido por cadena de conexión, esquema y tabla, sin importar el tipo de categoría del logger. Una comprobación que falla NO DEBERÁ (MUST NOT) recordarse como hecha.

#### Scenario: Misma categoría, otra tabla
- **WHEN** se crea un logger de la categoría `A` con la tabla `T1` y después otro de la misma categoría `A` con la tabla `T2`
- **THEN** existen `T1` y `T2`, y una entrada registrada por el segundo logger queda en `T2`

#### Scenario: Otra categoría, mismo destino
- **WHEN** se crean loggers de las categorías `A` y `B` con el mismo destino
- **THEN** ambos escriben en la misma tabla

#### Scenario: Misma categoría y tabla, otra cadena de conexión
- **WHEN** se crea un logger de la categoría `A` con la tabla `T` y después otro con la misma categoría y tabla pero con la cadena de conexión de otra base
- **THEN** `T` existe también en la otra base y la entrada del segundo logger queda en ella

#### Scenario: Destino que falla y luego responde
- **WHEN** la comprobación de un destino falla (por ejemplo, la base no existe o no se puede conectar) y más tarde se crea otro logger con ese destino ya disponible
- **THEN** el segundo logger vuelve a comprobar y crea la tabla

#### Scenario: Creación automática desactivada
- **WHEN** `AutoCreateTable = false`
- **THEN** el logger no comprueba ni crea la tabla al construirse, como hoy

### Requirement: Los errores de escritura no se propagan
Un error al validar la tabla o al escribir una entrada NO DEBERÁ (MUST NOT) lanzarse al llamador. DEBERÁ (SHALL) escribirse en la salida de depuración con un mensaje en español que no incluya la cadena de conexión.

#### Scenario: Servidor inaccesible
- **WHEN** la cadena de conexión apunta a un servidor o una base inexistente y se registra una entrada
- **THEN** la llamada de registro termina sin excepción
