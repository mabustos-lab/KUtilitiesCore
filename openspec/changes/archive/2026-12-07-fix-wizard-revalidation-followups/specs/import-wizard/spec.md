## MODIFIED Requirements

### Requirement: Mensaje de estado de la validación
La barra de estado DEBE (SHALL) mostrar un solo aviso, por este orden de prioridad: fallo inesperado de validación, datos obsoletos, errores en los datos, archivo sin filas o ninguno. N es el número de entradas de la lista de errores.

#### Scenario: Varios errores
- **WHEN** la validación deja 3 entradas en la lista de errores
- **THEN** el aviso es «Los datos contienen 3 errores; corrija las celdas o el mapeo.»

#### Scenario: Un solo error
- **WHEN** la validación deja 1 entrada
- **THEN** el aviso es «Los datos contienen 1 error; corrija las celdas o el mapeo.»

#### Scenario: Sin errores
- **WHEN** la revalidación deja la lista vacía y los datos están vigentes
- **THEN** no se muestra aviso de errores

#### Scenario: Edición con datos obsoletos
- **WHEN** cambió una opción de análisis y después se edita una celda y se revalida
- **THEN** el aviso sigue pidiendo recargar los datos

#### Scenario: Fallo inesperado al validar la carga
- **WHEN** la validación inicial lanza una excepción
- **THEN** se notifica el error con su detalle, el aviso persistente es «Error crítico en la importación, favor de verificar.» y la acción de importar queda deshabilitada

#### Scenario: Fallo inesperado en una revalidación de fondo
- **WHEN** una revalidación que el usuario no pidió (la diferida, la inmediata tras editar en un formulario derivado de WinForms o la revalidación silenciosa del ViewModel de WPF) lanza una excepción
- **THEN** el aviso es «Error crítico en la importación. Haga clic o pulse Ctrl+D para ver el detalle.» y no se abre ningún diálogo

### Requirement: Aviso de un fallo en segundo plano
Cuando una revalidación de fondo falla, ambos asistentes DEBEN (MUST) dejar el aviso persistente de error inesperado en la barra de estado y deshabilitar la importación, sin abrir diálogos ni cerrarse. El detalle del último fallo DEBE (MUST) abrirse pulsando el aviso o con Ctrl+D, y dejar de ofrecerse cuando otro estado sustituye al aviso. En WinForms el aviso NO DEBE (MUST NOT) ocultarse por falta de ancho.

#### Scenario: Editar una celda con una regla que lanza
- **WHEN** el usuario edita una celda y la regla lanza durante la revalidación diferida
- **THEN** el asistente sigue abierto, muestra el aviso en la barra de estado e indica que se puede pulsar, y no abre ningún diálogo

#### Scenario: Ediciones sucesivas que siguen fallando
- **WHEN** el usuario edita varias veces mientras la regla sigue lanzando
- **THEN** el aviso se mantiene y no aparece ningún diálogo

#### Scenario: Pulsar el aviso
- **WHEN** el usuario pulsa el aviso de un fallo en segundo plano
- **THEN** se abre el diálogo de error crítico con el mensaje de la excepción del último fallo, y el aviso se mantiene

#### Scenario: Abrir el detalle con el teclado
- **WHEN** hay un fallo en segundo plano y el usuario pulsa Ctrl+D, aunque el foco esté en la vista previa o en el mapeo
- **THEN** se abre el mismo diálogo que al pulsar el aviso, y el aviso se mantiene

#### Scenario: Ctrl+D sin fallo en segundo plano
- **WHEN** no hay un fallo en segundo plano (sin fallo, o el fallo fue de la validación inicial) y el usuario pulsa Ctrl+D
- **THEN** no se abre ningún diálogo y la pulsación sigue su curso normal en el control con el foco

#### Scenario: Ventana estrecha en WinForms
- **WHEN** el asistente WinForms es tan estrecho que el aviso no cabe completo junto al contador de filas
- **THEN** el aviso sigue visible y pulsable en la barra, y su texto completo aparece como tooltip

#### Scenario: Recuperación tras el fallo
- **WHEN** una revalidación posterior termina sin excepción, o el usuario vuelve a cargar o quita el archivo
- **THEN** la barra de estado muestra el estado nuevo y ya no ofrece el detalle, ni al pulsar el aviso ni con Ctrl+D

#### Scenario: Error en un manejador del asistente
- **WHEN** durante una revalidación de fondo que termina sin fallo de regla lanza un manejador de evento o un método de extensión del asistente
- **THEN** la excepción se propaga y el asistente no la presenta como error crítico de la importación

#### Scenario: Regla que lanza en la revalidación inmediata de WinForms
- **WHEN** una regla lanza durante la revalidación inmediata tras editar en un formulario derivado
- **THEN** el punto de extensión de fin de proceso no se ejecuta
