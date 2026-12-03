# Checklist manual de UI: `wpf-import-wizard`

- Redactado por el agente el 2026-12-03; **lo ejecuta el desarrollador**.
- Alcance: `ImportWizardWindow`, diálogo de mensajes y `Exporter` de `KUtilitiesCore.Data.WPF`.
- Código probado: rama `feature/resolve-open-questions`, sobre `46f999c` (sin cambios de código respecto de ese commit).
- Anfitrión: aplicación temporal `WizardDemo` (fuera del repositorio) con tres campos: «Nombre completo» (texto, obligatorio), «Edad de la persona» (entero, obligatorio) y «Fecha de alta» (fecha, admite vacío). Archivos en su carpeta `muestras`.

Marcar cada punto con `[x]` si se cumple; si no, dejarlo sin marcar y anotar lo observado.

## Carga y mapeo

- [x] 1. «Abrir asistente» muestra la ventana «Asistente de Importación de Datos» centrada sobre la demo, con archivo, mapeo, pestañas de datos y errores, botones y barra de estado.
- [x] 2. El botón «...» abre el diálogo nativo; al elegir `correcto.csv` aparece la configuración de CSV.
- [x] 3. «Cargar» muestra 3 filas en la vista previa, «Filas cargadas: 3» y las tres columnas mapeadas con sus nombres visibles. La columna interna `_HasError` no se ve.
- [x] 4. Con `punto-y-coma.csv`, al cambiar el separador y recargar, las columnas se separan bien. Tras cambiar una opción y antes de recargar, no permite importar.
- [x] 5. Con un `.xlsx` (crear uno con «Exportar muestra») aparece la configuración de Excel y la carga muestra sus datos.
- [x] 6. Pulsar «Cargar» dos veces seguidas no duplica filas ni produce errores.

## Errores de validación

- [x] 7. Con `con-errores.csv`, las celdas con error quedan señaladas en la vista previa.
- [x] 8. La pestaña «Errores de Validación» lista fila, nombre visible del campo y mensaje.
- [x] 9. «Mostrar solo filas con errores.» deja solo las filas con error; al desmarcarlo vuelven todas.
- [x] 10. Con el filtro activo, corregir una celda y salir de ella: tras un instante la fila desaparece del filtro, sin abrir diálogos.
- [x] 11. Con errores pendientes, «Aceptar e Importar» no entrega un resultado (anotar qué se observa).

## Importación y cierre

- [x] 12. Con datos correctos, «Aceptar e Importar» cierra la ventana; la demo muestra `DialogResult = True`, 3 filas y columnas `String`, `Int32`, `DateTime`, sin `_RowIndex`, `_IsValid` ni `_HasError`.
- [x] 13. Editar una celda y pulsar «Aceptar e Importar» **sin salir de la celda**: el resultado contiene el valor editado.
- [x] 14. «Cancelar» cierra la ventana; la demo muestra `DialogResult = False`.

## Mensajes

- [x] 15. Cargar `roto.xlsx` muestra el diálogo propio con encabezado, mensaje, icono y una sección desplegable de detalles técnicos (no un `MessageBox` ni un diálogo de WinForms).
- [x] 16. Un mensaje sin detalles (por ejemplo, el resultado de una importación) no muestra la sección desplegable vacía.

## Exportación

- [x] 17. «Exportar muestra» abre el diálogo «Guardar como» nativo con un nombre por defecto que incluye fecha y hora.
- [x] 18. Guardar como `.xlsx` y como `.csv` genera archivos que se abren con los datos correctos.
- [x] 19. «Exportar vacia» muestra el aviso «No hay datos para exportar.» y no abre el diálogo de guardado.

## Ventana

- [x] 20. Al redimensionar o maximizar, las rejillas crecen y los botones siguen visibles.

## Resultado

- Ejecutado por: el desarrollador. Fecha: 2026-12-03
- Estado: APROBADO
- Observaciones: ninguna. El desarrollador informó «todo se cumple»; no aportó capturas ni notas por punto.
