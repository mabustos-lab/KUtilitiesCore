# Checklist manual de UI — data-wpf-localize-ui-texts

**Estado:** APROBADO. Ejecutado por el desarrollador el 2026-12-03 con una demo WPF temporal (no versionada). Informó que solo el paso 8 le pareció fallido; tras pulsar «Aceptar e Importar» lo confirmó correcto. Los demás pasos se registran como «OK» a partir de ese informe.

Prepara una aplicación WPF que abra `new ImportWizardWindow(definiciones)` con al menos un campo `int`, y que llame a `tabla.ShowExportDataDialog()`. Ten a mano un CSV con valores no numéricos en ese campo y un Excel.

| # | Paso | Esperado | Resultado |
| :--- | :--- | :--- | :--- |
| 1 | Abrir el asistente | Título «Asistente de Importación de Datos»; etiquetas, pestañas, columnas y botones en español, con acentos correctos |OK |
| 2 | Pie de la ventana | «Filas cargadas: 0», y el número con formato tras cargar |OK |
| 3 | Pulsar «...» | El filtro ofrece «Todos los archivos soportados», «Archivos de Texto (...)» y «Excel (...)», y filtra bien |OK |
| 4 | Elegir un CSV | «Delimitador:» con las cuatro opciones y las tres casillas |OK |
| 5 | Elegir un `.tsv` o `.psv` | Se preselecciona «Tabulación» o «Pipe (\|)» |OK |
| 6 | Elegir un Excel | «Hoja:», «Tiene encabezados», «Fila inicial:», «Fila final (0 = todas):» |OK |
| 7 | Mapeo | La opción «(Ignorar)» aparece y funciona |OK |
| 8 | Importar con errores | Aviso «Se encontraron N errores de validación.» y estado «Los datos contienen errores, favor de verificar.»; diálogo con título «Mensaje» o su encabezado y botón «Aceptar» |OK al pulsar «Aceptar e Importar». Al cargar no se validan los datos (comportamiento previo a este change) |
| 9 | Cargar un archivo bloqueado o dañado | «Error de lectura» con «Detalles técnicos» desplegable |OK |
| 10 | Mostrar una confirmación con `ConfirmAsync` | Botones «Sí» y «No» |OK |
| 11 | Exportar una tabla vacía | «No hay datos para exportar.», título «Exportación» |OK |
| 12 | Exportar con datos y sin `titleDialog` | Diálogo titulado «Guardar exportación de datos.»; luego pregunta si abrir el archivo |OK |
| 13 | Exportar con `titleDialog` propio | El diálogo usa ese título |OK |
| 14 | Responder «No» a abrir | «Archivo exportado exitosamente a:» y la ruta en la línea siguiente |OK |
| 15 | Exportar sobre un archivo abierto en Excel | «Error de E/S: ...», línea en blanco y la recomendación |OK |

## Observación fuera de alcance

El desarrollador espera que los errores se muestren al cargar y que el botón de importar quede desactivado. Es un cambio de comportamiento que se trata en un change aparte.
