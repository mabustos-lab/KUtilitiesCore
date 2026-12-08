# Guía de Normas y Estándares para IA Harness: Desarrollo en WPF, Multilenguaje, Rendimiento y Pruebas Unitarias

> **Uso (agente):** léela antes de crear o modificar código de `KUtilitiesCore.Data.WPF` (vistas XAML, ViewModels, servicios de mensajes) y de `KUtilitiesCore.MVVM` cuando el cambio afecte a WPF. Actualízala solo por decisión del desarrollador.
> **Adaptación para KUtilitiesCore (2026-11-30):** el estándar viene del repositorio base IA-Harness, escrito para un *cliente* WPF. Aquí WPF es una **librería de componentes** (`Data.WPF`, `net10.0-windows`) que consumen otras aplicaciones; las directivas 5-7, la sección 2.1 y el checklist están ajustados a ese papel. La plantilla de la sección 6 ilustra un módulo de una aplicación consumidora (`Contoso.*` es un nombre ficticio). Para WinForms (`Data.Win`) aplica `docs/ia-harness-winforms.md`.

Esta guía define las reglas de programación de obligatorio cumplimiento para asistentes de inteligencia artificial (IA Harness) al generar, refactorizar o revisar código en proyectos de **Windows Presentation Foundation (WPF)** en .NET. Su objetivo es garantizar una arquitectura profesional, limpia, mantenible, completamente preparada para pruebas unitarias (Unit Testing) y optimizada a nivel de rendimiento y gestión de memoria.

---

## 1. Directivas Generales para el Harness de IA

Al recibir la instrucción de codificar o modificar cualquier sección en WPF, la IA debe aplicar de manera estricta los siguientes principios:

1. **Separación Categórica de Responsabilidades (MVVM)**: La vista (`XAML`) solo debe ocuparse de la representación visual. La lógica de presentación reside en el `ViewModel` y la lógica de negocio en el `Model` o servicios inyectados.
2. **Cero Cadenas de Texto Harcodeadas**: Queda terminantemente prohibido incluir textos literales visibles en XAML o C#. Todo texto debe provenir de archivos de recursos (`.resx`) estructurados para soporte multi-idioma.
3. **Diseño Testeable por Construcción**: Ningún `ViewModel` debe depender directamente de controles de UI (`System.Windows.Controls`, `Window`, `MessageBox`, etc.). Todas las dependencias e interacciones externas deben abstraerse mediante interfaces inyectables.
4. **Eficiencia e Inmunidad a Fugas de Memoria**: Aplicar patrones de notificaciones explícitas (`INotifyPropertyChanged`), sincronización de hilos segura y virtualización de interfaz por defecto.
5. **Reutilizar antes de construir (KUtilitiesCore)**: La base de los ViewModels, los comandos síncronos, el enlace de eventos y el contrato de mensajes salen de `KUtilitiesCore.MVVM`. Dentro de esta solución se referencia con `ProjectReference` (así lo hace `Data.WPF`); una aplicación consumidora lo referencia **solo por NuGet** (`PackageReference` con versión fija), nunca con un `HintPath` a un `.dll` local. Antes de escribir un componente propio, sigue `docs/reuse-first.md`.
6. **La presentación no accede a datos**: Los componentes de `Data.WPF` no usan `Microsoft.Data.SqlClient` ni cadenas de conexión: los datos llegan por la orquestación agnóstica de UI (`KUtilitiesCore.Data.Wizard`, `ImportManager` de `KUtilitiesCore.Data`) o por los servicios que inyecta la aplicación consumidora (`AGENTS.md` §4).
7. **Espacios de nombres y pruebas del proyecto**: El código vive en `KUtilitiesCore.Data.WPF.*` (nombres de tipos y miembros en inglés). Las pruebas usan MSTest (ADR-002) en `KUtilitiesCore.Data.WPFTests`, con dobles manuales o Moq, y nombres de prueba en inglés.

---

## 2. Regla 1: Recursos y Soporte Multilenguaje (Localización/Globalización)

### 2.1. Estructura de Archivos de Recursos
* **Archivos `.resx` Centralizados**: Todos los textos de la interfaz deben almacenarse en archivos de recursos globales (p. ej., `Resources.resx` para la cultura neutra/por defecto, `Resources.en.resx`, `Resources.es.resx`).
* **Cultura Neutra Declarada**: Se debe declarar explícitamente el atributo `[assembly: NeutralResourcesLanguage("es")]` en la configuración de ensamblado para evitar búsquedas fallidas de ensamblados satélite durante el inicio.
* **En KUtilitiesCore**: `KUtilitiesCore` ya usa `.resx` con cultura neutra y `en-US` (`Properties/Resources.resx`, `ValidationAtrributesStrings.resx`) y `Data.Win` tiene `.resx` por control. En `Data.WPF` los textos salen de `Properties/Strings.resx` (cultura neutra `es`, sin traducciones) con `Strings.Designer.cs` mantenido a mano; la única excepción es la constante `FieldMappingItem.IgnoreSourceColumn` («(Ignorar)»). Un change que toque textos de `Data.WPF` los agrega al `.resx`.

### 2.2. Consumo en XAML
* **Enlace Estático a Recursos**: Enlazar los textos mediante la extensión de marcado `{x:Static}` apuntando a la clase fuertemente tipada de recursos generada automáticamente:
  ```xaml
  <!-- CORRECTO: Texto localizado desde recursos -->
  <TextBlock Text="{x:Static res:Strings.StringKey_WelcomeTitle}" Style="{StaticResource TitleStyle}" />
  <Button Content="{x:Static res:Strings.StringKey_ButtonSave}" Command="{Binding SaveCommand}" />

  <!-- INCORRECTO: Texto hardcodeado -->
  <TextBlock Text="Bienvenido al Sistema" />
  ```
* **Localización Dinámica/Cambio de Idioma en Tiempo de Ejecución**: Cuando la aplicación requiera cambiar de idioma en caliente, abstraer la resolución de texto mediante un servicio de localización (`ILocalizationService`) o un proveedor de recursos dinámico enlazado al `ViewModel`.

### 2.3. Formateo y Muestreo de Datos
* Evitar concatenar cadenas en C# o XAML para construir oraciones con valores variables. Utilizar plantillas con marcadores de posición localizables en el `.resx` (ej. `StringKey_UserGreeting` = `"Hola, {0}"`) y formatear mediante `string.Format` respetando la `CultureInfo.CurrentCulture` o `CultureInfo.CurrentUICulture`.

---

## 3. Regla 2: Arquitectura MVVM y Preparación para Pruebas Unitarias (Unit Testing)

### 3.1. Reglas Estrictas del ViewModel
* **Aislamiento de la UI**: La capa ViewModel no debe importar namespaces como `System.Windows`, `System.Windows.Controls` ni hacer referencia a elementos de la vista (`Window`, `Page`, `FrameworkElement`). Única excepción: `System.Windows.Data.BindingOperations`, y solo para `EnableCollectionSynchronization` (4.1).
* **Inyección de Dependencias (DI)**: Inyectar todos los servicios requeridos en el constructor del `ViewModel`: `ISupportMessageService` (avisos y confirmaciones, de `KUtilitiesCore.MVVM`), `INavigationService`, los servicios de datos de la capa agnóstica de UI (p. ej. el controlador de `KUtilitiesCore.Data.Wizard`) en lugar de un `IDataService` genérico, y `ILocalizationService` solo si el idioma cambia en caliente.

### 3.2. Implementación de Notificación de Cambios y Boilerplate
* Todos los `ViewModels` y clases del modelo expuestas a la interfaz deben implementar `INotifyPropertyChanged`.
* **Todo ViewModel hereda de `ViewModelHelperBase`** (paquete NuGet `KUtilitiesCore.MVVM`, sin dependencia de WPF), que ya implementa `INotifyPropertyChanged`. No se escribe un `ViewModelBase` propio. Las propiedades notifican con `this.SetVMValue(ref campo, valor)`, un método de extensión de `KUtilitiesCore.MVVM` que compara, asigna y notifica solo si el valor cambió (admite `onPropertyChanging`, para cancelar el cambio, y `onPropertyChanged`, para reaccionar a él).
  ```csharp
  using System.ComponentModel;
  using KUtilitiesCore.MVVM;

  public sealed class ExampleViewModel : ViewModelHelperBase
  {
      // Anulable por la firma de SetVMValue (ref TProperty?); el getter nunca devuelve null.
      private string? _name;

      public string Name
      {
          get => _name ?? string.Empty;
          set => this.SetVMValue(ref _name, value);
      }

      // Miembros abstractos de la base: se dejan vacíos cuando no hacen falta.
      public override void OnLoaded() { }
      public override void OnDestroy() { }
      protected override void OnClose(CancelEventArgs e) { }
      protected override void UpdateCommands() { }
  }
  ```
* **Campos de referencia con `SetVMValue`:** la firma recibe `ref TProperty?`, así que un campo `string` (u otro tipo de referencia) no anulable da CS8601 y, con `TreatWarningsAsErrors`, el proyecto no compila. Declara el campo anulable y que el getter devuelva un valor no nulo (`_campo ?? string.Empty`), como en el ejemplo. No uses `#pragma` para suprimir la advertencia. Los tipos de valor (`bool`, `int`, `enum`) no tienen el problema (`docs/PITFALLS.md`, P-017).
* **Referencia al paquete:** solo por NuGet y con versión fija, por ejemplo `<PackageReference Include="KUtilitiesCore.MVVM" Version="2.0.1.1" />` (versión publicada en nuget.org al 2026-11-22; sube la versión de forma deliberada). Nunca `HintPath` a un `.dll` local ni `ProjectReference` a la copia del repositorio.
* La base ya ofrece `IsLoading` (con notificación) y `Title`: úsalos en lugar de duplicarlos, y asigna `Title` desde el `.resx`. **No te suscribas a `MessageStatusLoadingChanged`:** su texto ("Trabajando...") está fijo en la biblioteca y no es localizable; para mostrar un estado, expón una propiedad propia con texto del `.resx`.

### 3.3. Manejo de Interacciones mediante Comandos (`ICommand`)
* **Uso Exclusivo de Comandos**: Las interacciones del usuario (clics, selecciones, accesos directos) deben gestionarse mediante `ICommand`. Evitar controladores de eventos en el código adyacente (`code-behind`).
* **Comandos síncronos:** se crean con `RelayCommand<TViewModel>.Create` de `KUtilitiesCore.MVVM`, a partir de una **expresión** que llama a un método del ViewModel. El método que habilita el comando se resuelve por convención (`Can` + nombre del método) o con `[CanExecute("Nombre")]`. Un evento de un control que no tiene `ICommand` se enlaza con `EventCommandBinderCollection<TViewModel>`, que es `IDisposable`: libérala en `OnDestroy`.
  ```csharp
  public ExampleViewModel()
  {
      SaveCommand = RelayCommand<ExampleViewModel>.Create(this, viewModel => viewModel.Save());
  }

  public ICommand SaveCommand { get; }

  public void Save() { /* ... */ }

  public bool CanSave() => !string.IsNullOrWhiteSpace(Name);
  ```
* **Comandos asíncronos:** `KUtilitiesCore.MVVM` solo ofrece comandos síncronos (`RelayCommand<TViewModel>` y `RelayCommand<TViewModel, TParam>` sobre `Action`); no hay un comando asíncrono con `CancellationToken`. Como este repositorio **es** KUtilitiesCore, si un change necesita uno, el lugar correcto es `KUtilitiesCore.MVVM` (con su change de OpenSpec y pruebas en `KUtilitiesCore.MVVMTests`), no una implementación local dentro de `Data.WPF`. La plantilla de la sección 6 usa un `RelayCommandAsync` propio de la aplicación consumidora.
* **Requisitos de todo comando asíncrono:** admitir `CancellationToken`; no reentrar mientras la acción siga en curso (`IsExecuting`); manejar de forma limpia las excepciones esperadas dentro de la acción (avisando con `ISupportMessageService`), porque una excepción sin controlar en `Execute` termina en el manejador global de WPF; y usar `async void` solo en el límite de `ICommand.Execute`.

---

## 4. Regla 3: Rendimiento, Manejo de Hilos y Concurrencia

### 4.1. Modificación Multihilo de Colecciones (`EnableCollectionSynchronization`)
* **Prevención de Excepciones Cross-Thread**: La modificación de colecciones `ObservableCollection<T>` desde hilos secundarios (tareas en segundo plano, solicitudes de red, ingesta de datos) produce una excepción `NotSupportedException` proveniente de la afinidad de hilo del `CollectionView`.
* **Solución Obligatoria**: Registrar la colección en el hilo principal de UI utilizando `BindingOperations.EnableCollectionSynchronization` antes de iniciar trabajos secundarios, y proteger todos los accesos con un objeto de bloqueo compartido (`lock`):
  ```csharp
  // Se omiten los miembros abstractos de ViewModelHelperBase (ver 3.2).
  public class DataViewModel : ViewModelHelperBase
  {
      private readonly object _itemsLock = new object();
      public ObservableCollection<DataItemDto> Items { get; } = new ObservableCollection<DataItemDto>();

      public DataViewModel()
      {
          // Registro obligatorio en el hilo principal de la UI
          BindingOperations.EnableCollectionSynchronization(Items, _itemsLock);
      }

      public async Task LoadDataInBackgroundAsync()
      {
          await Task.Run(() =>
          {
              var newItems = FetchFromDatabase();
              foreach (var item in newItems)
              {
                  lock (_itemsLock)
                  {
                      Items.Add(item); // Operación segura fuera del hilo de UI
                  }
              }
          });
      }
  }
  ```

### 4.2. Estructura de Colecciones Enlazadas
* Exponer explícitamente la interfaz `IList<T>` o la clase `ObservableCollection<T>`. Evitar enlazar controles a fuentes de tipo `IEnumerable` puro, ya que WPF se ve obligado a crear envolventes (`wrappers`) de tipo `IList` en memoria, incrementando la latencia y la memoria asignada.

### 4.3. Virtualización de Interfaz de Usuario
* En controles que rendericen listas o conjuntos de datos (`ListBox`, `ListView`, `DataGrid`), la IA debe asegurarse de mantener la virtualización activa y configurar el modo de reciclaje de contenedores para evitar saturar la memoria y el Recolector de Basura (GC):
  ```xaml
  <DataGrid ItemsSource="{Binding Items}"
            VirtualizingStackPanel.IsVirtualizing="True"
            VirtualizingStackPanel.VirtualizationMode="Recycling"
            ScrollViewer.HorizontalScrollBarVisibility="Disabled"
            ScrollViewer.VerticalScrollBarVisibility="Auto" />
  ```

### 4.4. Optimización del Árbol Visual y Recursos
* **Aplanar Jerarquías XAML**: Minimizar el anidamiento innecesario de paneles (`Grid`, `StackPanel`, `Border`) para reducir la complejidad computacional de las pasadas de medición (`Measure Pass`) y distribución (`Arrange Pass`).
* **Uso Eficiente de Recursos**:
  * Emplear `StaticResource` por defecto. Utilizar `DynamicResource` únicamente cuando el recurso vaya a cambiarse en tiempo de ejecución (por ejemplo, alternancia de temas visuales claro/oscuro).
  * Invocación de `Freeze()` en objetos derivados de `Freezable` (`Brush`, `Pen`, `Geometry`) en C# para hacerlos inmutables y compartibles entre hilos de forma thread-safe.
  * Ajustar la opacidad sobre el pincel (`Brush.Opacity`) en lugar de sobre el elemento gráfico (`UIElement.Opacity`) para evitar la creación de superficies de composición intermedio fuera de pantalla (*off-screen buffers*).
  * Desactivar barras de desplazamiento no utilizadas o fijar visibilidades explícitas (`Disabled`, `Hidden`, `Visible`) para evitar evaluaciones dobles de diseño cuando se usa `ScrollBarVisibility.Auto`.

---

## 5. Regla 4: Prevención de Fugas de Memoria (Memory Leaks)

La IA debe escribir código inmune a las fugas de memoria más comunes en WPF:

1. **Objetos Enlazados sin `INotifyPropertyChanged`**: Si la vista se enlaza a propiedades de un objeto que no implementa `INotifyPropertyChanged` ni es una `DependencyProperty`, el runtime de WPF se suscribe al evento global `PropertyDescriptor.ValueChanged`. Esto genera una referencia fuerte permanente en la tabla global del CLR que impide la liberación del modelo y sus vistas asociadas. Es obligatorio implementar `INotifyPropertyChanged` en toda clase enlazada.
2. **Suscripción a Eventos de Larga Vida**: Si una vista o ViewModel de corta vida se suscribe a un evento de un servicio Singleton o estático, debe desuscribirse explícitamente (`IDisposable` / `Unloaded`) o utilizar el patrón de eventos débiles (`WeakEventManager`).
3. **Controles Removidos Dinámicamente con `x:Name`**: Al remover un control creado en XAML con la directiva `x:Name` de la colección `Children` de un padre, se debe llamar explícitamente a `UnregisterName` para eliminar la referencia en el `NameScope` del contenedor.

---

## 6. Plantilla de Código Canónico para la IA

A continuación se presenta la estructura que la IA debe tomar como estándar al implementar un módulo completo de WPF que consume KUtilitiesCore. `Contoso.UI.WPF` y los nombres de dominio (`Well`, `WellListViewModel`) son ilustrativos: dentro de este repositorio se aplican las mismas reglas con el espacio de nombres `KUtilitiesCore.Data.WPF.*`.

### 6.1. Contratos de servicios (`IWellApiClient.cs`)
```csharp
namespace Contoso.UI.WPF.Services;

/// <summary>Resumen de un pozo, tal como lo entrega la API.</summary>
public sealed record WellSummaryDto(int Id, string Name);

/// <summary>Consume la API de pozos; el ViewModel no conoce HTTP ni la base de datos.</summary>
public interface IWellApiClient
{
    Task<IReadOnlyList<WellSummaryDto>> GetWellsAsync(CancellationToken cancellationToken);
}
```
* Los avisos y las confirmaciones usan `ISupportMessageService` (`KUtilitiesCore.MVVM.MessageService`), cuyos métodos son asíncronos (`ShowErrorAsync`, `ConfirmAsync`...). Su implementación para WPF se resuelve según `docs/reuse-first.md`: la `WpfMessageService` del paquete `KUtilitiesCore.Data.WPF` o una propia en `la aplicación consumidora`.

### 6.2. Implementación del ViewModel testeable (`WellListViewModel.cs`)
```csharp
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using KUtilitiesCore.MVVM;
using KUtilitiesCore.MVVM.MessageService;
using Contoso.UI.WPF.Mvvm;
using Contoso.UI.WPF.Resources;
using Contoso.UI.WPF.Services;

namespace Contoso.UI.WPF.ViewModels;

/// <summary>Lista de pozos (ejemplo ilustrativo).</summary>
public sealed class WellListViewModel : ViewModelHelperBase
{
    private readonly IWellApiClient _wellApiClient;
    private readonly ISupportMessageService _messageService;

    public WellListViewModel(IWellApiClient wellApiClient, ISupportMessageService messageService)
    {
        ArgumentNullException.ThrowIfNull(wellApiClient);
        ArgumentNullException.ThrowIfNull(messageService);
        _wellApiClient = wellApiClient;
        _messageService = messageService;

        LoadWellsCommand = new RelayCommandAsync(LoadWellsAsync);
    }

    public ObservableCollection<WellSummaryDto> Wells { get; } = new();

    public ICommand LoadWellsCommand { get; }

    public async Task LoadWellsAsync(CancellationToken cancellationToken)
    {
        try
        {
            IsLoading = true;

            // Tras el await, la continuación vuelve al hilo de UI: no hace falta lock.
            // Si la colección se llenara desde Task.Run, aplica la sección 4.1.
            var wells = await _wellApiClient.GetWellsAsync(cancellationToken);

            Wells.Clear();
            foreach (var well in wells)
            {
                Wells.Add(well);
            }
        }
        catch (OperationCanceledException)
        {
            // Cancelación pedida por el usuario: no se muestra aviso.
        }
        catch (HttpRequestException)
        {
            await _messageService.ShowErrorAsync(Strings.StringKey_LoadWellsError);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public override void OnLoaded() { }

    public override void OnDestroy() { }

    protected override void OnClose(CancelEventArgs e) { }

    protected override void UpdateCommands() { }
}
```

### 6.3. Implementación de la Vista XAML (`WellListView.xaml`)
```xaml
<UserControl x:Class="Contoso.UI.WPF.Views.WellListView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
             xmlns:d="http://schemas.microsoft.com/expression/blend/2008"
             xmlns:res="clr-namespace:Contoso.UI.WPF.Resources"
             mc:Ignorable="d"
             d:DesignHeight="450" d:DesignWidth="800">

    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
        </Grid.RowDefinitions>

        <!-- Título localizado mediante recursos -->
        <TextBlock Grid.Row="0"
                   Text="{x:Static res:Strings.StringKey_WellListTitle}"
                   FontSize="20"
                   FontWeight="Bold"
                   Margin="0,0,0,16"/>

        <!-- Botón con comando enlazado, texto localizado y AutomationId para las pruebas E2E -->
        <Button Grid.Row="1"
                Content="{x:Static res:Strings.StringKey_ButtonLoad}"
                Command="{Binding LoadWellsCommand}"
                AutomationProperties.AutomationId="LoadWellsButton"
                HorizontalAlignment="Left"
                Padding="16,8"
                Margin="0,0,0,16"/>

        <!-- Control de datos con virtualización por reciclaje activada -->
        <DataGrid Grid.Row="2"
                  ItemsSource="{Binding Wells}"
                  AutomationProperties.AutomationId="WellsDataGrid"
                  AutoGenerateColumns="False"
                  IsReadOnly="True"
                  VirtualizingStackPanel.IsVirtualizing="True"
                  VirtualizingStackPanel.VirtualizationMode="Recycling"
                  ScrollViewer.HorizontalScrollBarVisibility="Disabled"
                  ScrollViewer.VerticalScrollBarVisibility="Auto">
            <DataGrid.Columns>
                <DataGridTextColumn Header="{x:Static res:Strings.StringKey_ColumnId}"
                                    Binding="{Binding Id}"
                                    Width="100"/>
                <DataGridTextColumn Header="{x:Static res:Strings.StringKey_ColumnName}"
                                    Binding="{Binding Name}"
                                    Width="*"/>
            </DataGrid.Columns>
        </DataGrid>
    </Grid>
</UserControl>
```

### 6.4. Prueba unitaria del ViewModel (`WellListViewModelTests.cs`)
```csharp
using KUtilitiesCore.MVVM.MessageService;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Contoso.UI.WPF.Services;
using Contoso.UI.WPF.ViewModels;

namespace Contoso.UI.WPF.Tests.ViewModels;

[TestClass]
public sealed class WellListViewModelTests
{
    private readonly Mock<IWellApiClient> _wellApiClient = new();
    private readonly Mock<ISupportMessageService> _messageService = new();

    [TestMethod]
    public async Task LoadWellsAsync_WhenApiReturnsWells_PopulatesWells()
    {
        // Arrange
        _wellApiClient.Setup(c => c.GetWellsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { new WellSummaryDto(1, "Well A"), new WellSummaryDto(2, "Well B") });
        var viewModel = new WellListViewModel(_wellApiClient.Object, _messageService.Object);

        // Act
        await viewModel.LoadWellsAsync(CancellationToken.None);

        // Assert
        Assert.AreEqual(2, viewModel.Wells.Count);
        Assert.IsFalse(viewModel.IsLoading);
    }

    [TestMethod]
    public async Task LoadWellsAsync_WhenApiFails_ShowsErrorAndKeepsListEmpty()
    {
        // Arrange
        _wellApiClient.Setup(c => c.GetWellsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException());
        var viewModel = new WellListViewModel(_wellApiClient.Object, _messageService.Object);

        // Act
        await viewModel.LoadWellsAsync(CancellationToken.None);

        // Assert
        Assert.AreEqual(0, viewModel.Wells.Count);
        Assert.IsFalse(viewModel.IsLoading);
        _messageService.Verify(m => m.ShowErrorAsync(It.IsAny<string>()), Times.Once);
    }
}
```

---

## 7. Lista de Comprobación para la IA (Validation Checklist)

Antes de entregar cualquier fragmento de código o solución en WPF, el motor de IA Harness debe verificar el cumplimiento del siguiente checklist:

- [ ] **¿Cero textos harcodeados?** Todos los labels, botones, encabezados y títulos provienen de recursos (`.resx`).
- [ ] **¿MVVM estricto?** No hay namespaces de controles visuales en los `ViewModels` y el código adyacente (`code-behind`) se mantiene vacío o limitado únicamente al ciclo de vida visual de la vista.
- [ ] **¿Pruebas Unitarias soportadas?** Se utilizan interfaces para servicios externos e inyección de dependencias en constructores.
- [ ] **¿Seguridad en hilos?** Las modificaciones de colecciones desde tareas en segundo plano usan `EnableCollectionSynchronization` y bloques `lock`.
- [ ] **¿Virtualización activada?** Todos los `DataGrid`, `ListBox` o `ListView` incluyen `VirtualizingStackPanel.VirtualizationMode="Recycling"`.
- [ ] **¿Prevención de fugas de memoria?** Todos los modelos y ViewModels implementan `INotifyPropertyChanged`.
- [ ] **¿Optimización de diseño?** Se prefiere `StaticResource`, `Freeze()` en Freezables inmutables y jerarquías XAML aplanadas.
- [ ] **¿Reutilización antes de construir?** Los ViewModels heredan de `ViewModelHelperBase` y notifican con `SetVMValue`; `KUtilitiesCore.MVVM` se referencia con `ProjectReference` dentro de la solución (por NuGet con versión fija en una aplicación consumidora), y cualquier componente propio nuevo siguió `docs/reuse-first.md`.
- [ ] **¿Sin acceso a datos en la presentación?** Los datos llegan por `Data`/`Data.Wizard` o servicios inyectados; sin `SqlClient` ni cadenas de conexión.
- [ ] **¿Listo para el checklist manual?** Cada control interactivo y cada ventana llevan `AutomationProperties.AutomationId`; el E2E de WPF es un checklist manual que redacta el agente y ejecuta el desarrollador (`AGENTS.md` §6).
- [ ] **¿Pruebas del proyecto?** MSTest en `KUtilitiesCore.Data.WPFTests` (dobles manuales o Moq, ADR-002), con nombres en inglés.
