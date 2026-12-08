# Proposal

## Why

La revisión adversarial de `fix-wizard-revalidation-failures` (archivado el 2026-12-05, PR 139) dejó tres seguimientos sin abordar (`docs/PLAN.md`):

- **H6.** En WinForms el detalle de un fallo en segundo plano solo se abre pulsando el aviso de la barra de estado con el ratón. Un `ToolStripStatusLabel` no recibe el foco del teclado. Con la ventana estrecha el aviso se recorta (medido el 2026-12-07: no se oculta, como se supuso al proponer).
- **H7.** La validación y sus notificaciones comparten el mismo `try`. Si un manejador de `ErrorsChanged` lanza durante la revalidación diferida o la posterior a la carga, el fallo se presenta como el de una regla: se descartan el resultado y las marcas aunque la validación terminó bien. Si lanza de nuevo al limpiar, o lanza un manejador de `ValidationFailed`, la excepción sale al `Tick` del temporizador con el estado a medio limpiar. Las vistas repiten el disfraz: capturan todo lo que sale de `Revalidate()`.
- **H8.** Al borrar una fila con marcas en una tabla de Excel (filas aceptadas), la fila queda en `Rows` con estado `Deleted` y conserva sus marcas: `table.HasErrors` y `table.GetErrors()` del llamador siguen señalándola. Nada la limpia después, porque la lectura y la limpieza saltan las filas borradas. Comprobado con un script el 2026-12-05.

## What Changes

- **H6 (decisión del desarrollador, 2026-12-05, ajustada el 2026-12-07: atajo y tooltip).** Mientras haya un fallo en segundo plano, **Ctrl+D** abre su detalle en ambos asistentes; sin fallo, el atajo no hace nada. El texto del aviso lo menciona. En WinForms el aviso muestra además su texto completo como tooltip.
- **H7 (decisión del desarrollador, 2026-12-05: propagar sin disfrazar).** Solo la lectura del origen y la validación se protegen. Los eventos se disparan después, con el estado ya completo. La excepción de un suscriptor llega a quien disparó el evento: el llamador o, en la revalidación diferida, el manejador de excepciones no controladas de la interfaz. Nunca se presenta como fallo de lectura ni de una regla.
- **H7.** Nuevo método público `ImportWizardController.RevalidateSilently()`: revalida en el acto y notifica el fallo de una regla con `ValidationFailed` (`IsBackground`) en lugar de propagarlo. Las revalidaciones silenciosas de las vistas (`ImportWizardForm.RevalidateAfterEdit` y `ImportWizardViewModel.Revalidate`) lo usan y dejan de capturar excepciones.
- **H8 (decisión del desarrollador, 2026-12-05: en ambas capas).** Una fila borrada pierde sus marcas de error. El asistente las retira al recibir el borrado, sin esperar a la revalidación diferida y aunque no tenga temporizador. `ImportManager.ReadData(DataTable)` retira también las de las filas borradas que encuentra al leer.

## Capabilities

### New Capabilities
- Ninguna.

### Modified Capabilities
- `single-source-import`: las filas borradas tampoco conservan las marcas que tenían.
- `import-wizard-core`: marcas retiradas al borrar, excepciones de los suscriptores y revalidación silenciosa a petición del consumidor.
- `import-wizard`: aviso de un fallo en segundo plano accesible por teclado y que no se oculta; revalidación silenciosa del ViewModel de WPF sin diálogo.

Parte del change archivado `2026-12-05-fix-wizard-revalidation-failures` y de `docs/adr/ARCHITECTURE.md` §4.4.

## Impact

| Proyecto | Cambio |
| :--- | :--- |
| `KUtilitiesCore.Data` | `ImportManager.ReadData(DataTable)` retira las marcas de las filas borradas |
| `KUtilitiesCore.Data.Wizard` | Lectura y validación separadas de las notificaciones; `RevalidateSilently()`; marcas retiradas en `RowDeleted` |
| `KUtilitiesCore.Data.Win` | Atajo Ctrl+D, tooltip del aviso, `RevalidateAfterEdit` sin captura, texto nuevo en `Resources.resx` |
| `KUtilitiesCore.Data.WPF` | `KeyBinding` Ctrl+D, `Revalidate()` sin captura ni diálogo, texto nuevo en `Strings.resx` |

- No se tocan `DataAccess`, `Dal`, `Logger`, `Encryption`, `MVVM` ni `GitHubUpdater`: no participan en el asistente. `MVVM` solo se usa a través del comando existente `ShowErrorDetailCommand`.
- **API pública:** una adición (`ImportWizardController.RevalidateSilently()`). Sin cambios de firma.
- **Comportamiento observable (va a las notas de una versión mayor, como el resto de cambios del asistente pendientes en `docs/PLAN.md`):**
  - Un manejador de `LoadCompleted`, `ErrorsChanged` o `ValidationFailed` que lanza ya no produce `LoadFailed` ni `ValidationFailed`: su excepción sale de `Load`/`LoadAsync`, de `RevalidateSilently()` o del temporizador.
  - `ImportWizardViewModel.Revalidate()` ya no abre el diálogo de error crítico cuando una regla lanza: deja el aviso con detalle, como la revalidación diferida (su XML doc ya promete «sin diálogos»; confirmado por el desarrollador el 2026-12-07).
  - Una sobrescritura de `OnProcessImportFinished` que lanza durante `RevalidateAfterEdit` ya no se presenta como error crítico: se propaga.
  - `RevalidateAfterEdit` sin filas vigentes ya no deja en la lista el error general de «sin datos»: descarta la validación, como la revalidación diferida.
  - Al recargar con errores previos, `ErrorsChanged` se dispara una sola vez, después de `LoadCompleted` (antes se disparaba también al adoptar la tabla). Si el manejador de `LoadCompleted` lanza, ese aviso no llega.
  - Un fallo al adoptar la tabla leída (p. ej. una columna `_HasError` calculada por una expresión) ya no produce `LoadFailed`: sale de `Load`/`LoadAsync`.
  - El texto del aviso cambia a «Error crítico en la importación. Haga clic o pulse Ctrl+D para ver el detalle.».
  - Las filas borradas de la tabla del llamador quedan sin marcas.
- Sin dependencias nuevas. Sin cambios en `*.Designer.cs`.

## Limitaciones conocidas (menores de la revisión adversarial, 2026-12-07)

- `ActiveDefinitionsResolver` y los eventos de la `DataTable` del llamador se ejecutan dentro de la validación: su excepción se notifica como fallo de una regla, y la limpieza posterior puede volver a lanzar.
- Sin temporizador, la fila borrada pierde sus marcas, pero `RowErrors` conserva su entrada hasta la siguiente validación (**SUPUESTO**: ninguna vista de la librería usa el controlador sin temporizador).
- Ctrl+D con el foco en una celda en edición y el `KeyBinding` de WPF solo se verifican con el checklist manual.

## Fuera de alcance

- La importación explícita (`Import()` desde las vistas): conserva su contrato de «proceso abortado sin resultado» ante cualquier excepción, incluida la de un manejador de `ImportCompleted`.
- `LoadFailed`: sus manejadores ya se ejecutan fuera de cualquier captura.
- Lectores de pantalla y automatización de UI sobre la barra de estado (`P-07`).
- Recuperar una fila borrada con `RejectChanges()` o vaciar la tabla con `DataTable.Clear()` mientras el asistente la usa (no soportado desde `fix-wizard-revalidation-failures`).
- Ancho del número de fila en WinForms a 125-150 % de escala (pendiente aparte en `docs/PLAN.md`).
