# Design

## Context

Ver `proposal.md`. Estado observado:

- `ImportWizardController.OnDebounceElapsed` llama a `Revalidate()` sin `try`. `ValidateAfterLoad` ya tiene la ruta de limpieza (`DiscardResult`, `ClearPartialMarks`, `ClearRowErrors`, `ValidationFailed`).
- `ImportWizardForm.ImportData`/`RevalidateAfterEdit` y `ImportWizardViewModel.ImportData`/`Revalidate` ya capturan.
- `ExcelSourceReader` llama a `AcceptChanges()`: una fila borrada sigue en `Rows` con estado `Deleted` y cualquier lectura de sus valores lanza. El lector CSV no acepta cambios: la fila sale de `Rows`.
- Recorren `table.Rows` leyendo o escribiendo: `ImportManager.ReadData`/`ValidateRow`, `UpdateRowErrorFlags` y `ClearPartialMarks`.

## Goals / Non-Goals

**Goals:** que ni el borrado de filas ni una regla que lanza rompan el asistente, con la lógica en las capas sin UI.

**Non-Goals:** cambiar el contrato de las operaciones explícitas, deshacer borrados o rediseñar el debounce.

## Decisions

### D1. Las filas borradas se omiten al leer
`ImportManager.ReadData(DataTable)` salta las filas `Deleted`. `_RowIndex` sigue siendo la posición en `rawData.Rows`, así `ValidateRow` encuentra su fila cruda y el número del error coincide con el encabezado de ambas vistas (`Rows.IndexOf + 1`). `UpdateRowErrorFlags` y `ClearPartialMarks` también las saltan.

- Descartado: `AcceptChanges()` antes de validar: modifica el estado de una tabla del llamador.
- Descartado: prohibir borrar (decisión del desarrollador).

### D2. El orquestador observa `DataTable.RowDeleted`
Al adoptar una tabla se suscribe y llama a `ScheduleSilentRevalidation()`; se desuscribe en `Reset`, al adoptar otra y en `Dispose` (la tabla es del llamador y puede sobrevivir al asistente). Cubre ambas vistas y los borrados por código sin eventos de control. Sin temporizador inyectado no revalida, igual que con las ediciones.

- Descartado: `UserDeletedRow` de WinForms y un equivalente en WPF: duplica lógica y `DataGrid` no ofrece un evento posterior al borrado.

### D3. `ActiveRowCount`
```csharp
/// <summary>Número de filas cargadas que no se han borrado; cero sin datos.</summary>
public int ActiveRowCount { get; }
```
Lo usan `CanImport`, `ValidateAfterLoad`, `OnDebounceElapsed` y las guardas «sin filas» de ambas vistas. El contador «Filas cargadas» no cambia: describe la carga.

Sin filas vigentes, el debounce deja `_isValidated = false`, descarta resultado y errores y dispara `ErrorsChanged` siempre (la vista necesita refrescar el botón aunque no hubiera errores). `Revalidate()` e `Import()` explícitos conservan su comportamiento con datos vacíos.

### D4. Un solo canal de fallo
```csharp
/// <summary>Inicializa los argumentos indicando si la validación era diferida.</summary>
public ValidationFailedEventArgs(Exception exception, bool isBackground);

/// <summary>Indica que falló una revalidación diferida, no una carga.</summary>
public bool IsBackground { get; }
```
La limpieza de `ValidateAfterLoad` se extrae a un método privado que usa también el debounce, y además pone `_isValidated = false`. Todo ocurre en el hilo del temporizador, que es el de interfaz.

- Descartado: un evento nuevo: obligaría a suscribir dos para enterarse de cualquier fallo.
- Descartado: capturar en `Revalidate()`: cambiaría el contrato de las llamadas explícitas.

### D5. Vistas
Con `IsBackground`, el manejador de `ValidationFailed` marca el error crítico, actualiza barra de estado y botón y no abre diálogo. WinForms además invalida `dgvPreview` para borrar las marcas; WPF ya repinta al notificar `RowErrors`.

### D6. Detalle al pulsar el aviso
Cada vista guarda la excepción del último fallo en segundo plano y, mientras exista, muestra el aviso como enlace con un texto propio: «Error crítico en la importación. Haga clic para ver el detalle.». Al pulsarlo abre el mismo diálogo que un fallo de validación al cargar. La excepción se olvida cuando otro estado sustituye al aviso: validación correcta, nueva carga, error de lectura, otro error crítico o archivo vacío.

- WPF: `ImportWizardViewModel` expone `HasErrorDetail` y `ShowErrorDetailCommand` (`ShowErrorDetail`/`CanShowErrorDetail`); la ventana cambia el texto plano por un `Hyperlink` enlazado al comando.
- WinForms: `tsslWarning.IsLink` y su evento `Click`, suscrito en el constructor; no se edita `*.Designer.cs` del formulario.
- WinForms: `RevalidateAfterEdit` (protegido virtual, sin llamadores en la librería) trata su excepción igual que el debounce, para que un formulario derivado no quede con un aviso sin detalle.
- El texto nuevo tiene una longitud parecida al actual: un `ToolStripStatusLabel` que no cabe en la barra deja de mostrarse.
- Descartado: abrir el diálogo solo al fallar: interrumpe cada edición mientras la regla siga lanzando.
- Descartado: escribir el mensaje de la excepción en la barra: puede ser largo o de varias líneas.
- Descartado: que el orquestador guarde la última excepción: ya la entrega el evento y solo la necesitan las vistas.

## Reutilización

| Componente | Opción | Motivo |
| :--- | :--- | :--- |
| Ruta de limpieza de la validación fallida | Extraer la existente | Evita una segunda copia |
| Debounce | `ScheduleSilentRevalidation` | Ya coalesce ráfagas |
| Textos de estado | Uno nuevo en el `.resx` de cada vista | El actual no dice que se puede pulsar |
| Diálogo de detalle | `NotifyCriticalError` (WPF) y `ShowMessage` (WinForms) | Mismo diálogo que un fallo al cargar |

## Risks / Trade-offs

- [El diálogo muestra el mensaje de la excepción, que un usuario común puede no entender] → Depende de cómo lo redacte la regla que falla; la vista no puede mejorarlo.
- [Borrar es irreversible dentro del asistente] → Recargar el archivo restaura los datos.
- [Escribir `_HasError` y borrar cambian el estado de filas del llamador] → La adopción sin clonación ya es el contrato.
