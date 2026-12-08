# Tasks — `fix-wizard-revalidation-followups`

**Resumen:** seguimientos H6, H7 y H8 de la revisión adversarial de `fix-wizard-revalidation-failures`. SRP: la capa sin UI decide qué es un fallo de la validación (D1, D2) y limpia el estado de la tabla (D4); las vistas solo presentan (D3, D5).

**Capas:** `KUtilitiesCore.Data` (`ImportManager`) → `KUtilitiesCore.Data.Wizard` (`ImportWizardController`) → `KUtilitiesCore.Data.Win` y `KUtilitiesCore.Data.WPF` → documentación. Sin `DataAccess`, `Dal`, `Logger` ni BD: el Paso N+1 es solo de pruebas unitarias y el E2E es un checklist manual de UI.

**Modelo de errores:** sin excepciones nuevas. Una regla que lanza se notifica con `ValidationFailed` en las rutas silenciosas y llega al llamador en `Revalidate()`/`Import()`. La excepción de un suscriptor se propaga tal cual desde quien disparó el evento (spec `import-wizard-core`, «Excepciones de los suscriptores de eventos»).

**Dependencias:** ninguna nueva. Pruebas del orquestador en `KUtilitiesCore.Data.WPFTests/Wizard` con `FakeDebounceTimer`; de WinForms con `TestableImportWizardForm` (`ImportWizardFormTests.cs`).

**Casos límite a cubrir:** suscriptor que lanza en cada evento y en cada ruta (diferida, tras la carga, explícita, silenciosa); fila con marcas borrada con y sin `AcceptChanges()`, con y sin temporizador, y todas las filas; tabla adoptada con filas borradas que ya traen marcas; 100 000 filas con una de cada diez borrada y marcada; Ctrl+D con y sin fallo y con el foco en una celda en edición; formulario estrecho.

## 0. Rama (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Cambiarse a `fix/fix-wizard-revalidation-followups` (creada desde `Dev-NET10` en `0bf5459` al proponer), conservando los artefactos del change; verificar con `git branch --show-current`.

## 1. `KUtilitiesCore.Data` (H8, D4)

- [x] 1.1 Escribir en `KUtilitiesCore.DataTests/DataImporter/ImportManagerTests.cs` la prueba del escenario «Fila con marcas borrada antes de releer» (tabla con `AcceptChanges()`, validar, borrar la fila marcada, releer: sin marcas en la fila, `table.HasErrors == false`, sin excepción) y la variante de 100 000 filas con una de cada diez marcada y borrada; comprobar que fallan.
- [x] 1.2 En `ImportManager.ReadData(DataTable)`, llamar a `ClearErrors()` en las filas `Deleted` que salta y ampliar su XML doc; verificar con `dotnet test --project KUtilitiesCore.DataTests`.

## 2. `KUtilitiesCore.Data.Wizard` (H8 y H7, D1, D2, D4)

- [x] 2.1 Pruebas fallidas en `ImportWizardControllerRowDeletionTests`: escenarios «Fila con marcas borrada» (marcas retiradas antes de disparar el temporizador), «Borrado sin temporizador» y «Se borra la última fila con marcas»; comprobar que fallan.
- [x] 2.2 Implementar D4 en `OnLoadedRowDeleted` y actualizar el `<remarks>` de la clase; verificar con las pruebas de 2.1.
- [x] 2.3 Pruebas fallidas (archivo nuevo `ImportWizardControllerSubscriberFailureTests`) de los cinco escenarios de «Excepciones de los suscriptores de eventos»: excepción que sale del disparo del temporizador o de `Load`/`LoadAsync`/`Revalidate`, sin `LoadFailed` ni `ValidationFailed`, `IsLoading == false`, y resultado, marcas, `RowErrors` y `CanImport` de la validación completada. Comprobar que fallan.
- [x] 2.4 Implementar D1 (paso sin eventos, notificaciones fuera del `try` en `Revalidate`, `RevalidateReportingFailure` y `Load`/`LoadAsync`) y actualizar el XML doc de `LoadCompleted`, `ErrorsChanged`, `ValidationFailed`, `Load` y `LoadAsync`; verificar con 2.3 y con las pruebas existentes de `ImportWizardControllerBackgroundFailureTests` y `ImportWizardControllerLoadValidationTests` sin cambios.
- [x] 2.5 Pruebas fallidas de «Revalidación silenciosa a petición del consumidor» (datos válidos, regla que lanza, diferida pendiente cancelada, sin filas vigentes, sin datos cargados) y de que su suscriptor que lanza se propaga; comprobar que fallan (no compila hasta declarar el método: anotarlo como fallo esperado).
- [x] 2.6 Implementar `RevalidateSilently()` (D2) con su XML doc en español y hacer que `OnDebounceElapsed` delegue en ella; verificar con `dotnet test --project KUtilitiesCore.Data.WPFTests`.

## 3. Vistas (H7 y H6, D3, D5)

- [x] 3.1 Pruebas fallidas en `ImportWizardFormTests`: `RevalidateAfterEdit` con una regla que lanza deja el aviso con detalle (sin diálogo); una sobrescritura de `OnProcessImportFinished` que lanza se propaga y no deja el aviso de error crítico.
- [x] 3.2 Aplicar D3 en `ImportWizardForm.RevalidateAfterEdit` y su XML doc; verificar con `dotnet test --project KUtilitiesCore.Data.WinTests`.
- [x] 3.3 Pruebas fallidas en `ImportWizardValidationViewModelTests`: `Revalidate()` con una regla que lanza no abre diálogo, deja `HasErrorDetail == true` y el aviso nuevo; un suscriptor que lanza se propaga.
- [x] 3.4 Aplicar D3 en `ImportWizardViewModel.Revalidate()` y su XML doc; verificar con `dotnet test --project KUtilitiesCore.Data.WPFTests`.
- [x] 3.5 Pruebas fallidas de D5 en WinForms (exponer `ProcessCmdKey` en `TestableImportWizardForm`): Ctrl+D con fallo en segundo plano abre el detalle con el mensaje de la última excepción y devuelve `true`; sin fallo, tras un fallo de la validación inicial y tras recuperarse no abre nada y devuelve lo que devuelve la base; texto del aviso nuevo; `ToolTipText` igual al texto; como guarda del comportamiento actual, `tsslWarning.Placement == ToolStripItemPlacement.Main` con el formulario a 300 px de ancho y el identificador creado.
- [x] 3.6 Aplicar D5 en `ImportWizardForm` (constructor y `ProcessCmdKey`, sin tocar `*.Designer.cs`) y en `KUtilitiesCore.Data.Win/Properties/Resources.resx` (`ImportWizard_BackgroundFailureStatus`); verificar con `dotnet test --project KUtilitiesCore.Data.WinTests`. Sin `Spring` (decisión del desarrollador, 2026-12-07; ver D5).
- [x] 3.7 Pruebas fallidas de D5 en WPF (`ImportWizardPreviewWindowTests` o una prueba de ventana en STA): la ventana tiene un `KeyBinding` Ctrl+D a `ShowErrorDetailCommand`, que no se ejecuta sin `HasErrorDetail`; texto del aviso nuevo.
- [x] 3.8 Aplicar D5 en `ImportWizardWindow.xaml` y en `KUtilitiesCore.Data.WPF/Properties/Strings.resx`; verificar con `dotnet test --project KUtilitiesCore.Data.WPFTests`.

## 4. Revisar y actualizar las pruebas unitarias existentes (OBLIGATORIO)

- [x] 4.1 Revisar las pruebas que fijan el comportamiento anterior (texto del aviso, `Revalidate()` del ViewModel con diálogo, orden de eventos en la ruta de fallo, `LoadFailed` por un suscriptor) y actualizarlas solo donde la spec nueva lo pide; dejar constancia de cada prueba cambiada en el reporte de 5.3.
- [x] 4.2 Comprobar por mutación las pruebas nuevas de 1.1, 2.1, 2.3 y 3.5 (skill `mutation-testing`): devolver la captura a su sitio, quitar el `ClearErrors()` o el atajo debe hacer fallar al menos una prueba.

## 5. Ejecutar las pruebas unitarias (OBLIGATORIO)

- [x] 5.1 Ejecutar las pruebas de los módulos tocados: `dotnet test --project KUtilitiesCore.DataTests`, `--project KUtilitiesCore.Data.WPFTests` y `--project KUtilitiesCore.Data.WinTests`.
- [x] 5.2 `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` con cero warnings, y `dotnet test --solution KUtilitiesCore.sln` sin fallos.
- [x] 5.3 Crear `openspec/changes/fix-wizard-revalidation-followups/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias.md` (comandos, conteos, tiempo, pruebas cambiadas) y marcar el paso solo con las pruebas en verde y el reporte creado.

## 6. Checklist manual de UI (OBLIGATORIO - lo redacta el agente y lo ejecuta el desarrollador)

- [x] 6.1 Redactar `reports/checklist-manual-ui.md` para ambos asistentes: regla que lanza al editar y Ctrl+D con el foco en la vista previa, en una celda en edición y en el mapeo; Ctrl+D sin fallo; aviso con el asistente WinForms estrechado al mínimo y a 125-150 % de escala (visible, pulsable y con tooltip); `Hyperlink` de WPF alcanzable con el tabulador; borrar en Excel una fila con errores y comprobar en la demo que `table.HasErrors` queda en `false`; repetir con CSV. Incluir la demo temporal con la que se ejecuta.
- [x] 6.2 El desarrollador ejecuta el checklist; registrar el resultado y las observaciones en el mismo archivo.

## 7. Actualizar la documentación técnica (OBLIGATORIO)

- [x] 7.1 Con el skill `update-docs`, actualizar `docs/KUtilitiesCore.Data.md`, `docs/KUtilitiesCore.Data.Wizard.md`, `docs/KUtilitiesCore.Data.Win.md` y `docs/KUtilitiesCore.Data.WPF.md` (`RevalidateSilently`, política de excepciones de los suscriptores, Ctrl+D, marcas de filas borradas); verificar que no queda el texto anterior del aviso con `rg "Haga clic para ver el detalle" docs`.
- [x] 7.2 Presentar al desarrollador el texto de `docs/adr/ARCHITECTURE.md` §4.4 de `design.md` y aplicarlo solo con su aprobación.
- [x] 7.3 Actualizar `docs/PITFALLS.md` (la fila `Deleted` conserva sus marcas; `ClearErrors()` sí funciona en ella), `docs/PLAN.md` (H6 a H8 hechos, entradas para las notas de la versión mayor) y `docs/WORKLOG.md`.

## 8. Correcciones tras la revisión adversarial

- [x] 8.1 WPF: la carga no presenta la excepción de un suscriptor como error de lectura (hallazgo mayor), con pruebas que fallaban antes.
- [x] 8.2 Recarga con errores previos: `ErrorsChanged` se notifica después de validar, para que un suscriptor que lanza no deje la carga a medias; prueba que fallaba antes.
- [x] 8.3 `RevalidateAfterEdit` no invoca `OnProcessImportFinished` cuando una regla lanza; aserción que fallaba antes.
- [x] 8.4 Registrar los menores restantes en la proposal.

## Workflow follow-up

- Revisión adversarial (skill `adversarial-review`) en sesión nueva antes de archivar.
- Commits `fix(KUtilitiesCore.Data.Wizard)` y `docs(openspec): archivar cambio fix-wizard-revalidation-followups y sincronizar specs`; PR con `gh` contra `Dev-NET10`.
