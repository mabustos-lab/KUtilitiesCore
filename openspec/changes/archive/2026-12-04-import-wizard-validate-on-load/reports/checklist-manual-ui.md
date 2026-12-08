# Checklist manual de UI: validación al cargar

Lo ejecuta el desarrollador en **ambos** asistentes. Anota ✅, ❌ u observaciones en cada columna.

## Preparación

Demo temporal fuera del repositorio (puede borrarse al reiniciar o limpiar temporales):

```powershell
& "C:\Users\Mike\AppData\Local\Temp\claude\s\012694959797\scratchpad\demo\bin\Debug\net10.0-windows\Demo.exe"
```

El menú abre cada asistente y muestra la carpeta de archivos de prueba. Campos: `Nombre` (texto) y `Edad` (entero, mayor o igual a 18).

## Errores visibles al cargar (`con_errores.csv`)

| # | Paso | Resultado esperado | WPF | WinForms |
|---|---|---|---|---|
| 1 | Pulsar «Cargar» | Sin diálogos. Marcadas `Edad` de las filas 2 y 3 y `Nombre` de la fila 4 | ✅ | ✅ |
| 2 | Mirar el aviso y el botón | «Los datos contienen 3 errores; corrija las celdas o el mapeo.» y «Aceptar e Importar» deshabilitado | ✅ | ✅ |
| 3 | Abrir «Errores de Validación» | 3 errores, en las filas 2, 3 y 4 | ✅ | ✅ |
| 4 | Activar «Mostrar solo filas con errores» | Quedan las filas 2, 3 y 4, con esos mismos números | ✅ | ✅ |
| 5 | Pasar el ratón por el icono de cada fila (con y sin filtro) | Tooltip «Campo: mensaje» de esa fila | ✅ | ✅ |
| 6 | Mirar los encabezados con la escala de pantalla habitual | Número e icono legibles, sin solaparse (en WinForms, tampoco con la flecha de fila actual) | ✅ | ✅ |
| 7 | Ordenar por una columna, si el asistente lo permite | Cada fila conserva su número, marcas e icono | ✅ | ✅ |
| 8 | Desplazar y redimensionar la ventana | Sin números ni iconos corridos o repetidos | ✅ | ✅ |

## Corrección

| # | Paso | Resultado esperado | WPF | WinForms |
|---|---|---|---|---|
| 9 | Editar `abc` a `30` y salir de la celda | Se quitan la marca y el icono de la fila 2; el aviso dice 2 errores | ✅ | ✅ |
| 10 | Dejar un solo error | Aviso en singular: «…contienen 1 error…» | ✅ | ✅ |
| 11 | Corregir el último error sin salir de la celda | El botón sigue deshabilitado hasta salir de la celda | ✅ | ✅ |
| 12 | Salir de la celda | Sin aviso ni iconos; botón habilitado; importar funciona | ✅ | ✅ |
| 13 | Cargar `otra_columna.csv` | `Edad` sin columna: filas 1 y 2 con icono, 3 errores (uno por fila y el general «Columnas requeridas sin datos: Edad.», con «-» en la columna de fila), botón deshabilitado y presentes en el filtro | ✅ | ✅ |
| 14 | Mapear `Edad` a `Anios` | Revalida solo: sin errores y botón habilitado | ✅ | ✅ |

## Estados especiales

| # | Paso | Resultado esperado | WPF | WinForms |
|---|---|---|---|---|
| 15 | Cargar `con_errores.csv` y cambiar el delimitador | «La configuración de análisis cambió: recargue los datos.»; botón deshabilitado | ✅ | ✅ |
| 16 | Con los datos obsoletos, editar una celda | El aviso de recarga no desaparece | ✅ | ✅ |
| 17 | Cargar `con_errores.csv` y después `vacio.csv` | «El archivo no contiene filas para importar.»; lista de errores vacía; botón deshabilitado | ✅ | ✅ |
| 18 | Cargar `cien_mil.csv` | Cursor de espera hasta terminar; al final se retira y el aviso indica 10000 errores | ✅ | ✅ |
| 19 | Desplazar los 100 000 registros y activar el filtro | Respuesta aceptable; números correctos hasta la fila 100000, sin recortes | ✅ | ✅ |

El fallo inesperado de la validación inicial no se puede provocar con la demo; lo cubren las pruebas automáticas.

## Resultado

- Fecha: 2026-12-03 (ejecutado por el desarrollador)
- WPF: correcto salvo la corrección por mapeo (pasos 13 y 14).
- WinForms: correcto.
- Observaciones: en WPF, tras mapear `Edad` a `Anios` en `otra_columna.csv`, seguía el mensaje «El campo 'Edad' es requerido.».
  - Causa: el `BindingGroup` de la fila del `DataGrid` de mapeo retenía la selección del `ComboBox`, que no llegaba al ViewModel. Defecto previo a este change.
  - Corrección: `UpdateSourceTrigger=PropertyChanged` en el enlace, con la prueba `MappingSelection_RevalidatesWithoutLeavingTheRow` (falló antes de corregir).
  - El desarrollador repitió los pasos 13 y 14 en WPF el 2026-12-03: funcionan. **Checklist aprobado.**

## Revisión adversarial (2026-12-04)

- Las marcas ✅ provienen de la aprobación global del desarrollador (solo señaló el fallo del paso 13 en WPF); no se anotaron paso a paso al ejecutar.
- La expectativa del paso 13 era errónea (decía 2 errores). N es el número de entradas de la lista, según la spec: 3. Las pruebas `ErrorList_*` lo comprueban en ambos asistentes; el desarrollador repitió el paso a mano el 2026-12-04 y coincide en ambos asistentes.
- Después de la aprobación cambió el código: indicador de espera antes de los diálogos, marcas tras un fallo de validación y disponibilidad durante `LoadCompleted`.

