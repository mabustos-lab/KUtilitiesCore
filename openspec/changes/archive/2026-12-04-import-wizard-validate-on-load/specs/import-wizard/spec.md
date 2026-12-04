# Spec Delta

## ADDED Requirements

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

### Requirement: Indicador de espera durante la carga y validación
El asistente DEBE (SHALL) mostrar un indicador de espera desde que inicia la carga hasta que termina la validación inicial, y retirarlo tanto en el éxito como en el fallo, antes de mostrar el diálogo del fallo.

#### Scenario: Archivo grande
- **WHEN** el usuario carga un archivo cuya validación tarda de forma perceptible
- **THEN** el indicador permanece hasta que los errores están señalados

#### Scenario: Carga fallida
- **WHEN** la lectura o la validación fallan
- **THEN** el indicador se retira

### Requirement: Número e indicador de error por fila
La vista previa DEBE (SHALL) mostrar en el encabezado de cada fila su número, desde 1 según los datos cargados, y en las filas con error un icono cuyo tooltip es el resumen de errores de la fila. La lista de errores DEBE usar la misma numeración.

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

## MODIFIED Requirements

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

### Requirement: Paridad de front-ends sobre la capa compartida
Los asistentes de WinForms y WPF DEBEN (MUST) cumplir todos los requisitos de esta especificación consumiendo la misma capa de orquestación compartida, de modo que el comportamiento observable sea idéntico en ambas plataformas.

#### Scenario: Flujo equivalente en ambos front-ends
- **WHEN** se ejecuta el mismo flujo de carga, mapeo, validación e importación en ambos asistentes
- **THEN** los estados intermedios y el resultado observable son equivalentes en ambas plataformas

#### Scenario: El asistente WinForms conserva su comportamiento
- **WHEN** se ejecuta la suite de pruebas del asistente WinForms
- **THEN** todas las pruebas pasan, cambiando solo las expectativas que describen un comportamiento que esta especificación modifica
