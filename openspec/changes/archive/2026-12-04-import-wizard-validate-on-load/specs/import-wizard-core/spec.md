# Spec Delta

## ADDED Requirements

### Requirement: Validación automática tras la carga
La capa DEBE (SHALL) mapear y validar los datos al terminar con éxito una carga que contenga filas, usando el mapeo activo vigente una vez notificada la carga, sin que el front-end lo solicite. Aplica a la carga síncrona y a la asíncrona.

#### Scenario: Carga con un valor no convertible
- **WHEN** se carga una tabla con un valor no convertible al tipo de su campo
- **THEN** al terminar la carga los errores por fila ya están expuestos, la tabla tiene la celda marcada y no hay resultado tipado

#### Scenario: Carga válida
- **WHEN** se carga una tabla cuyos datos son todos válidos
- **THEN** no se exponen errores, el resultado tipado queda disponible y la importación está habilitada

#### Scenario: Mapeo preparado al notificar la carga
- **WHEN** el front-end construye su mapeo al recibir la notificación de carga completada
- **THEN** la validación inicial usa ese mapeo

#### Scenario: Carga sin filas
- **WHEN** se carga una tabla sin filas, incluso después de otra carga con errores
- **THEN** no se ejecuta la validación, la lista de errores queda vacía y la importación está deshabilitada

#### Scenario: Gran volumen
- **WHEN** se carga una tabla de 100 000 filas con errores en una de cada diez
- **THEN** la carga termina con un error expuesto por cada fallo, validando en el hilo del llamador

#### Scenario: Carga reentrante
- **WHEN** se solicita otra carga mientras la lectura o la validación inicial siguen en curso
- **THEN** la solicitud se rechaza

### Requirement: Disponibilidad de la importación según los errores
La capa DEBE (MUST) indicar que se puede importar solo cuando hay datos con filas, vigentes, con una validación completada sin errores.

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

### Requirement: Fallo de la validación inicial
Si la validación posterior a la carga lanza una excepción, la capa DEBE (SHALL) conservar la carga como exitosa, no propagar la excepción, descartar el resultado, deshabilitar la importación y notificarla con un evento de fallo de validación distinto del fallo de carga.

#### Scenario: Una regla lanza una excepción
- **WHEN** una regla de validación lanza `InvalidOperationException` durante la validación inicial
- **THEN** la carga devuelve éxito, el evento de fallo de validación entrega esa excepción, no se emite fallo de carga, no hay resultado y la importación está deshabilitada

#### Scenario: Sin marcas parciales
- **WHEN** la excepción ocurre después de haber marcado algunas filas
- **THEN** la tabla queda sin marcas de error y la vista de solo errores queda vacía

#### Scenario: Recuperación al revalidar
- **WHEN** tras ese fallo se corrige la causa y se revalida sin errores
- **THEN** la importación vuelve a estar habilitada

#### Scenario: Recuperación al recargar
- **WHEN** tras ese fallo se carga de nuevo y la validación termina sin errores
- **THEN** la importación vuelve a estar habilitada
