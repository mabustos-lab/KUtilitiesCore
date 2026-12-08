# Proposal

## Why

La revisión adversarial de `import-wizard-validate-on-load` dejó dos fallos del asistente de importación que un usuario puede provocar:

1. Si una regla lanza una excepción durante la revalidación diferida (tras editar una celda o el mapeo), la excepción llega sin capturar al hilo de interfaz.
2. Las vistas previas permiten borrar filas. Con archivos Excel (cuyo lector deja las filas aceptadas) la siguiente validación lanza `DeletedRowInaccessibleException`. Con CSV no hay excepción, pero nada revalida: la lista de errores y el resultado quedan obsoletos.

`Import()` y la revalidación explícita sí están protegidos en ambas vistas; el único camino sin captura es el del temporizador de debounce.

## What Changes

- Una excepción en la revalidación diferida se captura en la capa de orquestación: se descarta el resultado, se retiran las marcas parciales, se deshabilita la importación y se notifica con `ValidationFailed` indicando que fue en segundo plano.
- Ambas vistas muestran ese fallo en segundo plano solo en la barra de estado, sin diálogo (decisión del desarrollador, 2026-12-04).
- Ese aviso se puede pulsar para abrir el diálogo de detalle del fallo; nunca se abre solo (decisión del desarrollador tras el checklist, 2026-12-04).
- Borrar filas de la vista previa queda soportado (decisión del desarrollador, 2026-12-04): las filas borradas no se mapean, ni se validan, ni pasan al resultado.
- Borrar una fila programa una revalidación diferida.
- Si no quedan filas, no hay resultado ni errores y la importación está deshabilitada.

## Capabilities

### New Capabilities
- Ninguna.

### Modified Capabilities
- `single-source-import`: tratamiento de las filas borradas en la tabla adoptada.
- `import-wizard-core`: revalidación tras borrar filas, recuento de filas vigentes y fallo de la revalidación en segundo plano.
- `import-wizard`: comportamiento observable de ambos asistentes al borrar filas y al fallar en segundo plano.

Parte del change archivado `2026-12-04-import-wizard-validate-on-load` y de `docs/adr/ARCHITECTURE.md` §4.4.

## Impact

| Proyecto | Cambio |
| :--- | :--- |
| `KUtilitiesCore.Data` | `ImportManager.ReadData(DataTable)` omite las filas borradas |
| `KUtilitiesCore.Data.Wizard` | Captura en el debounce, suscripción al borrado de filas, `ActiveRowCount`, `ValidationFailedEventArgs.IsBackground` |
| `KUtilitiesCore.Data.Win`, `Data.WPF` | Presentación del fallo en segundo plano, detalle al pulsar el aviso y guardas de «sin filas» |

- No se tocan `DataAccess`, `Dal`, `Logger`, `Encryption`, `MVVM` ni `GitHubUpdater`: no participan en el asistente.
- **API pública:** solo adiciones (`ImportWizardController.ActiveRowCount`, `ValidationFailedEventArgs.IsBackground` y su constructor; en WPF, `ImportWizardViewModel.HasErrorDetail`, `CanShowErrorDetail` y `ShowErrorDetailCommand`). No hay cambios incompatibles de firma.
- **Comportamiento:** quien escuche `ValidationFailed` recibirá también los fallos en segundo plano y puede distinguirlos con `IsBackground`.
- Sin dependencias nuevas. Un texto de interfaz nuevo en el `.resx` de cada vista.

## Fuera de alcance

- Deshacer el borrado de filas o confirmarlo con el usuario.
- Vaciar la tabla con `DataTable.Clear()` mientras el asistente la usa.
- Detalle al pulsar en otros avisos de la barra de estado: los errores de lectura y los demás errores críticos ya abren su diálogo.
- Ancho del número de fila en WinForms a 125-150 % de escala.
