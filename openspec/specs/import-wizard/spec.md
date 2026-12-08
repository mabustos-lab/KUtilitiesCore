# Import-Wizard Specification

## Purpose

Define el comportamiento observable del asistente de importación de archivos: feedback de errores en la vista previa, resultado de importación utilizable por el consumidor, escalabilidad de la interacción (carga, revalidación, invalidación) y exposición de las opciones de análisis de CSV y Excel.

## Requirements

### Requirement: Filtro de filas con errores funcional con propagación de ediciones
El asistente DEBE (MUST) mostrar en la vista previa las filas con error de validación de los datos cargados, de modo que el filtro "solo filas con errores" muestre exactamente las filas con error y que las ediciones realizadas en la vista filtrada se propaguen a los datos subyacentes.

#### Scenario: El filtro muestra solo las filas con error
- **WHEN** se activa el filtro tras una validación que detecta errores en una de N filas
- **THEN** la vista previa muestra únicamente las filas con error y al desactivarlo vuelve a mostrar todas

#### Scenario: Las ediciones en la vista filtrada propagan
- **WHEN** se corrige en la vista filtrada la celda que causaba el error y se revalida
- **THEN** la fila deja de estar marcada con error y desaparece del filtro

### Requirement: Resultado de importación tipado y propio del consumidor
El resultado expuesto por el asistente DEBE (SHALL) ser una tabla nueva tipada según las definiciones, sin columnas de control, propiedad del consumidor, y utilizable después de que la vista del asistente (formulario WinForms o ventana WPF) se cierre y disponga.

#### Scenario: Resultado utilizable tras cerrar el formulario
- **WHEN** el consumidor cierra la vista del asistente (formulario WinForms o ventana WPF, incluyendo su disposición) después de una importación exitosa
- **THEN** el resultado expuesto sigue siendo una tabla válida, tipada y sin columnas de control

### Requirement: Liberación del lector de datos
El asistente DEBE (MUST) liberar el lector de datos creado para cargar el archivo, tanto en el éxito como en el fallo de la carga.

#### Scenario: El archivo no queda retenido tras la carga
- **WHEN** se completa (o falla) la carga de un archivo Excel
- **THEN** el recurso de lectura queda liberado y el archivo puede modificarse o eliminarse sin bloqueo del proceso

### Requirement: No mutación de las definiciones del llamador
El asistente NO DEBE (MUST NOT) modificar las definiciones de campos provistas por el llamador al construir el mapeo activo.

#### Scenario: Las definiciones originales permanecen intactas
- **WHEN** se importa con un mapeo que asigna columnas de origen distintas a las definiciones
- **THEN** las definiciones originales del llamador conservan sus valores de columna de origen

### Requirement: Guard de archivo sin filas
El asistente DEBE (MUST) rechazar la importación de un archivo sin filas de datos con un aviso claro, sin exponer ruido de errores de validación.

#### Scenario: Archivo vacío
- **WHEN** se cargan datos con cero filas y se intenta importar
- **THEN** se muestra un aviso al usuario y el grid de errores no contiene entradas

#### Scenario: Botón de importación deshabilitado
- **WHEN** los datos cargados no contienen filas
- **THEN** la acción de importar permanece deshabilitada

#### Scenario: Archivo vacío después de uno con errores
- **WHEN** se carga un archivo sin filas después de otro con errores
- **THEN** el grid de errores queda vacío y el aviso indica que el archivo no contiene filas

### Requirement: Carga asíncrona no reentrante
El asistente DEBE (SHALL) cargar los datos de forma asíncrona sin bloquear el hilo de interfaz y DEBE (MUST) impedir que una carga se dispare dos veces por reentrada.

#### Scenario: Carga sin bloqueo
- **WHEN** el usuario solicita la carga de un archivo
- **THEN** la interfaz permanece responsive durante la lectura

#### Scenario: Doble clic no dispara doble carga
- **WHEN** se pulsa dos veces la acción de carga mientras una carga está en curso
- **THEN** solo se ejecuta una operación de carga

### Requirement: Revalidación silenciosa con debounce
El asistente DEBE (SHALL) revalidar silenciosamente (sin diálogos) tras un intervalo de estabilización cuando el usuario edita una celda de la vista previa o cambia el mapeo de columnas; una validación explícita DEBE (MUST) cancelar cualquier revalidación pendiente.

#### Scenario: Edición de celda revalida en silencio
- **WHEN** el usuario termina de editar una celda y transcurre el intervalo de estabilización
- **THEN** los datos se revalidan sin mostrar diálogo al usuario

#### Scenario: Cambio de mapeo revalida en silencio
- **WHEN** el usuario cambia la columna de origen de una definición en la grid de mapeo
- **THEN** los datos se revalidan en silencio tras el intervalo de estabilización

### Requirement: Invalidación por cambio de opciones de análisis
El asistente DEBE (MUST) reaccionar a los cambios de opciones de análisis (separador, codificación, hoja, rango de filas) marcando los datos cargados como obsoletos e impidiendo la importación hasta recargar.

#### Scenario: Cambio de opciones con datos cargados
- **WHEN** cambia una opción de análisis habiendo datos cargados
- **THEN** el resultado previo se invalida, se muestra una advertencia y la acción de importar se deshabilita hasta recargar los datos

#### Scenario: Cambio de opciones sin datos cargados
- **WHEN** cambia una opción de análisis sin datos cargados
- **THEN** el asistente no muestra advertencias

### Requirement: Exposición de opciones de análisis CSV
El control de configuración CSV DEBE (SHALL) exponer las opciones TrimValues (quitar espacios) e IgnoreEmptyLines (ignorar líneas vacías) y DEBE (MUST) notificar los cambios de opciones.

#### Scenario: Opciones CSV mapeadas
- **WHEN** se solicitan las opciones de análisis del control CSV
- **THEN** el resultado refleja los valores de TrimValues e IgnoreEmptyLines seleccionados en la UI

### Requirement: Selección de hoja y rango de filas Excel
El control de configuración Excel DEBE (MUST) usar la hoja realmente seleccionada por el usuario y DEBE (SHALL) exponer el rango de filas a leer (fila inicial y fila final opcional, donde cero significa "hasta el final").

#### Scenario: La hoja seleccionada se refleja en las opciones
- **WHEN** el usuario selecciona una hoja distinta de la primera y se solicitan las opciones de análisis
- **THEN** el nombre de la hoja del resultado es la hoja seleccionada

#### Scenario: Rango de filas mapeado
- **WHEN** el usuario define fila inicial y fila final en la UI y se solicitan las opciones de análisis
- **THEN** el resultado refleja ese rango, y una fila final en cero se traduce como "hasta el final" (sin límite)

### Requirement: Presentación coherente de errores
El grid de errores del asistente DEBE (SHALL) mostrar los fallos de validación identificados por el nombre visible (`DisplayName`) de la definición afectada, con un identificador consistente para todos los tipos de fallo.

#### Scenario: DisplayName en el grid de errores
- **WHEN** la validación produce fallos en un campo con nombre visible definido
- **THEN** el grid de errores muestra el nombre visible del campo en la columna Campo

### Requirement: Reset de estado al vaciar el archivo
El asistente DEBE (MUST) reiniciar su estado (vista previa, resultado, mapeo y acciones) cuando la ruta de archivo se asigna vacía.

#### Scenario: Asignación de ruta vacía
- **WHEN** se asigna una ruta de archivo vacía
- **THEN** la vista previa, el resultado y la grid de mapeo quedan limpios y las acciones de carga e importar quedan deshabilitadas

### Requirement: Paridad de front-ends sobre la capa compartida
Los asistentes de WinForms y WPF DEBEN (MUST) cumplir todos los requisitos de esta especificación consumiendo la misma capa de orquestación compartida, de modo que el comportamiento observable sea idéntico en ambas plataformas.

#### Scenario: Flujo equivalente en ambos front-ends
- **WHEN** se ejecuta el mismo flujo de carga, mapeo, validación e importación en ambos asistentes
- **THEN** los estados intermedios y el resultado observable son equivalentes en ambas plataformas

#### Scenario: El asistente WinForms conserva su comportamiento
- **WHEN** se ejecuta la suite de pruebas del asistente WinForms
- **THEN** todas las pruebas pasan, cambiando solo las expectativas que describen un comportamiento que esta especificación modifica

### Requirement: Front-end WPF sin dependencia de Windows Forms
El paquete del asistente WPF DEBE (SHALL) implementarse sobre WPF (XAML) y NO DEBE (MUST NOT) depender de Windows Forms, ni directamente ni por referencia al paquete del asistente WinForms.

#### Scenario: Inspección del proyecto WPF
- **WHEN** se inspecciona el proyecto del asistente WPF
- **THEN** declara `UseWPF`, no declara `UseWindowsForms` y no referencia proyectos WinForms

### Requirement: Señalización de errores por celda en la vista previa WPF
La vista previa del asistente WPF DEBE (SHALL) señalizar los errores de validación por celda usando mecanismos nativos de WPF (validación y estilos), y la fila afectada DEBE (MUST) quedar identificada como con error para el filtro de filas.

#### Scenario: Celda con error visible
- **WHEN** la validación marca una celda de la vista previa con error
- **THEN** la celda presenta la señalización visual de validación de WPF y la fila queda disponible en el filtro de filas con error

#### Scenario: Corrección de la celda en la vista filtrada
- **WHEN** se corrige la celda con error en la vista filtrada y los datos se revalidan
- **THEN** la fila deja de estar marcada con error y desaparece del filtro

### Requirement: Servicio de mensajes enriquecido en el front-end WPF
El asistente WPF DEBE (SHALL) notificar información, advertencias y errores a través de una implementación de `ISupportMessageService` presentada en un diálogo WPF propio, con encabezado destacado, pie de página opcional y una sección desplegable para los detalles técnicos del error, y NO DEBE (MUST NOT) depender de diálogos de Windows Forms.

#### Scenario: Error de carga con detalles técnicos
- **WHEN** la carga de un archivo falla y el mensaje incluye los detalles técnicos del error
- **THEN** el diálogo presenta el encabezado, el mensaje principal y los detalles técnicos en una sección desplegable, sin usar diálogos de Windows Forms

#### Scenario: Mensaje sin secciones opcionales
- **WHEN** el mensaje notificado no define pie de página ni detalles técnicos
- **THEN** el diálogo omite esas secciones y presenta solo el encabezado, el mensaje y el icono correspondientes al tipo de mensaje

### Requirement: Errores señalados al cargar
El asistente DEBE (SHALL) señalar los errores de validación en cuanto termina la carga, sin diálogos y sin cambiar de pestaña: en la vista previa, en la lista de errores y en el filtro de filas con error.

#### Scenario: Valor no convertible
- **WHEN** el usuario carga un archivo con un valor no convertible
- **THEN** sin pulsar importar ve la celda marcada y el fallo en la lista de errores, y no aparece ningún diálogo

#### Scenario: Campo obligatorio sin columna
- **WHEN** tras la carga un campo obligatorio sin valor por defecto queda en «(Ignorar)»
- **THEN** cada fila queda señalada con error de inmediato y, al asignar la columna correcta, se revalida en silencio y los errores desaparecen

#### Scenario: Campo opcional sin columna
- **WHEN** tras la carga un campo que admite nulos queda en «(Ignorar)» y el resto es válido
- **THEN** no se señala ningún error

### Requirement: Importación deshabilitada mientras haya errores
La acción de importar DEBE (MUST) permanecer deshabilitada mientras los datos tengan errores y habilitarse cuando una revalidación deja de encontrarlos.

#### Scenario: Deshabilitada tras la carga
- **WHEN** la carga detecta errores
- **THEN** la acción de importar queda deshabilitada en ambos asistentes

#### Scenario: Rehabilitada al corregir una celda
- **WHEN** el usuario corrige la última celda con error y transcurre el intervalo de estabilización
- **THEN** la acción de importar se habilita

#### Scenario: Rehabilitada al corregir el mapeo
- **WHEN** el usuario cambia el mapeo de modo que ya no hay errores y transcurre el intervalo de estabilización
- **THEN** la acción de importar se habilita

#### Scenario: Error introducido al editar
- **WHEN** el usuario edita una celda con un valor no válido y transcurre el intervalo de estabilización
- **THEN** la acción de importar se deshabilita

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

### Requirement: Indicador de espera durante la carga y validación
El asistente DEBE (SHALL) mostrar un indicador de espera desde que inicia la carga hasta que termina la validación inicial, y retirarlo tanto en el éxito como en el fallo, antes de mostrar el diálogo del fallo.

#### Scenario: Archivo grande
- **WHEN** el usuario carga un archivo cuya validación tarda de forma perceptible
- **THEN** el indicador permanece hasta que los errores están señalados

#### Scenario: Carga fallida
- **WHEN** la lectura o la validación fallan
- **THEN** el indicador se retira

### Requirement: Número e indicador de error por fila
La vista previa DEBE (SHALL) mostrar en el encabezado de cada fila su número, desde 1 según su posición en la tabla cargada, y en las filas con error un icono cuyo tooltip es el resumen de errores de la fila. La lista de errores DEBE usar la misma numeración. Tras borrar filas, una fila borrada que permanece en la tabla (datos de Excel) sigue contando y las demás conservan su número; una fila que sale de la tabla (datos de CSV) deja de contar y las siguientes se renumeran.

#### Scenario: Fila con error
- **WHEN** la segunda fila cargada tiene un valor que incumple una regla
- **THEN** su encabezado muestra el número 2 y un icono con el mensaje, y la lista de errores cita la fila 2

#### Scenario: Filtro de filas con error
- **WHEN** el usuario activa «solo filas con errores» y la única fila con error es la segunda
- **THEN** la fila visible conserva el número 2

#### Scenario: Corrección
- **WHEN** el usuario corrige la fila y transcurre el intervalo de estabilización
- **THEN** el icono desaparece y el número permanece

#### Scenario: Fallo sin fila
- **WHEN** la lista contiene un fallo general
- **THEN** su columna de fila muestra «-»

#### Scenario: Borrado en datos de Excel
- **WHEN** se borra la segunda fila de un archivo Excel y la tercera tiene un error
- **THEN** esa fila conserva el número 3 en su encabezado y en la lista de errores

#### Scenario: Borrado en datos de CSV
- **WHEN** se borra la segunda fila de un archivo CSV y la tercera tiene un error
- **THEN** esa fila pasa a mostrar el número 2 en su encabezado y en la lista de errores

### Requirement: Borrado de filas en la vista previa
Los asistentes WinForms y WPF DEBEN (SHALL) permitir borrar filas de la vista previa; tras borrar, revalidan solos y actualizan marcas, lista de errores, mensaje de estado y botón de importar. Las filas borradas no se importan.

#### Scenario: Borrar la fila con errores
- **WHEN** el usuario borra la única fila con errores de un archivo Excel o CSV
- **THEN** la lista de errores queda vacía, la importación se habilita y el resultado no contiene esa fila

#### Scenario: Borrar todas las filas
- **WHEN** el usuario borra todas las filas
- **THEN** la barra de estado indica que no hay filas y la importación está deshabilitada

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
