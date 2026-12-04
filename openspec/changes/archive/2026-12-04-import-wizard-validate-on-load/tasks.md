# Tasks — import-wizard-validate-on-load

**Resumen:** la regla de validación y disponibilidad vive en la capa compartida (responsabilidad única); las vistas solo presentan. **Capas:** `Data` → `Data.Wizard` → `Data.WPF` y `Data.Win` → documentación. **Orden:** 0 → 6. **Casos límite:** cero filas, 100 000 filas, carga reentrante, datos obsoletos, campo sin columna. **Errores:** no se añade ninguna excepción; la de la validación inicial se entrega por `ValidationFailed`. **Dependencias:** `data-wpf-localize-ui-texts` fusionado; sin paquetes nuevos.

## 0. Rama (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Comprobar que `data-wpf-localize-ui-texts` está fusionado en `Dev-NET10` (existe `KUtilitiesCore.Data.WPF/Properties/Strings.resx`); si no, detenerse y avisar
- [x] 0.2 Crear `feature/import-wizard-validate-on-load` desde `Dev-NET10` actualizado; verificar con `git branch --show-current`

## 1. Pintado de errores (`Data`, TDD)

- [x] 1.1 Escribir en `KUtilitiesCore.DataTests` las pruebas de los escenarios de `single-source-import` (regla incumplida, dos reglas, corrección, resumen de fila con varios campos, campo sin columna, revalidación tras mapear); verificar que fallan
- [x] 1.2 Implementar D5 en `ImportManager` con sus XML docs; verificar con `dotnet test --project KUtilitiesCore.DataTests`, incluidas las pruebas de importación multi-fuente

## 2. Capa compartida (`Data.Wizard`, TDD)

- [x] 2.1 Escribir las pruebas del controlador (en `KUtilitiesCore.Data.WPFTests/Wizard`) para validación tras carga síncrona y asíncrona, mapeo resuelto en `LoadCompleted`, cero filas tras errores, 100 000 filas y carga reentrante; verificar que fallan
- [x] 2.2 Escribir las pruebas de `CanImport` (errores, corrección, datos obsoletos) y de `ValidationFailed` (regla que lanza `InvalidOperationException`, sin `LoadFailed`, recuperación al recargar); verificar que fallan
- [x] 2.3 Añadir `ValidationFailedEventArgs` y `ValidationFailed` e implementar D1, D3 y D4 con sus XML docs; verificar que 2.1 y 2.2 pasan

## 3. Asistente WPF (TDD)

- [x] 3.1 Escribir las pruebas del ViewModel: comando de importar deshabilitado tras cargar con errores y rehabilitado al corregir celda y mapeo, aviso singular y plural, prioridad de datos obsoletos, cero filas y fallo de validación con mensaje; verificar que fallan
- [x] 3.2 Añadir los textos a `Properties/Strings.resx` y `Strings.Designer.cs`, confirmando con el desarrollador la retirada de `ImportWizard_DataErrorsStatus`; verificar las pruebas de localización
- [x] 3.3 Adaptar `ImportWizardViewModel` (D3, D4, D6); verificar que 3.1 pasa
- [x] 3.5 Escribir las pruebas y añadir número e icono de fila (D8) en `DataGridErrorBehavior` y numeración desde 1 en `WizardRowErrorIndexConverter`; verificar con `dotnet test --project KUtilitiesCore.Data.WPFTests`
- [x] 3.4 Añadir el cursor de espera en `ImportWizardWindow` (D7) con una prueba STA que compruebe que se pone y se retira; verificar con `dotnet test --project KUtilitiesCore.Data.WPFTests`

## 4. Asistente WinForms (TDD)

- [x] 4.1 Escribir en `KUtilitiesCore.Data.WinTests` las pruebas de botón deshabilitado tras cargar con errores y rehabilitado al corregir celda y mapeo, aviso con conteo, prioridad de datos obsoletos, archivo vacío tras uno con errores y fallo de validación; verificar que fallan
- [x] 4.2 Añadir los textos a `Properties/Resources.resx` y `Resources.Designer.cs`; verificar con build sin warnings
- [x] 4.3 Adaptar `ImportWizardForm` (D3, D4, D6, D7) con sus XML docs; verificar que 4.1 pasa
- [x] 4.4 Escribir las pruebas y añadir número e icono de fila en la vista previa y numeración desde 1 en la lista de errores (D8); verificar con `dotnet test --project KUtilitiesCore.Data.WinTests`

## 5. Verificación (OBLIGATORIO)

- [x] 5.1 Revisar y actualizar las pruebas existentes afectadas (p. ej. `BtnImport_PerformClick_InvalidData_ShouldNotCloseWithOk`, `BtnImport_ModalDialog_InvalidData_ShouldNotCloseWithOk`, `MappingChange_ShouldTrigger_SilentRevalidationPath`), citando el requisito que cambia cada expectativa; verificar los tres proyectos de pruebas
- [x] 5.2 Ejecutar `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` con cero warnings
- [x] 5.3 Ejecutar `dotnet test --project` de `DataTests`, `Data.WPFTests` y `Data.WinTests`, y `dotnet test --solution KUtilitiesCore.sln`
- [x] 5.4 Crear `openspec/changes/import-wizard-validate-on-load/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias.md`
- [x] 5.5 Redactar en `reports/` el checklist manual de UI para ambos asistentes: errores visibles al cargar (celdas, lista, filtro), botón y aviso, corrección por celda y por mapeo, número e icono de fila con tooltip (también filtrando), celda en edición, archivo vacío, archivo de 100 000 filas con cursor de espera
- [x] 5.6 El desarrollador ejecuta el checklist manual; registrar su resultado en `reports/`

## 6. Documentación (OBLIGATORIO)

- [x] 6.1 Actualizar `docs/KUtilitiesCore.Data.md`, `.Data.Wizard.md`, `.Data.WPF.md` y `.Data.Win.md` (skill `update-docs`) con el nuevo comportamiento, el evento y las incompatibilidades; verificar los enlaces
- [x] 6.2 Proponer al desarrollador el texto para `docs/adr/ARCHITECTURE.md` §4.4 (validación al cargar y pintado de reglas) y aplicarlo solo con su aprobación (archivo protegido); registrar la decisión
- [x] 6.3 Actualizar `docs/PLAN.md`, añadir la entrada en `docs/WORKLOG.md` (con nota de migración para la próxima versión mayor) y las trampas nuevas en `docs/PITFALLS.md`; verificar que el diff las contiene
