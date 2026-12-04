# Proposal

## Why

Tras «Cargar», el asistente de importación no señala los errores de tipo: se descubren al editar una celda, cambiar el mapeo o pulsar «Aceptar e Importar». El desarrollador lo detectó en el checklist manual de WPF y pidió retroalimentación inmediata, con la importación deshabilitada mientras haya fallos.

## What Changes

- La capa compartida valida los datos al terminar una carga con filas, sin diálogos, en el hilo de interfaz y con indicador de espera.
- Un campo obligatorio sin columna («(Ignorar)») se marca de inmediato; corregir el mapeo revalida solo.
- **BREAKING (comportamiento):** la importación queda deshabilitada mientras haya errores, en ambos asistentes (hoy WinForms la deja habilitada).
- La barra de estado indica cuántos errores hay: «Los datos contienen N errores; corrija las celdas o el mapeo.»
- **BREAKING (comportamiento):** los fallos de reglas de negocio marcan la celda y la fila (hoy solo aparecen en la lista de errores) y la fila deja de contar como válida.
- Las filas con error cuyo campo no tiene columna de origen quedan marcadas como fila y entran en «solo filas con errores».
- Un archivo sin filas no se valida y no conserva errores de una carga anterior.
- Un fallo inesperado durante la validación inicial se notifica, sin presentarse como error de lectura, y deja la importación deshabilitada.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `import-wizard`: validación al cargar, importación deshabilitada con errores, mensaje de estado, indicador de espera; se ajustan el archivo sin filas y la paridad de front-ends.
- `import-wizard-core`: validación automática tras la carga, disponibilidad de la importación y notificación del fallo de validación.
- `single-source-import`: pintado de los fallos de reglas de negocio y de las filas sin columna de origen.

## Impact

- **Proyectos afectados:** `KUtilitiesCore.Data` (`ImportManager`), `Data.Wizard` (`ImportWizardController`), `Data.WPF`, `Data.Win` y sus proyectos de pruebas (`DataTests`, `Data.WPFTests`, `Data.WinTests`).
- **No se tocan:** `KUtilitiesCore` (las reglas de validación ya devuelven los fallos), `MVVM` (el refresco de comandos ya existe), `Encryption`, `Logger`, `GitHubUpdater`, `DataAccess` y sus implementaciones (sin relación).
- **API pública:** se añaden `ImportWizardController.ValidationFailed` y `ValidationFailedEventArgs`. Sin cambios de firma ni eliminaciones en lo publicado.
- **Incompatibilidades de comportamiento** para consumidores de NuGet:
  - `Load`/`LoadAsync` validan: disparan `ErrorsChanged`, aplican `DefaultValue` en la tabla y materializan `ResultData` si todo es válido.
  - `CanImport` es `false` con errores.
  - `ImportManager` deja `HasErrors = true` e `_IsValid = false` en filas que incumplen una regla (afecta también a `MultiSourceImportManager`, cuyo veredicto ya era inválido).
- **Dependencias y `.csproj`:** sin dependencias nuevas.
- **Prerrequisito:** `data-wpf-localize-ui-texts` fusionado en `Dev-NET10` (comparte `ImportWizardViewModel` y aporta `Properties/Strings.resx`).
- Parte de las capabilities creadas por los changes archivados `importwizard-etl-improvements` y `wpf-import-wizard` (**SUPUESTO** sobre el origen exacto de cada spec).
- Es un solo change, entregable y probado de punta a punta; no requiere épica.

## Fuera de alcance

- Validación en segundo plano, barra de progreso y cancelación.
- Cambiar de pestaña automáticamente al detectar errores.
- Validación incremental o límite de errores mostrados.
- Que «(Ignorar)» siga leyendo una columna cuyo nombre coincida con el `DisplayName` del campo (comportamiento previo).
- Que WinForms ofrezca la columna de control `_HasError` como origen en el mapeo (previo).
- Excepciones lanzadas durante la revalidación diferida por edición (se mantiene el comportamiento actual).
- Migrar a recursos los textos de `Data.Win` que este change no toca.
