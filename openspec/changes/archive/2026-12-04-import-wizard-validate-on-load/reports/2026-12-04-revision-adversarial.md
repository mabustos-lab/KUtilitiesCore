# Revisión adversarial — import-wizard-validate-on-load

- **Fecha:** 2026-12-04
- **Ejecución:** skill `adversarial-review` (ejecución bifurcada), modelo **Opus 5.5** (`claude-opus-5-5`), esfuerzo **alto** (`effort: high` del frontmatter del skill), en una sesión limpia.
- **Alcance:** todo el árbol de trabajo de la rama `feature/import-wizard-validate-on-load` respecto de `b0043e4` (merge-base con `Dev-NET10`). Nada está commiteado: 33 archivos, +1636/−197, incluidos los archivos preparados y sin seguimiento.
- **Fuentes contrastadas:** `proposal.md`, `design.md`, `tasks.md`, `specs/` (`import-wizard`, `import-wizard-core`, `single-source-import`), `reports/`, `AGENTS.md`, `docs/PITFALLS.md`, `docs/MEMORY.md`, `docs/adr/ARCHITECTURE.md` §4.4.

## Veredicto

**BLOQUEADO para archivar.** Equivale a «RECHAZADO» en el criterio del skill, que no permite archivar con hallazgos Mayores abiertos.

| Severidad | Número |
|---|---|
| Bloqueantes | 0 |
| Mayores | 2 |
| Menores | 8 |
| Preguntas | 5 |

No hay ningún defecto bloqueante en el código. El núcleo del change (D1, D3 y D5) está bien probado y compila sin advertencias. El bloqueo se debe a dos Mayores de evidencia: un comportamiento de la spec sin prueba automática y un paso del checklist manual aprobado con una expectativa incorrecta. Los dos se corrigen con poco esfuerzo y sin rediseñar nada.

## Verificación ejecutada

| Comprobación | Resultado |
|---|---|
| `dotnet build KUtilitiesCore.sln --no-incremental -c Debug` | 0 advertencias y 0 errores |
| `dotnet test --project KUtilitiesCore.DataTests` | 48/48 |
| `dotnet test --project KUtilitiesCore.Data.WPFTests` | 58/58 |
| `dotnet test --project KUtilitiesCore.Data.WinTests` | 36/36 |
| Sonda de casos límite | `dotnet run` contra `Data.Wizard`, en el scratchpad (fuera del repositorio). Sus resultados se citan abajo como «sonda [n]». |
| Eficacia de las pruebas | Mutaciones razonadas sobre el código y búsqueda de las pruebas que las detectarían. No se mutó nada en esta carpeta. |

Leyenda de **Estado**: **Verificado** significa que se reprodujo con la sonda o se comprobó en el código o con una búsqueda. **Sospecha** significa que se dedujo leyendo el código, sin reproducirlo.

## Alineación con la spec y las tareas

- **D1, validar después de `LoadCompleted`.** Se cumple. Lo cubren `Load_UsesMappingBuiltWhenLoadCompletedIsRaised` y `Load_RequestedDuringInitialValidation_IsRejected`.
- **D3, `CanImport` en el controlador.** Se cumple: `KUtilitiesCore.Data.Wizard/ImportWizardController.cs:118-122`. WPF lo delega. WinForms lo asigna en `ErrorsChanged`, `LoadCompleted` y `ValidationFailed`.
- **D4, `ValidationFailed`.** El evento existe, se lanza desde un `try` aparte y no dispara `LoadFailed`. Deja pintado parcial (ver m1).
- **D5, pintado en `ImportManager`.** Cubierto: regla incumplida, concatenación, resumen por fila, campo sin columna y revalidación.
- **D8, número de fila.** Implementado en ambas vistas, pero la numeración desde 1 y el «-» de la lista de errores de WPF no tienen prueba (ver M1).
- **Escenario «Campo opcional sin columna»** de `import-wizard`. No tiene prueba en ninguna capa.
- **D6.** Se retiró `Strings.ImportWizard_DataErrorsStatus`, un miembro público, y el SUPUESTO de confirmación sigue abierto (ver m7).

## Hallazgos

### Bloqueantes

Ninguno.

### Mayores

#### M1 — La lista de errores de WPF no tiene ninguna prueba

- **Ubicación:** `KUtilitiesCore.Data.WPF/Importer/WizardRowErrorIndexConverter.cs:28-30`.
- **Escenario de fallo:** si se muta `index + 1` a `index`, la lista de errores mostraría «fila 1» para un fallo de la fila 2. Si se muta `index >= 0` a `index > 0`, la fila 1 mostraría «-». En ambos casos no fallaría ninguna prueba.
- **Qué incumple:** los escenarios de la spec `import-wizard` «la lista de errores cita la fila 2» y «Fallo sin fila → "-"». La tarea 3.5, marcada como hecha, declara «pruebas… y numeración desde 1 en `WizardRowErrorIndexConverter`».
- **Estado:** **Verificado.** Buscar `WizardRowErrorIndexConverter`, `IndexConverter`, `dgvErrors` y `ErrorsGrid` en `KUtilitiesCore.Data.WPFTests` no devuelve ningún resultado.
- **Arreglo:** pruebas MSTest del convertidor (0 → «1», 1 → «2», −1 → «-», valor no entero → «-») y una prueba de ventana que compruebe la columna «Fila» del grid de errores.

#### M2 — El paso 13 del checklist manual se aprobó con una expectativa que el código no cumple

- **Ubicación:**
  - `openspec/changes/import-wizard-validate-on-load/reports/checklist-manual-ui.md:36`
  - `KUtilitiesCore.Data/DataImporter/ImportManager.cs:399-420` (`ValidateRequiredColumns`)
- **Escenario de fallo:**
  - El archivo `otra_columna.csv` tiene 2 filas y `Edad`, que es requerido, no tiene columna.
  - El checklist espera «2 errores». El código produce **3**: los 2 fallos por fila más un fallo general, «Columnas requeridas sin datos: Edad.» (línea 418).
  - El aviso dice «Los datos contienen 3 errores», pero solo hay 2 filas marcadas.
  - Aun así, el paso se aprobó en ambos asistentes, así que la evidencia manual no es fiable en ese punto.
- **Estado:** **Verificado.** La sonda [1] devolvió `RowErrors=3`: `fila=-1` es el fallo general, más los fallos de `fila=0` y `fila=1`.
- **Arreglo:**
  - **Pregunta de spec:** decidir si el fallo general cuenta en N cuando ya hay fallos por fila.
  - Si cuenta, corregir la expectativa del checklist a 3.
  - Si no cuenta, ajustar la spec y el código.
  - En ambos casos, repetir el paso 13 en WPF y WinForms.

### Menores

#### m1 — `ValidationFailed` deja pintado parcial en la tabla

- **Ubicación:** `KUtilitiesCore.Data.Wizard/ImportWizardController.cs:467-477`, el `catch` de `ValidateAfterLoad`.
- **Escenario de fallo:**
  - Una regla lanza una excepción a mitad de la tabla.
  - Las filas anteriores conservan `SetColumnError`/`RowError`, pero con `_HasError = false` y `RowErrors` vacío.
  - La vista previa muestra iconos, mientras la lista de errores está vacía y el filtro «solo con errores» no muestra nada.
- **Estado:** **Verificado.** La sonda [3] devolvió `row0 HasErrors=True _HasError=False` y `RowErrors=0`.
- **Arreglo:** en el `catch`, llamar a `ClearErrors()` en las filas y luego a `UpdateRowErrorFlags`. Alternativa: documentarlo en D4. Añadir una aserción sobre `HasErrors` de las filas.

#### m2 — `CanImport` vale `true` antes de validar

- **Ubicación:**
  - `ImportWizardController.cs:118-122`: `_rowErrors` está vacío hasta que valida.
  - `KUtilitiesCore.Data.Win/Importer/ImportWizardForm.cs:666`.
- **Escenario de fallo:**
  - Dentro de `LoadCompleted`, `CanImport` es `true` y `ResultData` es `null`.
  - Eso contradice la XML doc, «sin errores en la última validación».
  - Las vistas no lo notan, pero un consumidor externo sí puede observarlo.
- **Estado:** **Verificado.** La sonda [2] devolvió `CanImport en LoadCompleted=True ResultData=null`.
- **Arreglo:** añadir una marca de «validación completada» que se active en `Revalidate` y se limpie en `AdoptLoadedTable`. Alternativa: documentarlo en `<remarks>`.

#### m3 — Ninguna prueba cubre la recuperación por `Revalidate` tras `ValidationFailed`

- **Ubicación:** `ImportWizardController.cs:328` (`_isValidationAborted = false`).
- **Escenario de fallo:** si se elimina la línea 328, `LoadAsync_AfterValidationFailure_RecoversOnReload` sigue pasando, porque `AdoptLoadedTable` también limpia la marca. Sin embargo, la recuperación por edición o por cambio de mapeo que promete D4 quedaría rota: `CanImport` se quedaría en `false` para siempre.
- **Estado:** **Verificado** por análisis de mutación (razonado).
- **Arreglo:** una prueba que provoque `ValidationFailed`, corrija la causa, llame a `Revalidate()` y afirme que `CanImport` vale `true`.

#### m4 — Las pruebas del ViewModel no detectan que falte la notificación de `CanImport`

- **Ubicación:** `KUtilitiesCore.Data.WPFTests/WPF/ImportWizardValidationViewModelTests.cs:29,51,67,98,115`.
- **Escenario de fallo:** si se quita `RaisePropertyChanged(nameof(CanImport))` en `OnControllerValidationFailed` o en `OnControllerErrorsChanged`, las pruebas siguen pasando, porque `CanExecute(null)` se calcula en el momento. El botón real, en cambio, no se refrescaría.
- **Estado:** **Verificado** por análisis de mutación (razonado).
- **Arreglo:** afirmar que se disparan `CanExecuteChanged` o `PropertyChanged("CanImport")`.

#### m5 — Faltan pruebas de escenarios de la spec

- **Ubicación:**
  - Spec `import-wizard`: «Campo opcional sin columna» e indicador de «Carga fallida».
  - `KUtilitiesCore.Data.WinTests/ImportWizardFormTests.cs:990`: solo comprueba «2».
- **Escenario de fallo:**
  - Una regresión que marque como error un campo opcional sin columna no la detecta ninguna prueba.
  - Tampoco se detecta un cursor de espera que no se retire cuando la lectura o la validación fallan.
  - Ni un «-» ausente para los fallos generales en WinForms.
- **Estado:** **Verificado** (búsqueda de pruebas).
- **Arreglo:** añadir esas pruebas.

#### m6 — Los diálogos de error se muestran con el cursor de espera activo

- **Ubicación:**
  - WinForms: `ImportWizardForm.cs`, el `try` de `LoadData`/`LoadDataAsync`.
  - WPF: `KUtilitiesCore.Data.WPF/Importer/ImportWizardWindow.xaml.cs` (`UpdateWaitCursor`) y `ImportWizardViewModel.cs:283-308`.
- **Escenario de fallo:** `LoadFailed`/`ValidationFailed` muestran el diálogo mientras `IsLoading` sigue en `true`. El usuario ve un cursor ocupado sobre un diálogo modal.
- **Estado:** **Sospecha.** Viene de leer el código; no se comprobó en la UI.
- **Arreglo:** retirar el cursor antes de notificar, o añadir un paso al checklist manual.

#### m7 — D6 mantiene el SUPUESTO sobre la retirada de un miembro público

- **Ubicación:**
  - `openspec/changes/import-wizard-validate-on-load/design.md`, D6.
  - `KUtilitiesCore.Data.WPF/Properties/Strings.Designer.cs`: `public static class Strings`.
- **Escenario de fallo:** si algún consumidor usaba `Strings.ImportWizard_DataErrorsStatus`, deja de compilar. El SUPUESTO dice «confirmar antes de borrarla» y no hay registro de esa confirmación. `git log master -- Strings.resx` no devuelve nada, así que no se ha publicado y el riesgo real es bajo.
- **Estado:** **Verificado.**
- **Arreglo:** registrar la decisión en `design.md` o en el WORKLOG y quitar el SUPUESTO.

#### m8 — El checklist manual no tiene marcas por paso

- **Ubicación:** `reports/checklist-manual-ui.md`. Las columnas WPF y WinForms de la tabla están vacías y la aprobación solo figura en «Resultado».
- **Escenario de fallo:** no se puede saber qué pasos se ejecutaron de verdad en cada asistente. M2 muestra que al menos uno se aprobó sin contrastarlo.
- **Estado:** **Verificado.**
- **Arreglo:** rellenar las columnas con ✅/❌ al repetir el checklist.

### Preguntas para el desarrollador

1. **Excepción no capturada en el debounce tras `ValidationFailed`.** Ocurre en `ImportWizardController.cs:445-454` (`OnDebounceElapsed`).
   - Tras el fallo, lo natural es que el usuario edite una celda.
   - El debounce llama entonces a `Revalidate()` sin `try`. Si la regla sigue lanzando, la excepción llega sin capturar al hilo de UI (`DispatcherTimer`/`Forms.Timer`).
   - El proposal lo deja fuera de alcance, pero este change conduce al usuario a ese camino.
   - **Estado:** sospecha razonada. ¿Se acepta así, o se abre un change de seguimiento?
2. **`docs/adr/ARCHITECTURE.md` §4.4 editado sin ADR.** Es un archivo protegido «solo con ADR» (`AGENTS.md` §4). La aprobación del desarrollador está registrada en PLAN. ¿Basta, como se hizo antes con §4.3?
3. **SemVer.** El change trae cambios de comportamiento incompatibles: `CanImport`, `RowError` y la validación al cargar. El WORKLOG los anota «para la próxima versión mayor». ¿Se confirma que no saldrán en una versión menor?
4. **Ancho del encabezado de fila en WinForms.** `ImportWizardForm.cs:620-640` fija `RowHeadersWidth = 90` y le resta `LogicalToDeviceUnits(20 + 24)`. A 125 % o 150 % de escala, seis dígitos (fila 100000) podrían recortarse. Solo se verificó con la escala del desarrollador.
5. **Problema previo, fuera de alcance.** Si se borra una fila en la vista previa, `Revalidate`/`Import` lanzan `DeletedRowInaccessibleException` (sonda [4]). Ya ocurría antes del change. ¿Se registra como seguimiento?

## Próximos pasos antes de archivar

1. Cerrar **M1**: pruebas del convertidor y de la columna «Fila» de la lista de errores de WPF. De paso, añadir las pruebas de m3, m4 y m5.
2. Cerrar **M2**: decidir si el fallo general cuenta en N, corregir la expectativa del paso 13 (o la spec y el código) y repetir el checklist en ambos asistentes con marcas por paso (m8).
3. Para m1 y m2, corregir el código o documentarlo en D4/D3.
4. Registrar la confirmación de D6 (m7).
5. Responder las Preguntas y anotar los seguimientos aceptados en `docs/PLAN.md`.
6. Después: los dos commits semánticos y el PR contra `Dev-NET10`. Hoy no hay nada commiteado y `reports/` no está versionado.
