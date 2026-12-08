# dal-result-mapping Specification

## Purpose

Define cómo `DataReaderConverter.WithResult<T>()` de `KUtilitiesCore.Dal` asocia las columnas de un resultado con las propiedades del modelo, cuándo falla el mapeo estricto y cómo influyen los atributos de mapeo, con las mismas reglas que `IDataReader.Translate<T>()`.

## Requirements

### Requirement: Resolución de columnas
El mapeo por reflexión de `WithResult<T>()` DEBERÁ (SHALL) asociar cada propiedad pública escribible con una columna del resultado con las mismas reglas que `Translate<T>()`: primero por nombre sin distinguir mayúsculas; si no hay, por el nombre de la propiedad sin los prefijos de `SetColumnPrefixesToRemove`; y, por último, comparando los nombres sin guiones bajos ni espacios.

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
Con `SetStrictMapping(true)`, `WithResult<T>()` DEBERÁ (SHALL) fallar si alguna propiedad pública escribible del modelo, sin `IgnoreMappingAttribute` ni `OptionalMappingAttribute`, no tiene columna en el resultado.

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
