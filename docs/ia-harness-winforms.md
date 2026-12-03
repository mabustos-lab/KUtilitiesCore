# Guía de normas para IA Harness: desarrollo en Windows Forms

> **Uso (agente):** léela antes de crear o modificar código de `KUtilitiesCore.Data.Win` (formularios, controles, temporizadores). Actualízala solo por decisión del desarrollador.
> **Origen (2026-12-03, `Q-02`):** versión inicial derivada **por analogía** de `docs/ia-harness-wpf.md`. Copia genérica en el repositorio base `IA-Harness` (`docs/ia-harness-winforms.md`); las mejoras de carácter general se llevan también allí.
> **En KUtilitiesCore:** WinForms es una **librería de componentes** (`net10.0-windows`). La lógica compartida con WPF vive en `KUtilitiesCore.Data.Wizard`; los contratos vigentes están en `docs/adr/ARCHITECTURE.md` §4.4.

## 1. Directivas generales

1. **La vista solo presenta.** El formulario enlaza datos y reenvía acciones; la orquestación vive en una capa sin referencias a WinForms (aquí, `ImportWizardController`).
2. **Diseño testeable.** La lógica no depende de `Control`, `Form` ni `MessageBox`: se inyecta mediante interfaces (por ejemplo, `ISupportMessageService`, temporizador de debounce).
3. **Reutilizar antes de construir** (`docs/reuse-first.md`). Antes de escribir lógica en un formulario, comprueba si ya existe en `Data.Wizard` o `MVVM`.
4. **La presentación no accede a datos:** sin `SqlClient` ni cadenas de conexión.
5. **Nombres en inglés; comentarios y XML docs en español.**

## 2. Textos y localización

- Todo texto visible proviene de recursos (`.resx`): los de cada formulario o control (`Localizable = true`) o un archivo común para los textos de código.
- Sin concatenar frases con valores: plantillas con marcadores (`{0}`) y `CultureInfo.CurrentCulture`.
- Un change que toque textos no agrega literales nuevos.

## 3. Hilos y concurrencia

- Los controles solo se modifican en el hilo de UI. Desde otro hilo, usa `BeginInvoke` (o `Invoke` si necesitas el resultado) o reporta con `IProgress<T>`.
- `async void` solo en manejadores de eventos, con sus excepciones controladas dentro.
- Las operaciones largas son asíncronas, cancelables y no reentrantes (deshabilita la acción mientras dura).
- No uses `Application.DoEvents()`.

## 4. Fugas de memoria y recursos

- Desuscribe en `Dispose`/`OnFormClosed` los eventos de objetos que viven más que la vista.
- Libera temporizadores, `IDisposable` propios y objetos GDI (`Font`, `Brush`, `Pen`, `Image`) que crees.
- Documenta quién es dueño de cada recurso que se entrega al llamador (por ejemplo, la tabla de resultado).

## 5. Rendimiento y diseño

- Envuelve cargas masivas de controles en `SuspendLayout`/`ResumeLayout`.
- Para rejillas grandes, considera `DataGridView.VirtualMode`; evita el autoajuste de columnas por contenido sobre muchas filas.
- Confirma la edición pendiente de la rejilla antes de validar (`CurrencyManager.EndCurrentEdit()`).
- Prueba con escalado de pantalla distinto de 100 % y usa anclaje o paneles de diseño en lugar de posiciones fijas.
- No edites a mano `*.Designer.cs` salvo para mantener el formato que genera el diseñador.

## 6. Pruebas

- La lógica se prueba sin crear ventanas. Las pruebas que sí crean formularios usan costuras explícitas (métodos gancho `[EditorBrowsable(EditorBrowsableState.Never)]`, subclases de prueba).
- Marco del proyecto: MSTest en `KUtilitiesCore.Data.WinTests` (ADR-002), nombres en inglés.
- El E2E es un **checklist manual** que redacta el agente y ejecuta el desarrollador, registrado en `reports/` del change.

## 7. Lista de comprobación

- [ ] ¿Textos desde recursos?
- [ ] ¿La lógica está fuera del formulario y se puede probar sin UI?
- [ ] ¿Los controles se tocan solo desde el hilo de UI y las operaciones largas son cancelables?
- [ ] ¿Eventos desuscritos y recursos liberados?
- [ ] ¿Edición pendiente confirmada antes de validar?
- [ ] ¿Probado con escalado distinto de 100 %?
- [ ] ¿Checklist manual de UI registrado?

## Qué no se traslada de la guía WPF

XAML, `ViewModelHelperBase` como base obligatoria de la vista, `EnableCollectionSynchronization`, virtualización de `ItemsControl`, `Freeze()` y recursos estáticos/dinámicos.
