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
- **WHEN** se ejecuta la suite de pruebas del asistente WinForms tras delegar la orquestación en la capa compartida
- **THEN** todas las pruebas existentes pasan sin modificación de comportamiento observable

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
