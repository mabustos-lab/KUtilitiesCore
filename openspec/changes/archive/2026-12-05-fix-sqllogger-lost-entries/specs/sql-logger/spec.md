# Spec Delta: sql-logger

## MODIFIED Requirements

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

## ADDED Requirements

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
