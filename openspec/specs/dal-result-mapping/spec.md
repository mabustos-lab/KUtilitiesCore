# dal-result-mapping Specification

## Purpose

Define cómo `DataReaderConverter.WithResult<T>()` de `KUtilitiesCore.Dal` asocia las columnas de un resultado con las propiedades del modelo, cuándo falla el mapeo estricto y cómo influyen los atributos de mapeo, con las mismas reglas que `IDataReader.Translate<T>()`.

## Requirements

### Requirement: Resolución de columnas
El mapeo por reflexión de `WithResult<T>()` DEBERÁ (SHALL) asociar cada propiedad mapeable con una columna del resultado con las mismas reglas que `Translate<T>()`: primero por nombre sin distinguir mayúsculas; si no hay, por el nombre de la propiedad sin los prefijos de `SetColumnPrefixesToRemove`; y, por último, comparando los nombres sin guiones bajos ni espacios.

#### Scenario: Columnas en minúsculas
- **WHEN** el resultado tiene las columnas `id` y `name` y el modelo las propiedades `Id` y `Name`
- **THEN** ambas propiedades se llenan con los valores de esas columnas

#### Scenario: Columna en snake_case
- **WHEN** el resultado tiene la columna `user_name` y el modelo la propiedad `UserName`
- **THEN** la propiedad se llena con el valor de `user_name`

#### Scenario: Prefijo de la propiedad
- **WHEN** se configura `SetColumnPrefixesToRemove("Usr")`, el modelo tiene `UsrName` y el resultado la columna `Name`
- **THEN** la propiedad `UsrName` se llena con el valor de `Name`

#### Scenario: Propiedad sin columna sin mapeo estricto
- **WHEN** el modelo tiene una propiedad sin columna en el resultado y el mapeo estricto está desactivado
- **THEN** no se lanza excepción, esa propiedad conserva su valor inicial y las demás se llenan

### Requirement: Mapeo estricto
Con `SetStrictMapping(true)`, `WithResult<T>()` DEBERÁ (SHALL) fallar si alguna propiedad mapeable del modelo sin `OptionalMappingAttribute` no tiene columna en el resultado.

#### Scenario: Propiedad requerida sin columna
- **WHEN** el modelo tiene la propiedad `Email` sin columna en el resultado y se llama a `BuildReaderResultSet` con mapeo estricto
- **THEN** se lanza `DataException` («Ocurrió un error al traducir los datos del IDataReader.») cuya excepción interna es `InvalidOperationException` con el mensaje «Mapeo estricto fallido: las propiedades Email de {Tipo} no tienen columna en el resultado.»

#### Scenario: Todas las propiedades con columna
- **WHEN** todas las propiedades tienen columna, aunque difiera en mayúsculas, guiones bajos o prefijo
- **THEN** no se lanza excepción y el resultado se mapea completo

### Requirement: Atributos de mapeo
`WithResult<T>()` DEBERÁ (SHALL) respetar `OptionalMappingAttribute` e `IgnoreMappingAttribute` como `Translate<T>()`: una propiedad opcional puede faltar con mapeo estricto; una propiedad ignorada no se exige ni se asigna.

#### Scenario: Propiedad opcional sin columna
- **WHEN** la propiedad sin columna tiene `OptionalMappingAttribute` y el mapeo estricto está activado
- **THEN** no se lanza excepción, la propiedad conserva su valor inicial y las demás se llenan

#### Scenario: Propiedad ignorada
- **WHEN** una propiedad tiene `IgnoreMappingAttribute`, exista o no su columna, y el mapeo estricto está activado
- **THEN** no se lanza excepción y la propiedad conserva su valor inicial

### Requirement: Propiedades mapeables
`WithResult<T>()` y `Translate<T>()` DEBERÁN (SHALL) mapear solo las propiedades públicas de instancia, sin índice, sin `IgnoreMappingAttribute` y escribibles desde el tipo del modelo (`PropertyInfo.CanWrite`: `set` público, `private` o `init`). Las de solo lectura, las estáticas y los indexadores NO DEBERÁN (MUST NOT) asignarse ni exigirse con mapeo estricto.

#### Scenario: Propiedad con set privado
- **WHEN** el modelo declara `public string Name { get; private set; }` y el resultado tiene la columna `Name`
- **THEN** por las dos rutas la propiedad se llena con el valor de esa columna

#### Scenario: Propiedad init
- **WHEN** el modelo declara `public string Name { get; init; }` y el resultado tiene la columna `Name`
- **THEN** por las dos rutas la propiedad se llena con el valor de esa columna

#### Scenario: Propiedad con set privado sin columna y mapeo estricto
- **WHEN** el modelo declara `public string Email { get; private set; }` sin `OptionalMappingAttribute`, el resultado no tiene la columna `Email` y el mapeo estricto está activado
- **THEN** `BuildReaderResultSet` lanza `DataException` cuya excepción interna es `InvalidOperationException` con el mensaje «Mapeo estricto fallido: las propiedades Email de {Tipo} no tienen columna en el resultado.», y `Translate<T>()` lanza `InvalidOperationException` al enumerar

#### Scenario: Propiedad de solo lectura
- **WHEN** el modelo declara `public string Display => ...` o `public string Display { get; }`, el resultado no tiene la columna `Display` y el mapeo estricto está activado
- **THEN** por las dos rutas no se lanza excepción y las demás propiedades se llenan

#### Scenario: Propiedades estáticas e indexadores
- **WHEN** el modelo tiene una propiedad estática escribible y un indexador `this[int]`, sin columnas para ellos, y el mapeo estricto está activado
- **THEN** por las dos rutas no se lanza excepción y la propiedad estática conserva su valor

#### Scenario: Set privado declarado en la clase base
- **WHEN** el modelo hereda `public string Code { get; private set; }` de su clase base y el resultado tiene la columna `Code`
- **THEN** por las dos rutas la propiedad no se asigna y, con mapeo estricto y sin la columna, tampoco se exige

#### Scenario: Override que solo declara get
- **WHEN** el modelo sobrescribe con solo `get` una propiedad `virtual` cuya clase base declara `set` público, el resultado no tiene su columna y el mapeo estricto está activado
- **THEN** por las dos rutas no se asigna ni se exige

#### Scenario: Set protegido declarado en la clase base
- **WHEN** el modelo hereda `public string Code { get; protected set; }` y el resultado tiene la columna `Code`
- **THEN** por las dos rutas la propiedad se llena con el valor de esa columna

### Requirement: Prefijos nulos o vacíos
`WithResult<T>()` y `Translate<T>()` DEBERÁN (SHALL) ignorar los prefijos `null` o vacíos de `SetColumnPrefixesToRemove` y de `TranslateOptions.ColumnPrefixesToRemove`, y una lista `null`, sin lanzar excepción, y probar los demás en el orden recibido: se quita solo el primero que coincide con el nombre de la propiedad, aunque la columna resultante no exista.

#### Scenario: Prefijo vacío antes de otro prefijo
- **WHEN** se configura `SetColumnPrefixesToRemove("", "Usr")`, el modelo tiene `UsrName` y el resultado la columna `Name`
- **THEN** por las dos rutas la propiedad `UsrName` se llena con el valor de `Name`

#### Scenario: Prefijo nulo
- **WHEN** se configura `SetColumnPrefixesToRemove(null, "Usr")` (o `ColumnPrefixesToRemove = [null, "Usr"]` para `Translate<T>(options)`), el modelo tiene `UsrName` y el resultado la columna `Name`
- **THEN** no se lanza `DataException` ni `ArgumentNullException` y `UsrName` se llena con el valor de `Name`

#### Scenario: Solo se quita el primer prefijo que coincide
- **WHEN** se configuran los prefijos `"U"` y `"Usr"` en ese orden, el modelo tiene `UsrName`, el resultado la columna `Name` y el mapeo estricto está desactivado
- **THEN** por las dos rutas `UsrName` conserva su valor inicial

#### Scenario: Lista de prefijos nula
- **WHEN** se llama a `SetColumnPrefixesToRemove(null)` y el resultado tiene columnas con el mismo nombre que las propiedades
- **THEN** no se lanza excepción y las propiedades se llenan por coincidencia directa

### Requirement: Convertidor por omisión
`ExecuteReader` y `ExecuteReaderAsync` de `DaoContext` DEBERÁN (SHALL) aceptar `null` en `translate` y, en ese caso, devolver cada conjunto de resultados como `DataTable`, igual que con `DataReaderConverter.GetDefault()`. El parámetro DEBERÁ (SHALL) declararse anulable en `IDaoContext` y en `DaoContext`, para que pasar `null` no produzca advertencias de anulabilidad.

#### Scenario: Lector sin convertidor
- **WHEN** se llama a `ExecuteReader(sql, null)` sobre una consulta que devuelve dos conjuntos de resultados
- **THEN** no se lanza excepción y el resultado contiene dos `DataTable` con las columnas y filas de cada conjunto

#### Scenario: Lector asíncrono sin convertidor
- **WHEN** se llama a `ExecuteReaderAsync(sql, null)` sobre una consulta que devuelve un conjunto de resultados
- **THEN** no se lanza excepción y el resultado contiene un `DataTable` con sus columnas y filas

#### Scenario: Llamada con null sin advertencias
- **WHEN** un proyecto con `Nullable` activado llama a `ExecuteReader` o `ExecuteReaderAsync` con `null` en `translate`
- **THEN** la compilación no emite advertencias de anulabilidad por ese argumento
