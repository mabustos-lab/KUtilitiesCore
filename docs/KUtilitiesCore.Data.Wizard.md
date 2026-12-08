---
proyecto: KUtilitiesCore.Data.Wizard
tipo: biblioteca
namespace_raiz: KUtilitiesCore.Data.Wizard
target_framework: net10.0
lenguaje: C# latest (C# 14 con el SDK 10.0.x fijado en global.json)
nullable: enable
paquete_nuget: KUtilitiesCore.Data.Wizard (PackageId implícito; GeneratePackageOnBuild=False)
ruta: KUtilitiesCore.Data.Wizard/KUtilitiesCore.Data.Wizard.csproj
---

<!-- Mantenido por agentes según AGENTS.md. Puede regenerarse por completo con el prompt de Wiki. -->

# KUtilitiesCore.Data.Wizard

> Orquestación compartida del asistente de importación de datos, agnóstica del framework de interfaz: carga, revalidación con debounce, exposición neutral de errores e importación final.
> Punto de entrada: `ImportWizardController`.

## 1. Descripción general y propósito

- Namespace raíz: `KUtilitiesCore.Data.Wizard`. Namespace público adicional: `.Configuration`.
- Rol: encapsula el ciclo de vida de un asistente de importación sobre `ImportManager` ([KUtilitiesCore.Data](KUtilitiesCore.Data.md)). Las vistas (WinForms o WPF) se limitan a enlazar sus controles con el controlador. Consumido por [KUtilitiesCore.Data.Win](KUtilitiesCore.Data.Win.md) y [KUtilitiesCore.Data.WPF](KUtilitiesCore.Data.WPF.md).
- El proyecto no contiene UI ni temporizadores concretos: el debounce se inyecta mediante `IWizardDebounceTimer`.
- Archivos: `ImportWizardController.cs`, `ImportCompletedEventArgs.cs`, `LoadFailedEventArgs.cs`, `ValidationFailedEventArgs.cs`, `WizardRowError.cs`, `IWizardDebounceTimer.cs`, `Configuration/IImportConfigControl.cs`.

## 2. Guía de inicio rápido

### Ejemplo 1: cargar y consultar el estado

```csharp
using KUtilitiesCore.Data.DataImporter;
using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.Wizard;

public static class Ejemplo1
{
    public static async Task<bool> CargarAsync(string rutaCsv)
    {
        var definiciones = new FieldDefinitionCollection();
        definiciones.Add("Name", "Nombre");
        definiciones.Add("Edad", "Edad", fieldType: typeof(int));

        using var controller = new ImportWizardController(definiciones);
        controller.FileName = rutaCsv;

        bool cargado = await controller.LoadAsync(new CsvSourceReader(rutaCsv));
        return cargado && controller.CanImport;
    }
}
```

### Ejemplo 2: importar y reaccionar a los eventos

```csharp
using KUtilitiesCore.Data.DataImporter;
using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.Wizard;

public static class Ejemplo2
{
    public static void Importar(FieldDefinitionCollection definiciones, string rutaCsv)
    {
        using var controller = new ImportWizardController(definiciones);
        controller.LoadFailed += (_, e) => Console.WriteLine($"Fallo de carga: {e.Exception.Message}");
        controller.ErrorsChanged += (_, _) =>
        {
            foreach (WizardRowError error in controller.RowErrors)
                Console.WriteLine($"Fila {error.RowIndex} / {error.FieldDisplayName}: {error.Message}");
        };

        controller.ValidationFailed += (_, e) => Console.WriteLine($"Fallo al validar: {e.Exception.Message}");

        // Load también valida: ErrorsChanged se dispara antes de que retorne.
        if (!controller.Load(new CsvSourceReader(rutaCsv)))
            return;

        ImportCompletedEventArgs resultado = controller.Import();
        Console.WriteLine(resultado.IsValid
            ? $"Filas importadas: {controller.ResultData?.Rows.Count}"
            : $"Errores: {resultado.ErrorCount}");
    }
}
```

### Ejemplo 3: temporizador de debounce propio

```csharp
using KUtilitiesCore.Data.Wizard;

public sealed class TemporizadorSimple : IWizardDebounceTimer, IDisposable
{
    private readonly System.Timers.Timer _timer = new() { AutoReset = false };

    public TemporizadorSimple() => _timer.Elapsed += (_, _) => Elapsed?.Invoke(this, EventArgs.Empty);

    public event EventHandler? Elapsed;

    public void Start(int intervalMilliseconds)
    {
        _timer.Stop();
        _timer.Interval = intervalMilliseconds;
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    public void Dispose() => _timer.Dispose();
}
```

### Flujo

```mermaid
flowchart LR
    A["Vista UI"] --> B["ImportWizardController"]
    B --> C["ImportManager"]
    B --> D["IWizardDebounceTimer"]
    B --> E["WizardRowError"]
    F["IImportConfigControl"] --> A
    C --> G["IDataSourceReader"]
```

```mermaid
sequenceDiagram
    participant UI
    participant Ctl as ImportWizardController
    participant Tmr as IWizardDebounceTimer
    UI->>Ctl: LoadAsync(reader)
    Ctl-->>UI: LoadCompleted
    Ctl-->>UI: ErrorsChanged o ValidationFailed (solo con filas)
    UI->>Ctl: ScheduleSilentRevalidation()
    Ctl->>Tmr: Start(interval)
    Tmr-->>Ctl: Elapsed
    Ctl-->>UI: ErrorsChanged
    UI->>Ctl: Import()
    Ctl-->>UI: ImportCompleted
```

## 3. Referencia del API principal

### `KUtilitiesCore.Data.Wizard`

| Tipo | Miembros |
|---|---|
| `ImportWizardController : IDisposable` (sealed) | Constructor `(FieldDefinitionCollection fieldDefinitions, ImportManager? importManager = null, IWizardDebounceTimer? debounceTimer = null)`; constantes `DefaultDebounceIntervalMilliseconds = 400`, `HasErrorColumnName = "_HasError"`; propiedades `FileName` (lectura/escritura), `LoadedDataView` (`DataView?`), `IsLoading`, `IsDataStale`, `ResultData` (`DataTable?`), `CanImport`, `ActiveRowCount`, `RowErrors` (`IReadOnlyList<WizardRowError>`), `ActiveDefinitionsResolver` (`Func<FieldDefinitionCollection>?`) |
| Eventos | `LoadCompleted` (`EventHandler`), `LoadFailed` (`EventHandler<LoadFailedEventArgs>`), `ImportCompleted` (`EventHandler<ImportCompletedEventArgs>`), `ErrorsChanged` (`EventHandler`), `ValidationFailed` (`EventHandler<ValidationFailedEventArgs>`) |
| Métodos | `bool Load(IDataSourceReader)`, `Task<bool> LoadAsync(IDataSourceReader)`, `void Reset()`, `bool Revalidate()`, `bool RevalidateSilently()`, `static DataView CreateErrorsOnlyView(DataTable)`, `void ScheduleSilentRevalidation()`, `void InvalidateData()`, `void DiscardResult()`, `ImportCompletedEventArgs Import()`, `void Dispose()` |
| `ImportCompletedEventArgs : EventArgs` (sealed) | `ImportCompletedEventArgs(bool isValid, int errorCount)`; `IsValid`, `ErrorCount` |
| `LoadFailedEventArgs : EventArgs` (sealed) | `LoadFailedEventArgs(Exception exception)`; `Exception` |
| `ValidationFailedEventArgs : EventArgs` (sealed) | `ValidationFailedEventArgs(Exception exception)`, `ValidationFailedEventArgs(Exception exception, bool isBackground)`; `Exception`, `IsBackground` |
| `WizardRowError` (sealed) | `WizardRowError(int rowIndex, string fieldName, string fieldDisplayName, string message)`; `RowIndex` (-1 sin fila), `FieldName`, `FieldDisplayName`, `Message` |
| `IWizardDebounceTimer` | `event EventHandler? Elapsed`, `void Start(int intervalMilliseconds)`, `void Stop()` |

Comportamiento verificado en `KUtilitiesCore.Data.WPFTests/Wizard/ImportWizardControllerTests.cs`: tras `LoadAsync` la tabla del lector se adopta sin clonar y `LoadedDataView.Table` es esa misma instancia; una segunda carga mientras `IsLoading` es `true` devuelve `false` y no lee la fuente; asignar `FileName = string.Empty` reinicia el estado (`LoadedDataView` y `ResultData` pasan a `null`, `CanImport` a `false`).

#### Validación al cargar

- `Load` / `LoadAsync` adoptan la tabla, disparan `LoadCompleted` y, si hay filas, validan en el hilo del llamador con `IsLoading` todavía en `true`. El mapeo que se use se prepara en `LoadCompleted` (`ActiveDefinitionsResolver`).
- `CanImport` es `true` solo con filas sin borrar, datos vigentes y una validación completada sin errores; durante `LoadCompleted` es `false`.
- Si la validación inicial lanza, la carga sigue siendo exitosa (no hay `LoadFailed`), se dispara `ValidationFailed`, no hay resultado, la tabla queda sin marcas parciales y `CanImport` es `false` hasta completar una carga o una revalidación.
- Un archivo sin filas no se valida y descarta los errores anteriores.
- La validación es síncrona; con archivos muy grandes (del orden de 100 000 filas) dura varios segundos: la vista debe mostrar un indicador de espera.

#### Borrado de filas

- El controlador observa `DataTable.RowDeleted` en la tabla adoptada y programa una revalidación diferida; deja de observarla al reiniciarse, al adoptar otra y en `Dispose`. Sin temporizador inyectado no revalida.
- La fila borrada pierde sus marcas de error en el acto, también sin temporizador: `table.HasErrors` del llamador no la cuenta.
- `ActiveRowCount` cuenta las filas sin borrar. Si es cero, `CanImport` es `false`, y la revalidación diferida descarta resultado y errores (sin error general) y dispara `ErrorsChanged`.
- Vaciar la tabla con `DataTable.Clear()` mientras el asistente la usa no está soportado.

#### Fallo de la revalidación en segundo plano

- Si la revalidación diferida lanza, la excepción no se propaga: se descarta el resultado, se retiran las marcas, `CanImport` es `false` y se dispara `ValidationFailed` con `IsBackground` en `true`.
- `Revalidate()` e `Import()` explícitos siguen propagando la excepción y no disparan el evento.
- `RevalidateSilently()` revalida en el acto con el mismo comportamiento que la diferida: es la que usan las vistas tras una edición. Devuelve `false` si hay errores, no hay datos o filas vigentes, o la validación falló.

#### Excepciones de los suscriptores

Solo se protegen la lectura del origen y la validación; los eventos se disparan después, con el estado ya completo. La excepción de un manejador de `LoadCompleted`, `ErrorsChanged` o `ValidationFailed` llega a quien disparó el evento (`Load`, `LoadAsync`, `Revalidate()`, `RevalidateSilently()` o el temporizador de la interfaz) y nunca se notifica como `LoadFailed` ni como `ValidationFailed`. Al recargar con errores previos, `ErrorsChanged` se dispara una sola vez, después de `LoadCompleted` y de la validación.

> **Incompatibilidad de comportamiento** (change `fix-wizard-revalidation-followups`): antes, un manejador que lanzaba se presentaba como fallo de lectura o de una regla.

> **Cambio de comportamiento** (change `fix-wizard-revalidation-failures`): quien escuche `ValidationFailed` recibe también los fallos en segundo plano; distínguelos con `IsBackground`.

> **Incompatibilidades de comportamiento** (change `import-wizard-validate-on-load`): `Load`/`LoadAsync` validan (disparan `ErrorsChanged`, aplican `DefaultValue` en la tabla y materializan `ResultData` si todo es válido, aunque el usuario luego cancele) y `CanImport` es `false` con errores.

### `KUtilitiesCore.Data.Wizard.Configuration`

| Tipo | Miembros |
|---|---|
| `IImportConfigControl` | `event EventHandler? OptionsChanged`, `void Initialize(string fileName)`, `IParsingOptions GetParsingOptions()` |

## 4. Dependencias y paquetes

No hay `PackageReference` directos.

| Referencia de proyecto | Wiki |
|---|---|
| `KUtilitiesCore.Data/KUtilitiesCore.Data.csproj` | [KUtilitiesCore.Data](KUtilitiesCore.Data.md) |

Acoplamientos notables: usa `ImportManager`, `IDataSourceReader`, `IParsingOptions` (Data) y `FieldDefinitionCollection` (KUtilitiesCore, de forma transitiva). No referencia WinForms ni WPF.

## 5. Reglas de arquitectura y restricciones

| Regla | Evidencia |
|---|---|
| Agnóstico de UI: el debounce se inyecta por `IWizardDebounceTimer` | `IWizardDebounceTimer.cs`, `KUtilitiesCore.Data.Wizard.csproj` (sin referencias de UI) |
| Solo una carga simultánea; la segunda devuelve `false` | `ImportWizardController.cs`, `KUtilitiesCore.Data.WPFTests/Wizard/ImportWizardControllerTests.cs` |
| La tabla cargada no se clona; el controlador no la dispone en `Reset` | `ImportWizardController.cs` (comentario de `Reset`), tests |
| `Dispose` libera el debounce, el resultado tipado y el `ImportManager` | `ImportWizardController.cs` (comentario de `Dispose`) |

### Qué NO hacer

- No añadir referencias a WinForms/WPF en este proyecto.
- No modificar `DataView`/`DataTable` expuestos desde otro hilo: los eventos se disparan en el contexto del llamador.
- No usar la presencia de `ResultData` como señal de que el usuario aceptó: existe desde la carga si los datos son válidos; es `null` si la última validación falló.
- No usar el nombre de columna `_HasError` en las tablas de origen: está reservado (`HasErrorColumnName`).

### Puntos de extensión

- Implementar `IWizardDebounceTimer` con el temporizador del framework de UI.
- Implementar `IImportConfigControl` en los paneles de configuración CSV/Excel de cada UI.
- Asignar `ActiveDefinitionsResolver` para que la revalidación use el mapeo activo de la vista.
- Inyectar un `ImportManager` preconfigurado en el constructor.
