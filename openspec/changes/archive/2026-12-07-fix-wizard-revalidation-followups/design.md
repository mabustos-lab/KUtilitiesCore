# Design

## Context

Ver `proposal.md`. Estado observado (2026-12-05, `Dev-NET10` en `0bf5459`):

- `ImportWizardController.Revalidate()` ejecuta la validación y dispara `ErrorsChanged` en el mismo cuerpo. `RevalidateReportingFailure` (debounce y validación tras la carga) envuelve todo `Revalidate()` en un `try`: la excepción de un suscriptor entra en la ruta de fallo de regla, que limpia (`DiscardResult`, `ClearPartialMarks`) y vuelve a disparar `ErrorsChanged` (vía `ClearRowErrors`) y `ValidationFailed` **dentro del `catch`**.
- `Load`/`LoadAsync` llaman a `AdoptLoadedTable` dentro del `try` de la lectura; `AdoptLoadedTable` dispara `ErrorsChanged` (si había errores) y `LoadCompleted`. Un suscriptor que lanza produce `LoadFailed`.
- `WinFormsDebounceTimer.Elapsed` es `System.Windows.Forms.Timer.Tick`: una excepción que sale de `OnDebounceElapsed` llega a `Application.ThreadException`.
- `ImportWizardForm.RevalidateAfterEdit` (protegido virtual, sin llamadores en la librería) y `ImportWizardViewModel.Revalidate()` (público, sin llamadores en la librería) capturan todo lo que sale de `_controller.Revalidate()`. El ViewModel además abre el diálogo de error crítico, aunque su XML doc promete «sin diálogos».
- `tsslWarning` es un `ToolStripStatusLabel` sin `Spring`; `statusStrip1.ShowItemToolTips` vale `false` (por omisión). Su `Click` abre el detalle (D6 del change anterior).
- Comprobado con un script (`DataTable` de .NET 10): tras `AcceptChanges()` y `Delete()`, la fila `Deleted` conserva `HasErrors`, y `table.HasErrors` y `GetErrors()` la cuentan. `DataRow.ClearErrors()` funciona en esa fila, también dentro de `RowDeleted`. Una fila `Added` borrada sale de `Rows` (queda `Detached`) y ya no cuenta en `table.HasErrors`.
- `ImportManager.ReadData(DataTable)` salta las filas `Deleted`; `ValidateRow` solo limpia las filas que valida.

## Goals / Non-Goals

**Goals:** que un fallo del consumidor no se confunda con uno de los datos, que el detalle de un fallo se alcance sin ratón y que la tabla del llamador no conserve marcas de filas borradas.

**Non-Goals:** capturar o registrar las excepciones de los suscriptores; cambiar el contrato de `Import()`, `Revalidate()` explícito o `LoadFailed`; editar `*.Designer.cs`; accesibilidad con lectores de pantalla.

## Decisions

### D1. Validación y notificación separadas (H7)

`Revalidate()` se divide en un paso privado sin eventos (mapeo, lectura, validación, banderas, resultado, lista de errores, `_isValidated`) y la notificación posterior:

```text
Revalidate():          RunPipeline()  →  ErrorsChanged
ReportingFailure():    try { RunPipeline() } catch (regla) { limpieza sin eventos; failure = ex }
                       →  ErrorsChanged (si cambió la lista)  →  ValidationFailed (si failure)
Load/LoadAsync():      try { reader.ReadData[Async]() } catch → LoadFailed
                       →  AdoptLoadedTable (estado + ErrorsChanged + LoadCompleted)  →  ValidateAfterLoad
```

- La limpieza del fallo se hace sin eventos y las notificaciones conservan su orden actual (`ErrorsChanged` y después `ValidationFailed`), ya fuera del `try`.
- Una excepción de un suscriptor sale de quien disparó el evento: `Load`/`LoadAsync` (el `finally` apaga `IsLoading`), `Revalidate()`, `RevalidateSilently()` o `OnDebounceElapsed` (y de ahí al `Tick`). Si lanza el suscriptor de `ErrorsChanged` en la ruta de fallo, `ValidationFailed` no se dispara, pero el estado ya está limpio.
- **SUPUESTO:** `LoadCompleted` entra en la misma regla, aunque H7 solo nombra `ErrorsChanged` y `ValidationFailed`: comparte el `try` con la lectura y separarlo solo para `ErrorsChanged` cambiaría el orden de los eventos. Queda dentro de la política elegida por el desarrollador («propagar sin disfrazar»).
- Descartado: capturar y notificar las excepciones de los suscriptores (marca nueva o evento nuevo) y capturarlas y registrarlas en `Trace`. Rechazadas por el desarrollador (2026-12-05).

### D2. `RevalidateSilently()` (H7)

```csharp
/// <summary>
/// Revalida en el acto los datos cargados sin propagar el fallo de la validación: si una regla
/// lanza, descarta el resultado, retira las marcas y lo notifica con
/// <see cref="ValidationFailed"/> e <see cref="ValidationFailedEventArgs.IsBackground"/>.
/// </summary>
/// <returns>
/// <see langword="true"/> si los datos son válidos; <see langword="false"/> si hay errores, no
/// quedan filas sin borrar, no hay datos cargados o la validación falló.
/// </returns>
/// <remarks>
/// Es la revalidación de las vistas tras una edición: cancela la diferida pendiente y se comporta
/// igual que ella, también sin filas vigentes. Las excepciones de los suscriptores de los eventos
/// sí se propagan. Para que el fallo de una regla llegue al llamador, use <see cref="Revalidate"/>.
/// </remarks>
public bool RevalidateSilently();
```

`OnDebounceElapsed` pasa a delegar en el mismo cuerpo, así ambas rutas no pueden divergir. Sin datos cargados devuelve `false` sin eventos.

- Descartado: exponer `IsValidated` o una marca en la excepción para que las vistas distingan un fallo de regla del de un suscriptor: obliga a cada vista a repetir la clasificación.
- Descartado: que las vistas llamen a `ScheduleSilentRevalidation()`: retrasaría la revalidación tras editar y no funciona sin temporizador.

### D3. Vistas sin captura (H7)

- `ImportWizardForm.RevalidateAfterEdit`: `CommitPendingGridEdit`, `_controller.RevalidateSilently()` y `OnProcessImportFinished()`, sin `try`; este último se omite si una regla lanzó (corregido tras la revisión adversarial). El aviso y el detalle los pone `OnControllerValidationFailed` con `IsBackground`, como en el debounce.
- `ImportWizardViewModel.Revalidate()`: `_controller.RevalidateSilently()`, sin `try`. Deja de abrir el diálogo (pasa al aviso con detalle), porque su XML doc ya dice «sin diálogos» y así coincide con WinForms. Confirmado por el desarrollador (2026-12-07).
- `ImportData` (ambas vistas) no cambia: la importación explícita conserva «proceso abortado sin resultado».

### D4. Retirar las marcas de las filas borradas (H8)

- `ImportWizardController.OnLoadedRowDeleted`: `e.Row.ClearErrors()` y después `ScheduleSilentRevalidation()`. La columna `_HasError` de una fila borrada no se puede escribir y las vistas filtradas usan `CurrentRows`, así que no hace falta.
- `ImportManager.ReadData(DataTable)`: al saltar una fila `Deleted`, llama a `ClearErrors()`. Cubre al consumidor directo y la carga de una tabla que ya trae filas borradas con marcas.
- Las filas `Added` borradas salen de la tabla: no se tocan (dejan de contar en `table.HasErrors`).
- Descartado: `AcceptChanges()` o `RejectChanges()` sobre la tabla del llamador (decisión del change anterior).

### D5. Atajo Ctrl+D y tooltip del aviso (H6)

- El atajo es **Ctrl+D** («detalle»): no lo usan `DataGridView` ni `DataGrid` por omisión. Confirmado por el desarrollador (2026-12-07).
- WinForms: `ProcessCmdKey` del formulario abre el detalle si `keyData == (Keys.Control | Keys.D)` y hay `_backgroundFailure`, y devuelve `true`; si no, delega en la base (la pulsación sigue su curso). Funciona aunque el foco esté en una celda en edición, porque el formulario ve la tecla antes que el control.
- WinForms, en el constructor (sin tocar `*.Designer.cs`): `statusStrip1.ShowItemToolTips = true` y `tsslWarning.TextChanged` copia el texto a `ToolTipText`, así cubre todas las rutas que cambian el aviso.
- Descartado `tsslWarning.Spring` (decisión del desarrollador, 2026-12-07): se midió que, sin él, la `StatusStrip` (sin `SizingGrip`) ya recorta el aviso en lugar de quitarlo de la barra (`Placement == Main` desde 982 hasta 150 px de ancho), y con él se ve casi igual.
- WPF: `KeyBinding` Ctrl+D en `ImportWizardWindow` enlazado a `ShowErrorDetailCommand` (su `CanExecute` ya es `HasErrorDetail`). El `Hyperlink` existente ya es alcanzable con el tabulador (**SUPUESTO**, se comprueba en el checklist).
- Un texto en cada `.resx` cambia a «Error crítico en la importación. Haga clic o pulse Ctrl+D para ver el detalle.». El atajo va dentro del texto traducible (no se concatena).
- Descartado por el desarrollador: botón «Ver detalle» creado por código y fila «General» en la lista de errores.

## Texto propuesto para `docs/adr/ARCHITECTURE.md` §4.4 (aplicar solo con aprobación)

Sustituir la viñeta de las filas borradas por:

> - La importación ignora las filas borradas de la tabla adoptada, pendientes de aceptar o ya retiradas: no se mapean, no se validan, no reciben marcas ni llegan al resultado; el índice de un error sigue siendo la posición de su fila en la tabla. Una fila borrada pierde las marcas que tenía: al borrarse, si la observa `ImportWizardController`, y al leerse con `ImportManager.ReadData`. Se descartó llamar a `AcceptChanges()` porque modifica el estado de una tabla del llamador.

Añadir al final de §4.4:

> - `ImportWizardController` protege solo la lectura del origen y la validación; dispara sus eventos con el estado ya completo. La excepción de un suscriptor llega a quien disparó el evento (el llamador o, en la revalidación diferida, el temporizador de la interfaz) y nunca se notifica como `LoadFailed` ni como `ValidationFailed`.
> - `RevalidateSilently()` es la revalidación inmediata de las vistas: el fallo de una regla se notifica con `ValidationFailed` e `IsBackground`, igual que en la diferida. El detalle de ese fallo se abre pulsando el aviso o con Ctrl+D en ambos asistentes.

## Reutilización

| Componente | Opción | Motivo |
| :--- | :--- | :--- |
| Revalidación silenciosa | Extraer el cuerpo de `OnDebounceElapsed` | Una sola ruta para debounce y vistas |
| Limpieza del fallo | La existente (`DiscardResult`, `ClearPartialMarks`), sin eventos | Evita otra copia |
| Diálogo de detalle | `ShowCriticalErrorDetail` (WinForms) y `ShowErrorDetailCommand` (WPF) | Mismo diálogo que al pulsar el aviso |
| Observación del borrado | Suscripción existente a `RowDeleted` | Ya se desuscribe en `Reset`, recarga y `Dispose` |

## Risks / Trade-offs

- [Un error en un manejador de la aplicación consumidora ahora cierra la aplicación o llega a su manejador global en lugar de mostrarse como «Error crítico»] → Es la política elegida; se documenta en las notas de una versión mayor y en el XML doc de los eventos.
- [Un error de la propia librería en sus manejadores (vistas) tampoco se disfraza] → Las pruebas de vista cubren los manejadores; el checklist repite los flujos de fallo.
- [Ctrl+D puede chocar con un atajo del consumidor en un formulario derivado] → Solo se consume con un fallo en segundo plano; en otro caso la tecla sigue su curso.
- [Con la ventana estrecha el texto largo se recorta] → El tooltip muestra el texto completo y el atajo funciona sin verlo.
- [`ImportWizardViewModel.Revalidate()` deja de abrir el diálogo] → Cambio observable para quien lo llame; va en las notas.

## Migration Plan

Sin migración de datos. Las notas de la versión mayor (pendiente en `docs/PLAN.md`) recogen los cambios observables de `proposal.md`. Para volver atrás basta revertir el commit.
