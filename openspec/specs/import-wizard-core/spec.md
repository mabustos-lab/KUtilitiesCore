# import-wizard-core Specification

## Purpose

Define el contrato de la capa de orquestación compartida del asistente de importación: un componente agnóstico de UI que concentra el estado lógico y las transiciones del asistente (carga, revalidación con debounce, invalidación, reset) para que los front-ends WinForms y WPF consuman una única fuente de verdad sin duplicar lógica.

## Requirements

### Requirement: Contrato de orquestación neutral a la plataforma
La capa de orquestación DEBE (SHALL) exponer el estado lógico del asistente (ruta de archivo, tabla cargada, carga en curso, datos obsoletos, resultado) y sus operaciones (cargar, revalidar, invalidar, reiniciar) sin tipos ni dependencias de ningún framework de UI.

#### Scenario: Estado consultable sin hilo de UI
- **WHEN** se consulta el estado de la orquestación tras completar una carga
- **THEN** la ruta, la tabla cargada y el indicador de carga en curso son observables sin invocar ningún tipo de framework de UI

#### Scenario: Dependencias de la capa
- **WHEN** se inspecciona el proyecto de la capa de orquestación
- **THEN** no declara `UseWindowsForms` ni `UseWPF` ni referencia proyectos de UI

#### Scenario: Orquestación única para ambos front-ends
- **WHEN** el asistente WinForms y el asistente WPF ejecutan el mismo flujo de carga y validación
- **THEN** ambos llegan al mismo estado observable porque delegan en la misma capa de orquestación

### Requirement: Temporizador de debounce inyectable
La capa DEBE (SHALL) implementar la revalidación silenciosa con debounce mediante una abstracción de temporizador inyectable, de modo que cada front-end aporte su temporizador nativo y las pruebas aporten fakes deterministas.

#### Scenario: Disparo tras la ventana de estabilización
- **WHEN** se programa una revalidación silenciosa con un temporizador de prueba y transcurre la ventana de estabilización
- **THEN** la capa revalida exactamente una vez y sin mostrar diálogos

#### Scenario: Validación explícita cancela el debounce pendiente
- **WHEN** se dispara una validación explícita existiendo una revalidación silenciosa pendiente
- **THEN** la revalidación pendiente queda cancelada y no se ejecuta después

#### Scenario: Ediciones sucesivas coalescen en una sola revalidación
- **WHEN** se programan varias revalidaciones dentro de la ventana de estabilización
- **THEN** la ventana se reinicia con cada edición y solo se ejecuta una revalidación al final

### Requirement: Exposición neutral de errores por fila
La capa DEBE (SHALL) exponer el estado de errores de validación por fila de forma neutral (identificador de fila, campo afectado con su nombre visible y mensaje), sin pintar los errores en ningún control, para que cada front-end los presente con su mecanismo nativo.

#### Scenario: Fallos expuestos tras la validación
- **WHEN** la validación detecta fallos en filas de los datos cargados
- **THEN** la capa expone cada fallo con su fila, el nombre visible del campo afectado y el mensaje de error

#### Scenario: La corrección se refleja en la exposición
- **WHEN** se corrige la celda causante del fallo y los datos se revalidan sin errores
- **THEN** la exposición neutral ya no contiene el fallo de esa fila

### Requirement: Anti-reentrada de la carga propiedad de la capa
La capa DEBE (MUST) rechazar una solicitud de carga mientras otra carga está en curso, garantizando una sola operación de lectura a la vez con independencia del front-end que la solicite.

#### Scenario: Segunda carga durante una carga en curso
- **WHEN** se solicita una segunda carga mientras la capa está cargando datos
- **THEN** la capa no inicia una nueva lectura y la primera carga completa normalmente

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
