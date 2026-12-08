# Tasks

## 0. Rama

- [x] 0.1 Crear `fix/fix-wizard-revalidation-failures` desde `Dev-NET10`, conservando los artefactos del change y el ajuste de `docs/PLAN.md`; verificar con `git branch --show-current`.

## 1. `KUtilitiesCore.Data`

- [x] 1.1 Escribir en `ImportManagerTests` las pruebas de los escenarios de `single-source-import` (fila aceptada y borrada, fila no válida borrada, índice del error, todas borradas, 100 000 filas) y comprobar que fallan.
- [x] 1.2 Omitir las filas borradas en `ImportManager.ReadData(DataTable)`, actualizar su XML doc y verificar con `dotnet test --project KUtilitiesCore.DataTests`.

## 2. `KUtilitiesCore.Data.Wizard`

Las pruebas están en `KUtilitiesCore.Data.WPFTests/Wizard`.

- [x] 2.1 Pruebas fallidas de filas borradas: carga con filas ya borradas, revalidación única tras uno o varios borrados, desuscripción tras `Reset`, nueva carga y `Dispose`, `ActiveRowCount` y debounce sin filas vigentes.
- [x] 2.2 Implementar D1 (marcas), D2 y D3 con XML docs; verificar con las pruebas de 2.1.
- [x] 2.3 Pruebas fallidas del fallo en segundo plano: no propaga, `IsBackground`, sin resultado ni marcas, `CanImport` en `false`, recuperación, validación inicial sin la marca y llamadas explícitas que propagan.
- [x] 2.4 Implementar D4 con XML docs; verificar con `dotnet test --project KUtilitiesCore.Data.WPFTests`.

## 3. Vistas

- [x] 3.1 Pruebas fallidas en `ImportWizardFormTests` y `ImportWizardValidationViewModelTests`: fallo en segundo plano sin diálogo y con aviso de estado, borrado de la fila con errores y borrado de todas las filas (incluida «Importar» sin filas vigentes).
- [x] 3.2 Aplicar D3 y D5 en `ImportWizardViewModel`; verificar con `dotnet test --project KUtilitiesCore.Data.WPFTests`.
- [x] 3.3 Aplicar D3 y D5 en `ImportWizardForm`; verificar con `dotnet test --project KUtilitiesCore.Data.WinTests`.
- [x] 3.4 Pruebas fallidas del detalle al pulsar (D6) en ambas vistas: texto del aviso, apertura del diálogo con la última excepción, sin apertura automática y desaparición al recuperarse, recargar o quitar el archivo.
- [x] 3.5 Aplicar D6 en `ImportWizardViewModel`, `ImportWizardWindow.xaml` y `Strings.resx`; verificar con `dotnet test --project KUtilitiesCore.Data.WPFTests`.
- [x] 3.6 Aplicar D6 en `ImportWizardForm` y `Resources.resx`; verificar con `dotnet test --project KUtilitiesCore.Data.WinTests`.
- [x] 3.7 Revisión adversarial (H2, H3): pruebas de suscripción única tras `Reset` y recarga de la misma tabla, de no retención tras `Dispose` y de carga con todas las filas borradas; comprobar que fallan sin la protección.
- [x] 3.8 Revisión adversarial (H5): prueba fallida y detalle al pulsar también tras un fallo en `RevalidateAfterEdit`.

## 4. Verificación y documentación

- [x] 4.1 `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` sin warnings y `dotnet test --solution KUtilitiesCore.sln` sin fallos.
- [x] 4.2 Guardar el reporte en `reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias.md`.
- [x] 4.3 Redactar `reports/checklist-manual-ui.md` (ambos asistentes, Excel y CSV: borrar con la tecla Supr una fila, varias y todas, también con el filtro de errores; regla que lanza al editar; marcas por paso).
- [x] 4.4 El desarrollador ejecuta el checklist y se registra el resultado.
- [x] 4.5 Actualizar con el skill `update-docs` las wikis de los proyectos tocados.
- [x] 4.6 Proponer el texto de `docs/adr/ARCHITECTURE.md` §4.4 (filas borradas y fallo en segundo plano) y aplicarlo solo con aprobación del desarrollador.
- [x] 4.7 Actualizar `docs/PLAN.md`, `docs/WORKLOG.md` y `docs/PITFALLS.md` (filas `Deleted` tras `AcceptChanges`).
- [x] 4.8 Repetir la compilación sin warnings en `Debug` y `Release` y la suite completa tras D6, y actualizar el reporte N+1.
- [x] 4.9 Actualizar wikis de `Data.WPF` y `Data.Win`, `docs/PLAN.md`, `docs/WORKLOG.md` y el checklist (pasos del detalle al pulsar).
- [x] 4.10 El desarrollador repite el bloque «Regla que lanza» del checklist y se registra el resultado.
- [x] 4.11 Tras la revisión adversarial: specs completadas (H1, H4), build `Debug` y `Release` sin warnings, suite completa, reporte N+1 y seguimientos en `docs/PLAN.md`.

## Workflow follow-up

- Revisión independiente con `adversarial-review`.
- Commits `fix(KUtilitiesCore.Data.Wizard)` y `docs(openspec)`, archivo y PR contra `Dev-NET10`.
