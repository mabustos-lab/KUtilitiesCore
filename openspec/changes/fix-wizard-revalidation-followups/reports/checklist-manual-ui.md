# Checklist manual de UI: fallo en segundo plano con Ctrl+D y marcas de filas borradas

Lo ejecuta el desarrollador en **ambos** asistentes, con CSV y con Excel. Anota ✅, ❌ u observaciones.

## Preparación

Demo temporal fuera del repositorio (puede borrarse al reiniciar o limpiar temporales):

```powershell
& "C:\Users\Mike\AppData\Local\Temp\claude\s\359190536474\scratchpad\demo\bin\Debug\net10.0-windows\Demo.exe"
```

El menú abre cada asistente y la carpeta con `borrar.csv` y `borrar.xlsx`. Al cerrar un asistente muestra `table.HasErrors`, las filas con marcas y las filas del resultado.

- Campos: `Nombre` (texto) y `Edad` (entero, mayor o igual a 18). Una `Edad` de 99 hace que la regla lance una excepción.
- Filas: 1 Ana 30, 2 Luis `abc`, 3 Eva 15, 4 Juan 40, 5 Rosa 22 (errores en las filas 2 y 3).
- Esperar alrededor de medio segundo tras cada borrado o edición.

## Detalle del fallo con el teclado

| # | Paso | Resultado esperado | WPF CSV | WPF Excel | WinForms CSV | WinForms Excel |
|---|---|---|---|---|---|---|
| 1 | Cargar el archivo y pulsar Ctrl+D | No se abre nada | | | | |
| 2 | Editar la `Edad` de Ana a `99` y salir de la celda | Sin diálogo; «Error crítico en la importación. Haga clic o pulse Ctrl+D para ver el detalle.»; importar deshabilitado | | | | |
| 3 | Con el foco en la vista previa, pulsar Ctrl+D | Se abre el detalle con «Fallo provocado: Edad = 99.»; al cerrarlo el aviso sigue | | | | |
| 4 | Entrar a editar una celda (sin salir) y pulsar Ctrl+D | Se abre el mismo detalle | | | | |
| 5 | Con el foco en el mapeo, pulsar Ctrl+D | Se abre el mismo detalle | | | | |
| 6 | Hacer clic en el aviso | Se abre el mismo detalle | | | | |
| 7 | Devolver `30` a Ana y pulsar Ctrl+D | Vuelven los 2 errores; Ctrl+D no abre nada | | | | |

## Aviso con poco ancho y escala

| # | Paso | Resultado esperado | WPF | WinForms |
|---|---|---|---|---|
| 8 | Con el aviso del fallo visible, estrechar la ventana al mínimo | El aviso se recorta pero sigue visible y pulsable; Ctrl+D funciona | | |
| 9 | Solo WinForms: pasar el ratón sobre el aviso recortado | Aparece el texto completo como tooltip | — | |
| 10 | Repetir 8 y 9 con la pantalla a 125 % o 150 % | Igual que a 100 % | | |
| 11 | Solo WPF: llegar al enlace del aviso con el tabulador y pulsar Intro | Recibe el foco y abre el detalle | | — |

## Marcas de las filas borradas

| # | Paso | Resultado esperado | WPF CSV | WPF Excel | WinForms CSV | WinForms Excel |
|---|---|---|---|---|---|---|
| 12 | Recargar, borrar las filas de Luis y Eva (encabezado y Supr) y cerrar el asistente | La demo muestra `table.HasErrors = False` y 0 filas con marcas | | | | |
| 13 | Recargar, borrar solo la fila de Luis y cerrar sin esperar | `table.HasErrors = True` con 1 fila con marcas (la de Eva) | | | | |

## Resultado

- Fecha: 2026-12-07 (ejecutado por el desarrollador).
- Resultado global informado: todo correcto. No se anotaron marcas paso a paso ni un resultado separado por asistente.
- Observaciones: ninguna.
