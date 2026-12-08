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
Con `AutoCreateTable = true`, la existencia de la tabla DEBERÁ (SHALL) comprobarse (y crearse si falta) una vez por destino distinto en el proceso, definido por cadena de conexión, esquema y tabla, sin importar el tipo de categoría del logger, y de nuevo solo cuando una escritura informe que la tabla no existe. Una comprobación que falla NO DEBERÁ (MUST NOT) recordarse como hecha.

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

### Requirement: Una escritura sobre una tabla desaparecida se recupera
Con `AutoCreateTable = true`, si una escritura falla porque la tabla de registro no existe, el logger DEBERÁ (SHALL) comprobar y crear la tabla otra vez y reintentar esa entrada una sola vez, sin duplicarla. Cualquier otro fallo de escritura, o la misma situación con `AutoCreateTable = false`, NO DEBERÁ (MUST NOT) crear ni modificar la tabla; la entrada se pierde sin propagar el error.

#### Scenario: Tabla borrada después de validarla
- **WHEN** un logger con `AutoCreateTable = true` ya escribió una entrada, la tabla se borra desde otra conexión y se registra una entrada nueva
- **THEN** la llamada termina sin excepción, la tabla existe otra vez y contiene exactamente una fila: la entrada nueva

#### Scenario: Otro logger del mismo destino tras la recuperación
- **WHEN** la tabla se recreó por una escritura de la categoría `A` y después escribe un logger de la categoría `B` con el mismo destino, creado antes del borrado
- **THEN** la entrada de `B` queda en la tabla recreada

#### Scenario: Destino no disponible al crear el logger
- **WHEN** se crea un logger cuya base aún no existe (la comprobación falla), después se crea la base sin la tabla y se registra una entrada con ese mismo logger
- **THEN** la tabla existe y contiene la entrada

#### Scenario: Varios hilos escriben tras el borrado
- **WHEN** la tabla validada se borra y 20 hilos registran una entrada cada uno a la vez, repartidos entre loggers de dos categorías con el mismo destino
- **THEN** ninguna llamada lanza, la tabla existe y contiene exactamente las 20 entradas, sin duplicados

#### Scenario: La tabla no se puede recrear
- **WHEN** la tabla y su esquema se borran y se registra una entrada; después se vuelve a crear el esquema y se registra otra
- **THEN** la primera llamada termina sin excepción y su entrada se pierde; la segunda recrea la tabla y queda guardada

#### Scenario: Una recuperación fallida no se recuerda
- **WHEN** la recreación de la tabla falla porque su esquema no existe, después se crea el esquema y se construye otro logger del mismo destino
- **THEN** la tabla existe en cuanto termina la construcción, sin haber registrado nada

#### Scenario: Creación automática desactivada y tabla borrada
- **WHEN** con `AutoCreateTable = false` la tabla existente se borra y se registra una entrada
- **THEN** la llamada termina sin excepción y la tabla no se crea

#### Scenario: Otro error de escritura
- **WHEN** con `AutoCreateTable = true` la tabla existe pero le falta la columna `ApplicationName` y se registra una entrada
- **THEN** la llamada termina sin excepción, la tabla conserva sus columnas y no tiene filas

#### Scenario: El usuario se resuelve una vez por entrada
- **WHEN** la tabla validada se borra y se registra una entrada con un `ResolveUser` que cuenta sus llamadas y devuelve `ana`
- **THEN** el delegado se llamó una vez y la fila guardada tiene `UserName` `ana`

### Requirement: Una creación simultánea de la tabla se da por buena
Si la creación de la tabla falla pero la tabla existe (otra sesión o proceso la creó a la vez), el logger DEBERÁ (SHALL) darla por creada y continuar.

#### Scenario: Otra sesión crea la tabla a la vez
- **WHEN** la tabla validada se borra, se registra una entrada y la creación del logger falla porque otra sesión creó la tabla entre la comprobación y la creación
- **THEN** la llamada termina sin excepción y la tabla contiene la entrada

### Requirement: Un fallo al resolver el usuario no pierde la entrada
Si la resolución del usuario lanza (el delegado `ResolveUser` o, sin delegado, el nombre del usuario del sistema), la entrada DEBERÁ (SHALL) registrarse con `UserName` `NULL` y la excepción NO DEBERÁ (MUST NOT) propagarse al llamador. Cada entrada DEBERÁ (SHALL) resolver el usuario de nuevo: un fallo no se recuerda.

#### Scenario: Delegado que lanza
- **WHEN** `ResolveUser` lanza `InvalidOperationException` y se registra una entrada con el mensaje `M`
- **THEN** la llamada termina sin excepción y la fila existe con `UserName` `NULL` y su `Message` contiene `M`

#### Scenario: Delegado que falla solo una vez
- **WHEN** `ResolveUser` lanza en la primera llamada y devuelve `ana` en la segunda, y se registran dos entradas
- **THEN** existen dos filas: la primera con `UserName` `NULL` y la segunda con `ana`
