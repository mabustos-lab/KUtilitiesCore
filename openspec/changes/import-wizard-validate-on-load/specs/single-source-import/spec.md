# Spec Delta

## ADDED Requirements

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
