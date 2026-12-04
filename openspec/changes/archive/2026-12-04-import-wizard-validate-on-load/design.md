# Design

## Context

- `ImportWizardController.Load`/`LoadAsync` solo adoptan la tabla; `Revalidate()` mapea y valida en silencio y se usa tras editar (debounce) y al importar.
- `CanImport` del controlador es un valor fijado al cargar (filas > 0). WPF le añade `RowErrors.Count == 0`; WinForms lo usa tal cual y solo reasigna `btnImport.Enabled` al cargar, invalidar y reiniciar.
- El mapeo activo vive en cada vista y se construye en sus manejadores de `LoadCompleted`.
- `ImportManager.RunBusinessRules` añade fallos a `ValidationErrors` sin llamar a `SetColumnError` ni invalidar la fila. Un fallo en un campo sin columna de origen tampoco marca la tabla provista.
- Coste medido de `Revalidate()` el 2026-12-03 (10 columnas, `Release`, máquina del desarrollador, medición única orientativa): 10 000 filas ≈ 0,4–0,7 s; 50 000 ≈ 1,3–2,4 s; 100 000 ≈ 2,4–2,7 s.

## Goals / Non-Goals

**Goals:** una sola regla de validación y disponibilidad en `Data.Wizard`; las vistas solo pintan.

**Non-Goals:** cambiar el contrato de afinidad de hilo; optimizar `ImportManager`.

## Decisions

### D1. El controlador valida después de `LoadCompleted`
`Load`/`LoadAsync` adoptan la tabla, notifican `LoadCompleted` y, con filas, ejecutan la validación mientras `IsLoading` sigue activo. Va después de la notificación porque las vistas arman ahí el mapeo que consume `ActiveDefinitionsResolver`.
**Rechazado:** que cada vista llame a su revalidación al cargar (duplica la regla y no protege a otros consumidores); validar dentro de la adopción (usaría el mapeo anterior).

### D2. Validación síncrona en el hilo del llamador (decisión del desarrollador)
Es la misma pausa que ya ocurre al editar e importar. `DataTable` tiene afinidad de hilo.
**Rechazado:** segundo plano (cambia el contrato de hilo y exige bloquear la edición, cancelar y copiar la tabla).

### D3. `CanImport` calculado en el controlador
```csharp
/// <summary>Indica si la importación puede ejecutarse: datos con filas, vigentes
/// y con una validación completada sin errores.</summary>
public bool CanImport { get; }
```
`ImportWizardViewModel.CanImport` pasa a devolver el del controlador. WinForms asigna `btnImport.Enabled = _controller.CanImport` también en el manejador de `ErrorsChanged`. En WPF el comando ya se refresca al notificar propiedades (`ViewModelHelperBase`).
Una sola marca interna («validado») se activa al completar `Revalidate()` y se retira al adoptar, reiniciar o interrumpirse la validación; por eso es `false` durante `LoadCompleted`.

**Rechazado:** repetir el filtro de errores en WinForms.

`ImportData` de ambas vistas conserva su guard y su diálogo: sigue siendo alcanzable por derivadas y cuando se pulsa importar con una edición sin confirmar.

### D4. Fallo de la validación inicial
```csharp
/// <summary>Se dispara si la validación posterior a la carga lanza una excepción.</summary>
/// <remarks>La carga sigue siendo exitosa; no hay resultado y la importación queda deshabilitada.</remarks>
public event EventHandler<ValidationFailedEventArgs>? ValidationFailed;

/// <summary>Argumentos del fallo de validación posterior a la carga.</summary>
public sealed class ValidationFailedEventArgs : EventArgs
{
    /// <summary>Excepción original.</summary>
    public Exception Exception { get; }
}
```
La validación va en su propio `try`, fuera del de lectura, para no presentarlo como «Error al leer el archivo». Ante el fallo: `DiscardResult`, retirar las marcas parciales de la tabla, limpiar `RowErrors` y disparar el evento. La importación se rehabilita al completar una carga o una revalidación. Ambas vistas muestran diálogo con el detalle (es un fallo inesperado, no un error de datos) y el aviso persistente. La ruta del debounce no cambia.
**Rechazado:** reutilizar `LoadFailed` (mensaje engañoso); dejar propagar la excepción (`Load` hoy no propaga).

El hook `OnProcessImportFinished` de WinForms no se invoca en la validación inicial: no hubo proceso de importación.

### D5. Pintado en `ImportManager`
- `RunBusinessRules` pinta cada fallo en la celda de la tabla mapeada y en la de origen, y `ValidateRow` devuelve `false`.
- Toda fila con errores recibe en `DataRow.RowError` (tabla provista y mapeada) un resumen: una línea `{DisplayName}: {mensaje}` por fallo, en las rutas de requerido, tipo y reglas, con o sin columna de origen. Es lo que `DataRowView` expone como `IDataErrorInfo.Error`.
- Varios mensajes sobre la misma celda se concatenan con salto de línea, sin sobrescribir y sin prefijo.
- `ValidateRow` ya llama a `ClearErrors()` en ambas filas, así que revalidar limpia.

**Rechazado:** componer el resumen en cada vista (duplica la regla e ignora a otros consumidores).

### D8. Número e indicador de fila en la vista previa (propuesta del desarrollador)
- El encabezado de cada fila muestra su número desde 1 según la posición en la tabla cargada, no en la vista filtrada.
- Con error, el encabezado muestra además un icono cuyo tooltip es `RowError`.
- WinForms: `RowHeadersVisible = true` en `dgvPreview`; el icono y su tooltip son los nativos de `DataGridView` (`ShowRowErrors`) y el número se dibuja en `RowPostPaint`. **Rechazado:** `CellFormatting` del encabezado (formatea el valor pero no lo dibuja) y asignar `HeaderCell.Value` (materializa las filas compartidas).
- WPF: el behavior existente (`DataGridErrorBehavior`) asigna el encabezado de fila; sin controles nuevos publicados. El tooltip que tenía toda la fila pasa al icono. El behavior repite el trazado tras el layout, porque en `LoadingRow` las celdas aún no existen y al cargar quedarían sin marcar.
- La lista de errores de ambos asistentes presenta `RowIndex + 1`; los fallos sin fila siguen como «-». La API (`RowIndex`, `IndexRow`) no cambia.
- El icono nativo de WinForms convive con el número sin solaparse (comprobado en captura el 2026-12-03); el checklist lo confirma con la escala de pantalla del desarrollador.

### D6. Textos y estado
- WPF: claves nuevas en `Properties/Strings.resx` (singular y plural con `{0}`); sustituyen a `ImportWizard_DataErrorsStatus`, que no se había publicado en ninguna etiqueta (retirada aprobada por el desarrollador el 2026-12-03).
- WinForms: las mismas claves en `Properties/Resources.resx` (`docs/ia-harness-winforms.md`: sin literales nuevos).
- Un único método por vista resuelve el aviso con la prioridad del spec; lo usan `ErrorsChanged`, `OnProcessImportFinished`, `ImportData` y la invalidación. Así editar con datos obsoletos ya no borra el aviso de recarga.
- WinForms vacía el grid de errores cuando `RowErrors` está vacío, porque hoy lee los fallos del `ImportManager`, que conserva los de la carga anterior.

### D7. Indicador de espera
WPF: la ventana pone `Cursor = Cursors.Wait` mientras `IsLoading`. WinForms: `UseWaitCursor` durante `LoadData`/`LoadDataAsync`, además del `Cursor.Current` actual.

Ambas vistas retiran el indicador antes de mostrar el diálogo de un fallo; en WPF el ViewModel avisa a la ventana con un evento `internal`, porque `IsLoading` sigue activo. **Rechazado:** poner `IsLoading = false` antes del diálogo (dejaría los comandos evaluados con la carga en curso).

### Hilos, propiedad y orden
Todo en el hilo del consumidor. No cambia la propiedad de la tabla (llamador) ni del resultado (controlador). Orden: adoptar → `LoadCompleted` → validar → `ErrorsChanged` o `ValidationFailed` → `IsLoading = false`.

## Reutilización

| Componente | Opción (`docs/reuse-first.md`) | Motivo |
|---|---|---|
| Validación al cargar | Reutilizar `Revalidate()` | Ya hace mapeo y validación silenciosos |
| Disponibilidad | Mover la regla de WPF al controlador | Una sola fuente |
| Señalización | `SetColumnError`/`RowError` y comportamientos existentes | Sin controles nuevos |
| Evento de fallo | Nuevo, con la forma de `LoadFailed` | Distingue la causa |
| Textos | Recursos existentes de cada vista | Sin archivos nuevos |

## Risks / Trade-offs

- [Congelamiento de varios segundos con archivos muy grandes] → indicador de espera; segundo plano queda como change posterior.
- [`ResultData` existe desde la carga aunque el usuario cancele; duplica memoria] → ya ocurría tras editar; documentar que el consumidor consulta el `DialogResult`.
- [`DefaultValue` se aplica en la vista previa al cargar] → es el mismo valor que se importaría; anotarlo en la wiki.
- [Con la celda en edición el botón sigue deshabilitado hasta salir de ella] → comprobarlo en el checklist manual.
- [WinForms podría no repintar los iconos de error al validar] → comprobarlo en el checklist y, si falla, invalidar el grid en `ErrorsChanged`.
- [Pruebas existentes que asumen `ResultData == null` tras cargar o que hacen clic en importar con errores] → actualizarlas indicando el requisito que las cambia.
