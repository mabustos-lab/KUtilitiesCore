# Tasks — data-wpf-localize-ui-texts (P-08)

**Resumen:** un solo origen de textos de interfaz (responsabilidad única). **Capas:** `Data.WPF` y `Data.WPFTests`; sin cambios en abstracciones ni `.csproj`. **Orden:** 0 → 5. **Casos límite:** cultura sin traducción, título `null` frente a vacío, plantillas con valores; no aplican concurrencia ni grandes volúmenes. **Errores:** no se añade ninguna excepción. **Dependencias:** ninguna nueva.

## 0. Rama (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Confirmar la rama `feature/data-wpf-resx`, creada desde `Dev-NET10`; verificar con `git branch --show-current`

## 1. Recurso y clase tipada (TDD)

- [x] 1.1 Escribir en `KUtilitiesCore.Data.WPFTests` la prueba de correspondencia claves-propiedades y la de respaldo en `en-US` y `fr-FR`; verificar que fallan
- [x] 1.2 Crear `Properties/Strings.resx`, `Properties/Strings.Designer.cs` con XML docs y `NeutralResourcesLanguage("es")`; verificar que las pruebas de 1.1 pasan

## 2. Vistas XAML (TDD)

- [x] 2.1 Escribir la prueba que rechaza literales con palabras en el XAML y las pruebas STA que comparan etiquetas de las cuatro vistas con el recurso; verificar que la primera falla
- [x] 2.2 Migrar `CsvConfigControl` y `ExcelConfigControl`; verificar sus pruebas
- [x] 2.3 Migrar `ImportWizardWindow.xaml` y `MessageDialogWindow.xaml`; verificar que todas las pruebas de 2.1 pasan

## 3. Código C# (TDD)

- [x] 3.1 Añadir pruebas de los textos observables: aviso con número de errores, etiquetas de separadores, filtro de apertura y título por defecto de exportación en lo que se pueda probar sin abrir diálogos; verificar que pasan o fallan según lo esperado antes de migrar
- [x] 3.2 Migrar `ImportWizardViewModel` y `CsvConfigViewModel`; verificar con `dotnet test --project KUtilitiesCore.Data.WPFTests`
- [x] 3.3 Migrar `ImportWizardWindow.xaml.cs` y `MessageDialogWindow.xaml.cs`; verificar con las pruebas del proyecto
- [x] 3.4 Migrar `Exporter` y cambiar `titleDialog` a `string? = null` con su XML doc; verificar con build sin warnings
- [x] 3.5 Revisar con una búsqueda de literales que solo quede `IgnoreSourceColumn` como texto de interfaz; anotar el resultado en el reporte

## 4. Verificación (OBLIGATORIO)

- [x] 4.1 Revisar y actualizar las pruebas unitarias existentes afectadas; verificar que el proyecto de pruebas pasa
- [x] 4.2 Ejecutar `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` con cero warnings
- [x] 4.3 Ejecutar las pruebas de `KUtilitiesCore.Data.WPFTests` y `dotnet test --solution KUtilitiesCore.sln`
- [x] 4.4 Crear `openspec/changes/data-wpf-localize-ui-texts/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias.md`
- [x] 4.5 Redactar en `reports/` el checklist manual de UI (asistente CSV y Excel, mensajes, confirmación y exportación)
- [x] 4.6 El desarrollador ejecuta el checklist manual; registrar su resultado en `reports/`

## 5. Documentación (OBLIGATORIO)

- [x] 5.1 Actualizar la wiki de `Data.WPF` y anotar que `titleDialog` es anulable (skill `update-docs`); verificar los enlaces
- [x] 5.2 Corregir la frase «todavía no tiene archivos de recursos» de `docs/ia-harness-wpf.md` §2.1 y el hallazgo equivalente de `docs/MEMORY.md`, registrando la excepción «(Ignorar)»
- [x] 5.3 Actualizar `docs/PLAN.md` y añadir la entrada en `docs/WORKLOG.md`
