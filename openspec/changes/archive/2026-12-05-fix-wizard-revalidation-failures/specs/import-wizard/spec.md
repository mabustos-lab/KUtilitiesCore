# Spec Delta

## ADDED Requirements

### Requirement: Borrado de filas en la vista previa
Los asistentes WinForms y WPF DEBEN (SHALL) permitir borrar filas de la vista previa; tras borrar, revalidan solos y actualizan marcas, lista de errores, mensaje de estado y botón de importar. Las filas borradas no se importan.

#### Scenario: Borrar la fila con errores
- **WHEN** el usuario borra la única fila con errores de un archivo Excel o CSV
- **THEN** la lista de errores queda vacía, la importación se habilita y el resultado no contiene esa fila

#### Scenario: Borrar todas las filas
- **WHEN** el usuario borra todas las filas
- **THEN** la barra de estado indica que no hay filas y la importación está deshabilitada

### Requirement: Aviso de un fallo en segundo plano
Cuando la revalidación diferida falla, ambos asistentes DEBEN (MUST) dejar el aviso persistente de error inesperado en la barra de estado y deshabilitar la importación, sin mostrar diálogos por sí solos ni cerrarse. El aviso DEBE (MUST) poder pulsarse para abrir el diálogo de detalle del último fallo, y DEBE (MUST) dejar de poder pulsarse cuando otro estado lo sustituye.

#### Scenario: Editar una celda con una regla que lanza
- **WHEN** el usuario edita una celda y la regla lanza durante la revalidación diferida
- **THEN** el asistente sigue abierto, muestra el aviso en la barra de estado e indica que se puede pulsar, y no abre ningún diálogo

#### Scenario: Ediciones sucesivas que siguen fallando
- **WHEN** el usuario edita varias veces mientras la regla sigue lanzando
- **THEN** el aviso se mantiene y no aparece ningún diálogo

#### Scenario: Pulsar el aviso
- **WHEN** el usuario pulsa el aviso de un fallo en segundo plano
- **THEN** se abre el diálogo de error crítico con el mensaje de la excepción del último fallo, y el aviso se mantiene

#### Scenario: Recuperación tras el fallo
- **WHEN** una revalidación posterior termina sin excepción, o el usuario vuelve a cargar o quita el archivo
- **THEN** la barra de estado muestra el estado nuevo y ya no ofrece el detalle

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
- **WHEN** una revalidación que el usuario no pidió (diferida o la inmediata tras editar en un formulario derivado) lanza una excepción
- **THEN** el aviso es «Error crítico en la importación. Haga clic para ver el detalle.»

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
