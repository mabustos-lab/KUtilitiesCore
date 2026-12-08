## MODIFIED Requirements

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
