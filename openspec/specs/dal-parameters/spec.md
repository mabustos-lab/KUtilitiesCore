# dal-parameters Specification

## Purpose

Define cómo la colección de parámetros de `KUtilitiesCore.Dal` declara las cadenas sin tamaño explícito y cómo representa y lee el valor `NULL`, para que ningún valor se trunque ni falle en silencio al viajar a SQL Server.

## Requirements
### Requirement: Cadenas de entrada sin tamaño explícito
Un parámetro de texto Unicode (`DbType.String`) de dirección `Input` agregado sin tamaño (o con tamaño 0) DEBERÁ (SHALL) declararse con tamaño 4000 si su valor tiene 4000 caracteres o menos (o es nulo), y con tamaño -1 (`nvarchar(max)`) si tiene más. El valor NO DEBERÁ (MUST NOT) truncarse.

#### Scenario: Texto corto sin tamaño
- **WHEN** se agrega `Add<string>("nombre", "abc")`
- **THEN** el parámetro queda con `DbType.String` y `Size = 4000`, y su valor es `"abc"`

#### Scenario: Texto en el límite
- **WHEN** se agrega un parámetro de texto sin tamaño con un valor de exactamente 4000 caracteres
- **THEN** el parámetro queda con `Size = 4000`

#### Scenario: Texto largo sin tamaño
- **WHEN** se agrega un parámetro de texto sin tamaño con un valor de 4001 caracteres o más (por ejemplo, 10 000)
- **THEN** el parámetro queda con `Size = -1` y su valor conserva todos los caracteres

#### Scenario: Tamaño cero explícito
- **WHEN** se agrega `Add("p", texto, DbType.String, 0, 0, 0)` con un texto de 600 caracteres
- **THEN** el tamaño 0 se trata como no indicado y el parámetro queda con `Size = 4000`

#### Scenario: Texto largo persistido completo
- **WHEN** un comando ejecutado contra SQL Server recibe un parámetro de texto sin tamaño de 10 000 caracteres destinado a una columna `nvarchar(max)`
- **THEN** la columna guarda los 10 000 caracteres

### Requirement: Cadenas de salida sin tamaño explícito
Un parámetro de texto Unicode (`DbType.String`) de dirección `Output` o `InputOutput` agregado sin tamaño (o con tamaño 0) DEBERÁ (SHALL) declararse con tamaño -1 (`nvarchar(max)`), para que el valor devuelto por el servidor no se corte.

#### Scenario: Parámetro de salida de texto sin tamaño
- **WHEN** se agrega `Add<string>("resultado", ParameterDirection.Output)`
- **THEN** el parámetro queda con `Size = -1`

#### Scenario: Parámetro de entrada/salida de texto sin tamaño
- **WHEN** se agrega `Add<string>("dato", "abc", ParameterDirection.InputOutput)`
- **THEN** el parámetro queda con `Size = -1`

### Requirement: Tamaño explícito respetado
Un parámetro agregado con un tamaño distinto de 0 DEBERÁ (SHALL) conservar exactamente ese tamaño, en cualquier dirección y para cualquier tipo de datos.

#### Scenario: Tamaño explícito de texto
- **WHEN** se agrega `Add("codigo", "ABC", 10, 0, 0)` o `Add("codigo", "ABC", DbType.String, 10, 0, 0)`
- **THEN** el parámetro queda con `Size = 10`

#### Scenario: Tamaño máximo explícito
- **WHEN** se agrega un parámetro de texto con tamaño -1
- **THEN** el parámetro queda con `Size = -1`

#### Scenario: Tipos que no son texto
- **WHEN** se agrega `Add<int>("id", 5)` o `Add<DateTime>("fecha", fecha)`
- **THEN** la regla de tamaño de las cadenas no se aplica y el tamaño queda como lo deje el proveedor

### Requirement: Un valor nulo de entrada se envía como NULL
En las direcciones `Input` e `InputOutput`, todo valor nulo de C# DEBERÁ (SHALL) almacenarse en el parámetro como `DBNull.Value`, en todas las sobrecargas de `Add`, de modo que el servidor reciba `NULL` en lugar de un error de parámetro no suministrado.

#### Scenario: Cadena nula tipada
- **WHEN** se agrega `Add<string>("comentario", null)`
- **THEN** el valor del parámetro es `DBNull.Value`, su `DbType` es `String` y su tamaño es 4000

#### Scenario: Tipo de valor anulable sin valor
- **WHEN** se agrega `Add<int?>("idPadre", null)`
- **THEN** el valor del parámetro es `DBNull.Value` y su `DbType` es `Int32`

#### Scenario: Sobrecarga con DbType explícito
- **WHEN** se agrega `Add("fecha", null, DbType.DateTime2, 0, 0, 0)`
- **THEN** el valor del parámetro es `DBNull.Value` y su `DbType` es `DateTime2`

#### Scenario: Propiedad nula de un objeto
- **WHEN** se agrega `Add(persona, p => p.Apellido)` y `persona.Apellido` es nulo
- **THEN** el parámetro `Apellido` tiene valor `DBNull.Value`

#### Scenario: Parámetro de entrada sin valor inicial
- **WHEN** se agrega `Add<int>("id")` o `Add("id", DbType.Int32)` con la dirección por omisión (`Input`)
- **THEN** el valor del parámetro es `DBNull.Value`

#### Scenario: Parámetro de entrada/salida con valor nulo
- **WHEN** se agrega `Add<string>("dato", null, ParameterDirection.InputOutput)`
- **THEN** el valor del parámetro es `DBNull.Value` y `Size = -1`

#### Scenario: Parámetro de salida sin valor
- **WHEN** se agrega `Add<int>("total", ParameterDirection.Output)`
- **THEN** el valor del parámetro no se modifica (sigue nulo) porque el servidor no lo lee

#### Scenario: NULL persistido
- **WHEN** un comando ejecutado contra SQL Server inserta un parámetro `Add<string>("comentario", null)` en una columna que admite nulos
- **THEN** la columna guarda `NULL` y no se lanza excepción

### Requirement: Valor nulo sin tipo conocido
Agregar un valor nulo cuyo tipo estático es `object` (`Add<object>(nombre, null)`) NO DEBERÁ (MUST NOT) lanzar excepción: el parámetro DEBERÁ (SHALL) quedar con valor `DBNull.Value` y con el `DbType` por omisión del proveedor. Un valor no nulo de tipo estático `object` DEBERÁ (SHALL) seguir infiriendo el `DbType` de su tipo real.

#### Scenario: Objeto nulo
- **WHEN** se agrega `Add<object>("valor", null)`
- **THEN** no se lanza `NotSupportedException` y el valor del parámetro es `DBNull.Value`

#### Scenario: Objeto con valor
- **WHEN** se agrega `Add<object>("valor", 42)`
- **THEN** el parámetro queda con `DbType.Int32` y valor 42, como hoy

#### Scenario: Tipo no soportado con valor
- **WHEN** se agrega `Add<object>("valor", new Uri("http://x"))`
- **THEN** se lanza `NotSupportedException` con el mensaje «Tipo 'Uri' no soportado.», como hoy

#### Scenario: Diccionario de una especificación con valores nulos
- **WHEN** un repositorio de `Dal` convierte los parámetros de una especificación que contiene una entrada con valor nulo
- **THEN** la conversión no lanza excepción y el parámetro correspondiente tiene valor `DBNull.Value`

### Requirement: Lectura de un valor NULL
`GetParamValue<T>` DEBERÁ (SHALL) devolver el valor por omisión de `T` cuando el valor del parámetro es `DBNull.Value` o nulo, o cuando el parámetro no existe, en lugar de lanzar `InvalidCastException`. Con un valor de otro tipo incompatible, la excepción de conversión se conserva.

#### Scenario: Parámetro de salida devuelto como NULL
- **WHEN** un parámetro de salida tiene valor `DBNull.Value` y se llama a `GetParamValue<string>` o `GetParamValue<int?>`
- **THEN** se devuelve `null`

#### Scenario: Tipo de valor no anulable con NULL
- **WHEN** el valor del parámetro es `DBNull.Value` y se llama a `GetParamValue<int>`
- **THEN** se devuelve 0

#### Scenario: Valor presente
- **WHEN** el valor del parámetro es 7 (`int`) y se llama a `GetParamValue<int>`
- **THEN** se devuelve 7

#### Scenario: Parámetro inexistente
- **WHEN** se llama a `GetParamValue<string>` con un nombre que no está en la colección
- **THEN** se devuelve `null`, como hoy

#### Scenario: Nombre vacío
- **WHEN** se llama a `GetParamValue<string>` con un nombre nulo o vacío
- **THEN** se lanza `ArgumentNullException`, como hoy
