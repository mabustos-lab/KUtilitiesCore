# Design

## Context

`Data.WPF` no tiene ningún `.resx`. Los literales visibles están en las cuatro vistas, en `ImportWizardViewModel`, `CsvConfigViewModel`, `ImportWizardWindow.xaml.cs`, `MessageDialogWindow.xaml.cs` y `Exporter`. El proyecto es una biblioteca SDK (`net10.0-windows`) que se compila con `dotnet build`, donde el generador de Visual Studio no se ejecuta.

## Goals / Non-Goals

**Goals:** un único origen de textos, utilizable desde XAML y C#, sin cambiar `.csproj` ni textos.

**Non-Goals:** servicio de localización o cambio de idioma en caliente (`ILocalizationService`): no hay traducciones.

## Decisions

### Contrato
`Properties/Strings.resx` con `Properties/Strings.Designer.cs`, espacio de nombres `KUtilitiesCore.Data.WPF.Properties`:

```csharp
/// <summary>Textos de interfaz de KUtilitiesCore.Data.WPF.</summary>
public static class Strings
{
    /// <summary>Cultura usada al resolver; null = CultureInfo.CurrentUICulture.</summary>
    public static CultureInfo? Culture { get; set; }

    /// <summary>Gestor de los recursos incrustados.</summary>
    public static ResourceManager ResourceManager { get; }

    // Una propiedad string de solo lectura por clave.
}
```

Claves en inglés con la forma `Area_Meaning` (`ImportWizard_WindowTitle`, `Export_NoDataMessage`, `Common_AcceptButton`); las plantillas terminan en `Format` y usan marcadores numerados.

- **Clase pública:** `{x:Static}` y las pruebas la usan sin `InternalsVisibleTo`. Alternativa rechazada: `internal`, por el riesgo de que `x:Static` no la resuelva y porque las pruebas no podrían verla.
- **`Designer.cs` escrito y versionado**, como `KUtilitiesCore/Properties/Resources.Designer.cs`. Alternativa rechazada: generarlo con `StronglyTypedClassName` de MSBuild, que exige tocar un `.csproj` protegido. Una prueba comprueba que claves y propiedades coinciden.
- **Cultura neutra:** `[assembly: NeutralResourcesLanguage("es")]` en un `.cs` del proyecto.

### XAML
`Text="{x:Static p:Strings.Key}"`; el contador de filas usa `StringFormat={x:Static p:Strings.ImportWizard_LoadedRowsFormat}`. Quedan como literales los símbolos sin palabras (`...`, glifos de iconos).

### C#
- Las plantillas se aplican con `string.Format(CultureInfo.CurrentCulture, ...)`.
- El filtro de apertura toma las descripciones del recurso y mantiene los patrones en código.
- `CsvConfigViewModel.DefaultDelimiterOptions` lee las etiquetas al inicializarse (una vez por proceso; suficiente sin cambio de idioma en caliente).
- `Exporter.ShowExportDataDialog(this DataTable dt, string? titleDialog = null, string defaulFilename = "")`: solo `null` activa el texto por defecto; una cadena vacía se respeta, como hoy.

### «(Ignorar)»
Se conserva `public const string IgnoreSourceColumn` (decisión del desarrollador). Alternativa rechazada: propiedad leída del recurso, incompatible con la API publicada. Además es un valor centinela que se compara, así que traducirlo exigiría separar valor y etiqueta; queda para cuando haya traducciones.

Sin hilos ni recursos que liberar nuevos: `ResourceManager` es seguro entre hilos y vive con el proceso.

## Reutilización

Se reutiliza el patrón `.resx` más `Designer.cs` ya presente en `KUtilitiesCore` (`docs/reuse-first.md`). No se centralizan los textos en `KUtilitiesCore` porque son propios de esta interfaz. `Data.Win` también tiene «(Ignorar)» como literal: dos repeticiones, no se extrae.

## Risks / Trade-offs

- [`Designer.cs` desincronizado del `.resx`] → prueba de correspondencia en ambos sentidos.
- [Un texto copiado con errores] → pruebas de valores en los casos de la spec y checklist manual.
- [La prueba que inspecciona XAML depende de la ruta del código fuente] → localiza la raíz buscando `KUtilitiesCore.sln` y falla con un mensaje claro si no la encuentra.
- [`x:Static` solo falla al cargar la vista] → pruebas en hilo STA que instancian las vistas.
