# Proposal

## Why

`Data.WPF` tiene sus textos de interfaz escritos en XAML y C#, en contra de `docs/ia-harness-wpf.md` §2 (cero cadenas literales). El desarrollador decidió el 2026-12-03 (`Q-03`, tarea `P-08`) migrarlos a un `.resx` neutro en español, sin traducciones por ahora.

## What Changes

- Nuevo recurso neutro en español en `KUtilitiesCore.Data.WPF` con su clase fuertemente tipada.
- Las cuatro vistas (`ImportWizardWindow`, `CsvConfigControl`, `ExcelConfigControl`, `MessageDialogWindow`) y el código (`ImportWizardViewModel`, `CsvConfigViewModel`, `ImportWizardWindow`, `MessageDialogWindow`, `Exporter`) toman sus textos visibles de ese recurso. Los textos no cambian.
- `Exporter.ShowExportDataDialog`: el parámetro `titleDialog` pasa de `string titleDialog = "Guardar exportación de datos."` a `string? titleDialog = null`; con `null` se usa el texto del recurso.
- `FieldMappingItem.IgnoreSourceColumn` **se mantiene como `const`** (decisión del desarrollador, 2026-12-03): es el único literal de interfaz que queda.

## Capabilities

### New Capabilities

- `wpf-ui-localization`: origen de los textos visibles de `Data.WPF` en recursos, con español como cultura neutra.

### Modified Capabilities

Ninguna: `import-wizard` y `data-export-dialog` conservan su comportamiento observable.

## Impact

- **Proyectos afectados:** `KUtilitiesCore.Data.WPF` y `KUtilitiesCore.Data.WPFTests`.
- **No se tocan:** `Data` y `Data.Wizard` (sus mensajes y el filtro de exportación compartido son de otra capa y los usa también WinForms), `Data.Win` (fuera de `P-08`), `MVVM` (no cambia el contrato de mensajes) ni `DataAccess` y sus implementaciones (sin relación).
- **API pública:** se añade `KUtilitiesCore.Data.WPF.Properties.Strings`; `titleDialog` pasa a anulable. Compatible en código y binario; quien ya compiló sigue pasando el texto anterior, que es idéntico.
- **Dependencias y `.csproj`:** sin cambios.
- Parte de la decisión `Q-03` y del change archivado `wpf-import-wizard`.

## Fuera de alcance

- Traducciones (`.en.resx` u otras) y cambio de idioma en tiempo de ejecución.
- Mensajes de excepción y de log.
- Textos que llegan de `Data`, `Data.Wizard` o de la aplicación consumidora.
- Textos de `Data.Win`.
- Corregir o reescribir textos existentes.
