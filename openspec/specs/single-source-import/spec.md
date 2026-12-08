# Single-Source-Import Specification

## Purpose

Define el contrato del pipeline de importación de fuente única: mapeo de la tabla provista sin clonar (con propiedad del llamador), pintado de errores sobre esa tabla, semántica coherente con datos vacíos y generación de una tabla resultado tipada sin columnas de control.

## Requirements

### Requirement: Mapeo sin clonación con propiedad del llamador
El pipeline de fuente única DEBE (MUST) mapear y validar usando directamente la tabla provista por el llamador, sin crear copias internas de la misma. La propiedad de la tabla provista permanece en el llamador y el pipeline NO DEBE (MUST NOT) disponerla.

#### Scenario: Errores de validación pintados en la tabla provista
- **WHEN** se valida una tabla provista que contiene un valor no convertible para una columna tipada
- **THEN** la fila correspondiente de la tabla provista queda marcada con error de columna (`HasErrors = true`) y las filas válidas no

#### Scenario: Valor por defecto aplicado sobre la tabla provista
- **WHEN** una definición con valor por defecto recibe una celda vacía en la tabla provista
- **THEN** la celda de la tabla provista queda con el valor por defecto aplicado tras la validación

#### Scenario: Dispose del gestor no libera la tabla provista
- **WHEN** el gestor de importación se dispone después de mapear una tabla provista
- **THEN** la tabla provista NO queda dispuesta y el llamador puede seguir usándola

#### Scenario: Argumento nulo
- **WHEN** se invoca el mapeo con una tabla nula
- **THEN** el pipeline rechaza la operación con `ArgumentNullException`

### Requirement: Semántica coherente con datos vacíos
La validación de tipos DEBE (SHALL) ser coherente cuando la tabla mapeada no contiene filas: el retorno del método y el estado de validez del resultado DEBEN (MUST) indicar lo mismo.

#### Scenario: Tabla sin filas
- **WHEN** se valida una tabla mapeada que tiene esquema pero cero filas
- **THEN** la validación retorna `false` y el resultado de validación queda inválido (`IsValid = false`)

### Requirement: Tabla resultado tipada sin columnas de control
El pipeline DEBE (SHALL) exponer la generación de una tabla resultado nueva, propiedad del llamador, con una columna tipada por definición (`TargetType`, nombrada por `FieldName`), SIN columnas de control internas (índice de fila / marcador de validez).

#### Scenario: Columnas tipadas sin columnas de control
- **WHEN** se genera la tabla resultado con una definición de tipo entero
- **THEN** la columna correspondiente es de tipo entero, no existen columnas de control, y los valores convertibles quedan tipados

#### Scenario: Valor vacío en campo obligatorio con valor por defecto
- **WHEN** una celda vacía pertenece a una definición que no admite nulos y define valor por defecto
- **THEN** la tabla resultado contiene el valor por defecto en esa celda

#### Scenario: Valor vacío sin valor por defecto
- **WHEN** una celda vacía pertenece a una definición sin valor por defecto
- **THEN** la tabla resultado contiene `DBNull` en esa celda

#### Scenario: La tabla resultado sobrevive al gestor
- **WHEN** el gestor de importación se dispone después de generar la tabla resultado
- **THEN** la tabla resultado NO queda dispuesta y el llamador puede seguir usándola

### Requirement: Fallos de reglas de negocio pintados sobre la tabla
Cuando un valor incumple una regla de negocio, el pipeline DEBE (MUST) marcar la celda de la tabla provista y de la tabla mapeada con el mensaje de la regla y considerar inválida la fila.

#### Scenario: Regla incumplida
- **WHEN** un valor convertible incumple una regla de su definición
- **THEN** la fila provista queda con `HasErrors = true`, la celda de origen tiene el mensaje, la fila no figura entre las válidas y la validación devuelve `false`

#### Scenario: Varias reglas sobre la misma celda
- **WHEN** un valor incumple dos reglas
- **THEN** la lista de errores contiene dos fallos y la celda muestra ambos mensajes

#### Scenario: Corrección y revalidación
- **WHEN** se corrige el valor y se valida de nuevo
- **THEN** la celda y la fila quedan sin error

### Requirement: Resumen de errores a nivel de fila
El pipeline DEBE (SHALL) dejar en el error de fila (`DataRow.RowError`) de la tabla provista y de la tabla mapeada un resumen de todos los fallos de la fila, una línea «Campo: mensaje» por fallo, tenga o no el campo columna de origen.

#### Scenario: Varios campos con error
- **WHEN** una fila tiene un valor no convertible en un campo y una regla incumplida en otro
- **THEN** el error de fila contiene dos líneas, cada una con el nombre visible de su campo

#### Scenario: Campo obligatorio sin columna
- **WHEN** se valida y un campo obligatorio sin valor por defecto no tiene columna de origen
- **THEN** cada fila provista queda con `HasErrors = true` y el mensaje en el error de fila

#### Scenario: Corrección y revalidación
- **WHEN** se corrige el valor o se asigna una columna con valores válidos y se valida de nuevo
- **THEN** las filas quedan sin error de fila

### Requirement: Filas borradas excluidas
La importación DEBE (SHALL) ignorar las filas borradas de la tabla adoptada, tanto si están pendientes de aceptar como si ya no pertenecen a ella: no se mapean, no se validan, no reciben marcas y no aparecen en el resultado. Al leer los datos DEBE (SHALL) retirar las marcas de error que una fila borrada pendiente de aceptar conserve de una validación anterior.

#### Scenario: Fila aceptada y después borrada
- **WHEN** se borra una fila de una tabla con los cambios aceptados y se vuelve a leer y validar
- **THEN** no se lanza ninguna excepción y el resultado contiene solo las filas restantes

#### Scenario: Borrar la fila con errores
- **WHEN** se borra la única fila no válida y se vuelve a leer y validar
- **THEN** la validación es correcta

#### Scenario: Fila con marcas borrada antes de releer
- **WHEN** una tabla con los cambios aceptados tiene una sola fila no válida, ya marcada por una validación, y esa fila se borra y los datos se vuelven a leer
- **THEN** la fila borrada no tiene marcas de error, la tabla no informa errores y la lectura no lanza ninguna excepción

#### Scenario: Numeración de los errores tras borrar
- **WHEN** hay una fila borrada pendiente de aceptar antes de una fila no válida
- **THEN** el índice del error es la posición de la fila no válida en la tabla adoptada, contando la borrada

#### Scenario: Todas las filas borradas
- **WHEN** se borran todas las filas y se validan los datos
- **THEN** la validación devuelve `false` con el mismo mensaje general que una tabla sin filas

#### Scenario: Gran volumen
- **WHEN** se borra una de cada diez filas en una tabla de 100 000 filas y se valida
- **THEN** el resultado contiene 90 000 filas
