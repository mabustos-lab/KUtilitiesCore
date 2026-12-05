# Spec Delta

## ADDED Requirements

### Requirement: Revalidación al borrar filas
La capa DEBE (SHALL) programar una revalidación diferida cuando se borra una fila de la tabla adoptada, y dejar de observar esa tabla al reiniciarse, al adoptar otra o al liberarse.

#### Scenario: Borrado de una fila
- **WHEN** se borra una fila y transcurre la ventana de estabilización
- **THEN** la capa revalida una sola vez y los errores y el resultado reflejan solo las filas restantes

#### Scenario: Varios borrados seguidos
- **WHEN** se borran varias filas dentro de la ventana de estabilización
- **THEN** solo se ejecuta una revalidación

#### Scenario: Tabla que ya no está en uso
- **WHEN** tras reiniciar o liberar la capa se borra una fila de la tabla anterior
- **THEN** no se programa ninguna revalidación ni se lanza una excepción

#### Scenario: Tabla adoptada con filas ya borradas
- **WHEN** se carga una tabla que contiene filas borradas pendientes de aceptar
- **THEN** la carga termina con éxito y se validan solo las filas restantes

### Requirement: Datos sin filas vigentes
La capa DEBE (SHALL) exponer el número de filas vigentes (no borradas) y, cuando es cero, deshabilitar la importación. Una revalidación diferida sin filas vigentes DEBE (SHALL) descartar el resultado y la lista de errores sin añadir un error general, y notificar el cambio de errores.

#### Scenario: Se borra la última fila
- **WHEN** se borran todas las filas y transcurre la ventana de estabilización
- **THEN** el número de filas vigentes es cero, no hay resultado ni errores, la importación está deshabilitada y se notifica el cambio

### Requirement: Fallo de la revalidación en segundo plano
Si la revalidación diferida lanza una excepción, la capa DEBE (MUST) capturarla, descartar el resultado, retirar las marcas parciales, deshabilitar la importación y notificar el fallo de validación marcado como ocurrido en segundo plano. La revalidación y la importación explícitas siguen propagando la excepción.

#### Scenario: Una regla lanza durante el debounce
- **WHEN** una regla lanza `InvalidOperationException` al dispararse el temporizador
- **THEN** no se propaga la excepción, el evento la entrega marcada como en segundo plano, no hay resultado, la tabla queda sin marcas y la importación está deshabilitada

#### Scenario: Fallo de la validación inicial
- **WHEN** la misma regla lanza durante la validación posterior a la carga
- **THEN** el fallo se notifica sin la marca de segundo plano

#### Scenario: Recuperación
- **WHEN** tras el fallo se corrige la causa y una nueva revalidación diferida termina sin errores
- **THEN** la importación vuelve a estar habilitada

#### Scenario: Revalidación explícita
- **WHEN** la regla lanza durante una revalidación o importación pedida por el consumidor
- **THEN** la excepción llega al llamador

## MODIFIED Requirements

### Requirement: Disponibilidad de la importación según los errores
La capa DEBE (MUST) indicar que se puede importar solo cuando hay datos con filas sin borrar, vigentes, con una validación completada sin errores.

#### Scenario: Antes de validar
- **WHEN** se notifica la carga completada y la validación todavía no ha terminado
- **THEN** la importación está deshabilitada

#### Scenario: Errores presentes
- **WHEN** la última validación expone al menos un error
- **THEN** la importación está deshabilitada

#### Scenario: Corrección
- **WHEN** se corrige la celda o el mapeo que causaba los errores y se revalida
- **THEN** la importación vuelve a estar habilitada

#### Scenario: Corrección sobre datos obsoletos
- **WHEN** los datos están obsoletos y una revalidación no produce errores
- **THEN** la importación sigue deshabilitada hasta recargar
