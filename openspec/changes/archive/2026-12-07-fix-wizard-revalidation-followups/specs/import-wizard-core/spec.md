## MODIFIED Requirements

### Requirement: Revalidación al borrar filas
La capa DEBE (SHALL) programar una revalidación diferida cuando se borra una fila de la tabla adoptada, y dejar de observar esa tabla al reiniciarse, al adoptar otra o al liberarse. Al recibir el borrado DEBE (SHALL) retirar en el acto las marcas de error de la fila borrada, sin esperar a la revalidación y aunque no haya temporizador.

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

#### Scenario: Fila con marcas borrada
- **WHEN** en una tabla con los cambios aceptados se borra la única fila marcada con errores
- **THEN** antes de que transcurra la ventana de estabilización la fila borrada ya no tiene marcas y la tabla no informa errores

#### Scenario: Borrado sin temporizador
- **WHEN** la capa no tiene temporizador de estabilización y se borra una fila marcada con errores
- **THEN** la fila borrada queda sin marcas y no se ejecuta ninguna revalidación

#### Scenario: Se borra la última fila con marcas
- **WHEN** se borran todas las filas, alguna marcada con errores, y transcurre la ventana de estabilización
- **THEN** ninguna fila borrada conserva marcas y la tabla no informa errores

## ADDED Requirements

### Requirement: Excepciones de los suscriptores de eventos
La capa DEBE (MUST) proteger solo la lectura del origen y la validación, y disparar sus eventos con el estado ya completo. La excepción que lanza un suscriptor DEBE (MUST) llegar a quien disparó el evento y NO DEBE (MUST NOT) notificarse como fallo de lectura ni de validación, ni alterar el resultado, las marcas o la lista de errores ya calculados.

#### Scenario: Suscriptor del cambio de errores que lanza en la revalidación diferida
- **WHEN** la revalidación diferida termina sin errores y un suscriptor del cambio de errores lanza `InvalidOperationException`
- **THEN** esa excepción sale del disparo del temporizador, no se notifica fallo de validación, hay resultado, la tabla conserva su estado y la importación está habilitada

#### Scenario: Suscriptor del cambio de errores que lanza tras la carga
- **WHEN** la validación posterior a la carga termina y un suscriptor del cambio de errores lanza
- **THEN** la excepción sale de la carga, no se notifica fallo de carga ni de validación, no queda ninguna carga en curso y los errores y el resultado reflejan la validación completada

#### Scenario: Recarga con errores previos y un suscriptor que lanza
- **WHEN** hay errores de una carga anterior, se carga otra tabla válida y un suscriptor del cambio de errores lanza
- **THEN** la excepción sale de la carga, la carga completada ya se notificó con la tabla nueva y los errores y el resultado reflejan su validación

#### Scenario: Suscriptor del fallo de validación que lanza
- **WHEN** una regla lanza durante la revalidación diferida y el suscriptor del fallo de validación lanza a su vez
- **THEN** la excepción del suscriptor sale del disparo del temporizador y el estado ya refleja el fallo: sin resultado, sin marcas, sin errores e importación deshabilitada

#### Scenario: Suscriptor de la carga completada que lanza
- **WHEN** la lectura termina bien y un suscriptor de la carga completada lanza
- **THEN** la excepción sale de la carga, no se notifica fallo de carga y no queda ninguna carga en curso

#### Scenario: Revalidación explícita con un suscriptor que lanza
- **WHEN** el consumidor pide revalidar, la validación termina y un suscriptor del cambio de errores lanza
- **THEN** la excepción llega al llamador y los errores y el resultado reflejan la validación completada

### Requirement: Revalidación silenciosa a petición del consumidor
La capa DEBE (SHALL) ofrecer una revalidación inmediata que cancela la diferida pendiente y, si una regla lanza, no propaga la excepción: descarta el resultado, retira las marcas, deshabilita la importación y notifica el fallo de validación marcado como ocurrido en segundo plano. Devuelve si los datos son válidos; sin datos cargados devuelve `false` sin notificar.

#### Scenario: Datos válidos
- **WHEN** el consumidor pide la revalidación silenciosa y los datos no tienen errores
- **THEN** devuelve `true`, hay resultado, se notifica el cambio de errores y la importación está habilitada

#### Scenario: Una regla lanza
- **WHEN** una regla lanza `InvalidOperationException` durante la revalidación silenciosa
- **THEN** no se propaga, devuelve `false`, el evento de fallo la entrega marcada como en segundo plano, no hay resultado, la tabla queda sin marcas y la importación está deshabilitada

#### Scenario: Revalidación diferida pendiente
- **WHEN** hay una revalidación diferida programada y el consumidor pide la revalidación silenciosa
- **THEN** la diferida se cancela y solo se valida una vez

#### Scenario: Sin filas vigentes
- **WHEN** el consumidor pide la revalidación silenciosa y todas las filas están borradas
- **THEN** devuelve `false`, no hay resultado ni errores, la importación está deshabilitada y se notifica el cambio de errores, igual que la revalidación diferida

#### Scenario: Sin datos cargados
- **WHEN** el consumidor pide la revalidación silenciosa sin datos cargados
- **THEN** devuelve `false` y no se notifica ningún evento
