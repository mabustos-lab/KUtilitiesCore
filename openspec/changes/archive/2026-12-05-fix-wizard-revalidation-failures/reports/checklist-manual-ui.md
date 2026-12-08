# Checklist manual de UI: borrado de filas y fallo en segundo plano

Lo ejecuta el desarrollador en **ambos** asistentes, con CSV y con Excel. Anota ✅, ❌ u observaciones en cada columna.

## Preparación

Demo temporal fuera del repositorio (puede borrarse al reiniciar o limpiar temporales):

```powershell
& "C:\Users\Mike\AppData\Local\Temp\claude\s\635995981606\scratchpad\demo\bin\Debug\net10.0-windows\Demo.exe"
```

El menú abre cada asistente y la carpeta con `borrar.csv` y `borrar.xlsx`. Al cerrar un asistente muestra las filas del resultado.

- Campos: `Nombre` (texto) y `Edad` (entero, mayor o igual a 18). Una `Edad` de 99 hace que la regla lance una excepción.
- Filas de ambos archivos: 1 Ana 30, 2 Luis `abc`, 3 Eva 15, 4 Juan 40, 5 Rosa 22 (errores en las filas 2 y 3).
- Para borrar: seleccionar la fila completa por su encabezado y pulsar Supr. Varias: Ctrl o Mayús + clic en los encabezados.
- Esperar alrededor de medio segundo tras cada borrado o edición.

**Numeración esperada tras borrar:** en Excel las filas restantes conservan su número (la fila borrada sigue contando); en CSV se renumeran. En ambos casos el número de la lista de errores coincide con el del encabezado.

## Borrar una fila

| # | Paso | Resultado esperado | WPF CSV | WPF Excel | WinForms CSV | WinForms Excel |
|---|---|---|---|---|---|---|
| 1 | Cargar el archivo | «Los datos contienen 2 errores; corrija las celdas o el mapeo.»; importar deshabilitado | | | | |
| 2 | Borrar la fila de Luis | Desaparece sin diálogos; el aviso pasa a 1 error; queda un solo error en la lista | | | | |
| 3 | Comparar el número de Eva en el encabezado y en la lista de errores | Coinciden: 2 en CSV, 3 en Excel | | | | |
| 4 | Borrar la fila de Eva | Sin errores ni aviso; importar habilitado | | | | |
| 5 | Importar y cerrar el asistente | Mensaje de éxito; el resultado tiene 3 filas: Ana, Juan, Rosa | | | | |

## Borrar varias filas y con el filtro de errores

| # | Paso | Resultado esperado | WPF CSV | WPF Excel | WinForms CSV | WinForms Excel |
|---|---|---|---|---|---|---|
| 6 | Recargar; seleccionar Luis y Eva a la vez y pulsar Supr | Sin errores; importar habilitado | | | | |
| 7 | Recargar; activar «Mostrar solo filas con errores» y borrar Luis | Queda Eva en la vista filtrada; 1 error | | | | |
| 8 | Borrar Eva con el filtro activo | Vista filtrada vacía; sin errores; importar habilitado | | | | |
| 9 | Desactivar el filtro | Se ven Ana, Juan y Rosa, con iconos y números correctos | | | | |

## Borrar todas las filas

| # | Paso | Resultado esperado | WPF CSV | WPF Excel | WinForms CSV | WinForms Excel |
|---|---|---|---|---|---|---|
| 10 | Recargar; seleccionar todas las filas y pulsar Supr | «El archivo no contiene filas para importar.»; lista de errores vacía; importar deshabilitado; sin diálogos ni cierre | | | | |
| 11 | Mirar el contador | «Filas cargadas» no cambia (describe la carga) | | | | |
| 12 | Recargar | Vuelven las 5 filas y los 2 errores | | | | |

## Regla que lanza al editar

| # | Paso | Resultado esperado | WPF CSV | WPF Excel | WinForms CSV | WinForms Excel |
|---|---|---|---|---|---|---|
| 13 | Editar la `Edad` de Ana a `99` y salir de la celda | El asistente sigue abierto, sin diálogo; «Error crítico en la importación. Haga clic para ver el detalle.» con aspecto de enlace y entero en la barra; importar deshabilitado; sin marcas, iconos ni lista de errores | | | | |
| 14 | Editar otra celda (por ejemplo, el nombre de Juan) | El aviso se mantiene y no aparece ningún diálogo | | | | |
| 15 | Devolver la `Edad` de Ana a `30` | Vuelven el aviso de 2 errores y las marcas | | | | |
| 16 | Poner otra vez `99` en Ana y después borrar esa fila | Se recupera: el aviso crítico desaparece y quedan los 2 errores de Luis y Eva | | | | |
| 17 | Recargar, poner `99` en Ana y hacer clic en el aviso | Se abre el diálogo de error crítico con «Fallo provocado: Edad = 99.»; al cerrarlo, el aviso sigue ahí y se puede volver a abrir | | | | |
| 18 | Devolver `30` a Ana y hacer clic en el aviso de 2 errores | Ya no es un enlace y no se abre nada | | | | |
| 19 | Poner `99` en Ana y recargar el archivo | El enlace desaparece; vuelven las 5 filas y los 2 errores | | | | |
| 20 | Reducir la ventana a lo ancho con el aviso de enlace visible | Anotar si el texto se corta o deja de verse | | | | |

Los pasos 13 a 20 son los que hay que repetir tras añadir el detalle al hacer clic (tarea 4.10).

## Resultado

- Fecha: 2026-12-04 (ejecutado por el desarrollador)
- Resultado global informado: ningún error crítico. No se anotaron marcas paso a paso ni un resultado separado por asistente.
- Observaciones (sobre los ejemplos con Excel):
  1. Paso 2, WinForms con Excel: tras borrar una fila, las restantes conservan su número (quedan 4 filas y el mayor sigue siendo 5); con CSV se renumeran. Coincide con la numeración esperada descrita arriba y con `design.md` (D1).
  2. Fallo en segundo plano: el aviso no permite a un usuario común saber qué causó el problema. Decidido (2026-12-04): el aviso abre el detalle al hacer clic (`design.md`, D6).

### Repetición de los pasos 13 a 20

- Fecha: 2026-12-05 (ejecutado por el desarrollador).
- Resultado global informado: todo correcto. No se anotaron marcas paso a paso ni un resultado separado por asistente.
