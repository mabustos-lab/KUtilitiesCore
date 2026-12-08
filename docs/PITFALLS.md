# PITFALLS.md — Trampas conocidas

> **Uso (agente):** léelo al iniciar sesión y antes de tocar el área afectada; agrega una entrada en cuanto encuentres una trampa nueva (síntoma reproducible y su causa), aunque no la hayas resuelto.
> **Formato:** `### Título` con Fecha/Estado, Síntoma, Causa, Solución y Prevención. Estados: *activa*, *resuelta*, *preventiva* (detectada sin reproducir un fallo), *no reproducida*.

## Build y SDK

### `dotnet test <proyecto>` falla con el SDK 10
- **Fecha/Estado:** 2026-11-30 · preventiva
- **Síntoma:** error que remite a aka.ms/dotnet-test-mtp-error.
- **Causa:** `global.json` activa el runner `Microsoft.Testing.Platform`; el modo VSTest de `dotnet test` ya no admite MTP v2.
- **Solución:** `dotnet test --solution KUtilitiesCore.sln` o `dotnet test --project <proyecto>`.
- **Prevención:** usa siempre los comandos de `AGENTS.md` §3.

### Windows no reemplaza un archivo que un lector tiene abierto
- **Fecha/Estado:** 2026-12-03 · resuelta (dentro del proceso)
- **Síntoma:** prueba intermitente de `EncryptedFileTokenProvider`; `SetToken` lanzaba `UnauthorizedAccessException`.
- **Causa:** `File.Move(..., overwrite: true)` falla mientras hay un handle abierto en el destino, aun con `FileShare.Delete`; con lecturas continuas los reintentos se agotan.
- **Solución/Prevención:** bloqueo por ruta compartido entre instancias; los reintentos quedan para otros procesos. Las pruebas de concurrencia deben mantener la contención de forma continua, no una sola ráfaga.

### La CI instalaba .NET 8
- **Fecha/Estado:** 2026-12-03 · resuelta
- **Síntoma:** `dotnet.yml` y `NuGet.yml` instalaban .NET 8 aunque los proyectos son `net10.0`.
- **Causa:** no se actualizaron al migrar. Las ejecuciones pasaban igual (por ejemplo, la publicación de `v2.0.1.1`) porque `global.json` hacía usar el SDK 10 preinstalado en el runner.
- **Solución/Prevención:** `setup-dotnet` con `global-json-file: global.json`, sin versión escrita en el workflow.

### Warnings en proyectos de pruebas
- **Fecha/Estado:** 2026-11-30 · resuelta el 2026-12-03 (change `eliminate-test-warnings`)
- **Síntoma:** 30 warnings (`CS8618`, `CS8604`, `CS8601`, `CS8602`, `CS8625`, `MSTEST0056`) en `DataAccessTests`, `DataTests`, `GitHubUpdaterTests`, `LoggerTests` y `MVVMTests.EventCommandBinder`.
- **Causa:** nullable habilitado en pruebas antiguas y regla nueva de MSTest 4.5.
- **Solución:** campos asignados en el constructor, modelos mapeados con `string?` y `[TestMethod]` sin argumento, sin supresiones.
- **Prevención:** la puerta es cero warnings en toda la solución; cualquier warning es una regresión.

### `[TestMethod("texto")]` no pone nombre a la prueba en MSTest 4
- **Fecha/Estado:** 2026-12-03 · resuelta
- **Síntoma:** warning `MSTEST0056`, y `dotnet test --list-tests` muestra el nombre del método, no el texto.
- **Causa:** en MSTest 4 el constructor de `TestMethodAttribute` recibe la ruta y la línea del archivo de origen; la cadena se toma como ruta.
- **Solución/Prevención:** usa `[TestMethod]`; si de verdad quieres otro nombre visible, `[TestMethod(DisplayName = "...")]`.

## Pruebas de `Dal` / `DataAccess`

### `DaoContext` requiere un `SecureConnectionBuilder` real
- **Fecha/Estado:** migrada del `AGENTS.md` anterior · resuelta (patrón vigente)
- **Síntoma:** no se puede construir `DaoContext` solo con dobles.
- **Causa:** el constructor valida el builder de conexión.
- **Solución:** usa `localhost` + `IntegratedSecurity=true`; al pasar un `DbDataReader` a `ExecuteReaderCore` no se abre ninguna conexión real.

### Simulación de `DbDataReader` con varios result sets
- **Fecha/Estado:** migrada · resuelta (patrón vigente)
- **Síntoma:** bucle infinito o result sets perdidos.
- **Causa:** el mock de Moq necesita `CallBase = true`; `Read()` debe devolver `false` tras las filas finitas y `NextResult()` `false` tras el último result set.
- **Solución:** configura la secuencia completa; si el mock lanza `ObjectDisposedException` en `Dispose`, captúrala y usa `Assert.Inconclusive`.

### `GitHubUpdateServiceTest` falla con 401
- **Fecha/Estado:** 2026-12-01 · resuelta (change `github-updater-private-releases`)
- **Síntoma:** `Assert.IsNotNull(release)` fallaba con «401 (Unauthorized)».
- **Causa:** llamaba a la API real de GitHub y necesitaba un token válido.
- **Solución:** pasó al patrón de integración opcional (`KUTILS_IT_*`): sin las variables queda `Inconclusive`. Las pruebas unitarias usan un manejador HTTP falso.

### DPAPI no se compilaba por `#if WINDOWS` / `#if windows`
- **Fecha/Estado:** 2026-12-01 · resuelta
- **Síntoma:** `FactoryEncryptionService.GetDPAPIEncryptionService` no existía en el paquete `net10.0` publicado.
- **Causa:** el método estaba bajo `#if WINDOWS` y la clase bajo `#if windows` (minúsculas); con TFM `net10.0` ninguno de los símbolos se define.
- **Solución/Prevención:** sin `#if`; `[SupportedOSPlatform("windows")]` y guarda `OperatingSystem.IsWindows()` (fuera de Windows lanza `PlatformNotSupportedException`). Quien lo llame sin guarda recibe `CA1416`.

### La carga masiva sin transacción externa no confirma
- **Fecha/Estado:** 2026-12-03 · resuelta (change `fix-bulk-local-transaction`)
- **Síntoma:** `BulkInsert`/`BulkCopy` sin `externalTransaction` fallaba con el error 3952 en bases sin `ALLOW_SNAPSHOT_ISOLATION`, y la conexión del contexto quedaba con una transacción pendiente.
- **Causa:** `BulkOperationsService.ExecuteBulkOperation` abría `context.BeginTransaction()` (`Snapshot`) y nunca llamaba a `Commit` ni la liberaba.
- **Solución:** transacción local `ReadCommitted` con `using` y `Commit` al final.
- **Prevención:** quien abra una transacción la finaliza; prueba la persistencia desde otra conexión, después de liberar la que escribió.

### La conexión del pool conserva el nivel de aislamiento
- **Fecha/Estado:** 2026-12-03 · activa (observada en las pruebas de integración de la carga masiva)
- **Síntoma:** un comando en autocommit falla con el error 3952 (snapshot no permitido) aunque no use transacción; la misma prueba aislada pasa.
- **Causa:** `sp_reset_connection` no restablece el nivel de aislamiento: una conexión que usó `Snapshot` (el valor por omisión de `IDaoContext.BeginTransaction`) vuelve así al pool, incluso si la transacción falló.
- **Solución/Prevención:** indica el nivel al abrir la transacción (`docs/sql-client-standards.md` §3); en pruebas de integración usa `Pooling = false`.

### Parámetros de texto truncados y `null` sin convertir
- **Fecha/Estado:** 2026-12-03 · resuelta el 2026-12-05 (`fix-dal-sql-parameters`)
- **Síntoma:** un valor asignado a `Value` después de `Add`, o una salida, llegaba cortado a 500 caracteres (un `InputOutput`, a la longitud de su valor inicial); un `null` daba «expects the parameter ... which was not supplied».
- **Causa:** `AddCore` asignaba `Size = 500` solo cuando `Size` leía 0, y no convertía `null`. `SqlParameter.Size` devuelve la longitud del valor si no se fijó un tamaño, incluso tras asignar 0.
- **Prevención:** no decidas nada leyendo `SqlParameter.Size` para saber si el tamaño se indicó: usa el tamaño pedido. El diagnóstico inicial («se trunca todo texto de más de 500») salió de leer el código sin ejecutarlo: comprueba el comportamiento del proveedor antes de describirlo.

### SqlClient informa la cancelación como `SqlException`
- **Fecha/Estado:** 2026-12-05 · resuelta (change `fix-dal-async-cancellation`)
- **Síntoma:** cancelar el token durante la ejecución daba `DataAccessException` y un `LogError`.
- **Causa:** SqlClient 7.1.2 lanza `SqlException`, no `OperationCanceledException`. Medido: dos errores con `Number=0` y `Class=11`, con mensajes localizados.
- **Solución/Prevención:** decide por el token y por `SqlError.Number`/`Class`, nunca por el texto. En pruebas, abre la conexión antes de armar el temporizador y cancela cuando el comando ya empezó: si el token ya está cancelado antes de ejecutar, la excepción es la de cancelación del propio proveedor (`OperationCanceledException` o una derivada), sin el mensaje propio de `DaoContext` ni `InnerException`, como admite el escenario «Token ya cancelado al empezar» de la spec `dal-async-cancellation`.

### `XACT_ABORT ON` + cancelación deja la transacción inutilizable
- **Fecha/Estado:** 2026-12-05 · preventiva
- **Síntoma esperado:** `Debug.Fail` al liberar la `ITransaction` sin `Commit`.
- **Causa:** el servidor revierte la transacción al recibir la atención y `TransactionBase.Rollback` captura la excepción y llama a `Debug.Fail`.
- **Prevención:** backlog `P-23` en `docs/PLAN.md`.

### `SetStrictMapping(true)` no detectaba columnas faltantes en `WithResult<T>()`
- **Fecha/Estado:** 2026-12-06 · resuelta (`fix-dal-strict-mapping`)
- **Síntoma:** con mapeo estricto, un modelo con propiedades sin columna se mapeaba sin error; con PostgreSQL (columnas en minúsculas) las propiedades quedaban vacías sin avisar.
- **Causa:** `ReaderResultSet.GetProperties` buscaba las faltantes dentro de las propiedades ya filtradas por columna, y comparaba nombres distinguiendo mayúsculas, a diferencia de `Translator<T>`.
- **Prevención:** las dos rutas de mapeo comparten `ColumnNameResolver`; al tocar una, prueba también la otra. Prueba el mapeo estricto con un modelo al que le falte una columna, no solo con uno completo.

### `Debug.WriteLine` no existe en el paquete publicado
- **Fecha/Estado:** 2026-12-05 · activa (backlog `P-26`)
- **Síntoma:** en producción, `SqlLogger` pierde entradas sin dejar ningún rastro, aunque «escribe el fallo en `Debug`».
- **Causa:** `System.Diagnostics.Debug.WriteLine` es `[Conditional("DEBUG")]`: al compilar la biblioteca en `Release` la llamada desaparece.
- **Prevención:** no des por diagnosticable en producción nada que solo se escriba en `Debug`; las pruebas observan el efecto (la base de datos), no el mensaje.

### `IF OBJECT_ID ... CREATE TABLE` no es atómico entre sesiones
- **Fecha/Estado:** 2026-12-05 · resuelta en `SqlLogger` (change `fix-sqllogger-lost-entries`)
- **Síntoma:** con varios procesos sobre la misma tabla de registro, uno falla con 2714 y pierde su entrada.
- **Causa:** ambos consultan antes de que ninguno cree. Medido: 2714 en 36 de 40 intentos con dos sesiones simultáneas.
- **Solución/Prevención:** tras un `CREATE` fallido, comprueba si el objeto existe. Un bloqueo en el proceso no basta. No se puede forzar la carrera con bloqueos (detienen también `OBJECT_ID`); en pruebas se simula con un trigger DDL en una base desechable.

## WPF / WinForms

### `Data.WinTests` y `Data.WPFTests` solo corren en Windows
- **Fecha/Estado:** migrada · preventiva
- **Causa:** `net10.0-windows` (WinForms/WPF).
- **Prevención:** en CI usa `windows-latest`.

### Probar la revalidación con debounce del asistente
- **Fecha/Estado:** 2026-12-03 · vigente
- **Síntoma:** una prueba que espera el temporizador real es lenta o intermitente.
- **Solución:** inyectar `FakeDebounceTimer` (`Data.WPFTests`) y disparar `Elapsed` a mano; un hilo STA solo hace falta si se prueba la ventana, no el ViewModel ni el controlador.

### Ediciones pendientes de la grilla no se validan
- **Fecha/Estado:** migrada · resuelta
- **Causa:** el `DataGridView` no confirma la celda en edición antes de validar.
- **Solución:** `CommitPendingGridEdit` → `CurrencyManager.EndCurrentEdit()` (ver `docs/adr/ARCHITECTURE.md` §4.4).

### Una fila borrada sigue en `Rows` tras `AcceptChanges`
- **Fecha/Estado:** 2026-12-04 · resuelta (change `fix-wizard-revalidation-failures`)
- **Síntoma:** `DeletedRowInaccessibleException` al revalidar tras borrar una fila de la vista previa, solo con archivos Excel.
- **Causa:** `ExcelSourceReader` llama a `AcceptChanges()`, así que `Delete()` deja la fila en `Rows` con estado `Deleted`; con CSV (filas `Added`) la fila sale de `Rows`.
- **Solución/Prevención:** al recorrer `table.Rows` de una tabla del llamador, salta las filas `Deleted`; prueba los dos casos (con y sin `AcceptChanges()`).

### Una fila `Deleted` conserva sus marcas de error
- **Fecha/Estado:** 2026-12-07 · resuelta (change `fix-wizard-revalidation-followups`)
- **Síntoma:** `table.HasErrors` y `GetErrors()` siguen en `true` tras borrar la fila con errores (Excel).
- **Causa:** `Delete()` sobre una fila aceptada la deja en `Rows` con sus marcas, y la lectura la salta.
- **Solución/Prevención:** `DataRow.ClearErrors()` sí funciona en una fila `Deleted`; límpiala al borrarla o al saltarla.

### Una `StatusStrip` sin `SizingGrip` recorta, no oculta
- **Fecha/Estado:** 2026-12-07 · preventiva
- **Síntoma:** un diseño dio por hecho que el aviso de la barra desaparecía al no caber.
- **Causa:** supuesto sin medir. En `ImportWizardForm` el `ToolStripStatusLabel` queda con `Placement == Main` y recortado, con y sin `Spring`.
- **Prevención:** mide `Placement` y `Bounds` en una prueba antes de proponer un cambio de diseño.

## Herramientas de agentes

### Enlaces de skills en Windows
- **Fecha/Estado:** 2026-11-30 · preventiva
- **Síntoma:** un agente no ve los skills tras clonar.
- **Causa:** las carpetas de enlaces (`.claude/skills/`, etc.) no se versionan; los enlaces simbólicos de Git se degradan a texto plano en Windows.
- **Solución:** ejecuta `.\tools\Sync-AgentSkills.ps1`.
- **Prevención:** no edites skills dentro de las carpetas de los agentes; solo en `IA-Specs/skills/`.

### `openspec update` crea carpetas reales en las carpetas de los agentes
- **Fecha/Estado:** 2026-11-30 · reproducida durante la inicialización
- **Síntoma:** el script de sincronización advierte «carpeta real» en `.agents/skills/openspec-*`.
- **Causa:** OpenSpec 2.2.0 (herramienta `opencode`, perfil `core`) escribe sus skills en `.agents/skills/` (marca `.agents/skills/.openspec-target`). Los skills que ya son enlaces se actualizan a través del enlace (escriben en `IA-Specs/skills/`); un skill **nuevo** queda como carpeta real.
- **Solución:** mueve la carpeta nueva a `IA-Specs/skills/` (si `mv` falla por bloqueo de Windows, copia y borra), conserva el `model`/`effort` del frontmatter de `openspec-propose` y `openspec-update-change`, y vuelve a ejecutar `tools/Sync-AgentSkills.ps1`.

### `sed -i` en Git Bash convierte CRLF en LF
- **Fecha/Estado:** 2026-11-30 · resuelta
- **Síntoma:** `tools/Sync-AgentSkills.ps1` perdió los CRLF tras un `sed -i`.
- **Causa:** `sed` de Git Bash reescribe el archivo con LF.
- **Solución/Prevención:** edita `tools/Sync-AgentSkills.ps1` solo con un editor que respete UTF-8 con BOM y CRLF, o con un reemplazo binario (Python `rb`/`wb`); compruébalo con `file` (debe decir «with BOM» y «CRLF»).

### Token de GitHub en el historial
- **Fecha/Estado:** 2026-11-30 · resuelta el 2026-12-03 (token eliminado por el desarrollador; historial sin reescribir)
- **Síntoma:** `git log --all -G'github_pat_'` encuentra un token personal en `KUtilitiesCore.GitHubUpdaterTests/AppUpdateInfoTests.cs` (commits del 2026-04-02, presentes en `origin/master`); no está en HEAD.
- **Solución:** el token se eliminó en GitHub; reescribir el historial solo si el desarrollador lo decide.
- **Prevención:** tokens solo en variables de entorno o `.env` local (ignorado); nunca literales en pruebas.

### Enlace roto en el `AGENTS.md` anterior
- **Fecha/Estado:** 2026-11-30 · resuelta
- **Síntoma:** el `AGENTS.md` anterior enlazaba `./openspec-tasks-mandatory-steps.md`, que vive en `docs/`.
- **Solución:** el `AGENTS.md` nuevo cita `docs/openspec-tasks-mandatory-steps.md`.

### `DataGrid` de WPF: en `LoadingRow` las celdas aún no existen
- **Fecha/Estado:** 2026-12-03 · resuelta
- **Síntoma:** los errores presentes al enlazar la tabla no se marcan en las celdas hasta que algo repinta la fila.
- **Causa:** `LoadingRow` se dispara antes de generar los contenedores de celda.
- **Solución/Prevención:** repetir el trazado con `row.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, ...)` (`DataGridErrorBehavior`) y probar con la ventana mostrada.

### `DataGridView`: el valor formateado del encabezado de fila no se dibuja
- **Fecha/Estado:** 2026-12-03 · resuelta
- **Síntoma:** una prueba sobre `HeaderCell.FormattedValue` pasa, pero el encabezado se ve vacío.
- **Causa:** el valor puesto en `CellFormatting` no llega a pintarse en los encabezados de fila; asignar `HeaderCell.Value` durante el pintado altera el trazado de las filas siguientes.
- **Solución/Prevención:** dibujar en `RowPostPaint` y probar los píxeles con `DrawToBitmap`.

### Cambiar de rama en GitHub Desktop guarda en stash el trabajo de otra sesión
- **Fecha/Estado:** 2026-12-03 · resuelta (restaurado por el desarrollador)
- **Síntoma:** a mitad de una verificación, los archivos modificados desaparecen y la rama activa es otra.
- **Causa:** la carpeta es compartida; GitHub Desktop cambió a `Dev-NET10` y guardó los cambios en un stash.
- **Prevención:** no cambies de rama en una carpeta donde trabaja un agente; ante archivos que desaparecen, mira `git branch --show-current` y `git stash list` antes de tocar nada.

### Un `ComboBox` en la plantilla de una fila de `DataGrid` no actualiza el origen al seleccionar
- **Fecha/Estado:** 2026-12-03 · resuelta
- **Síntoma:** el `ComboBox` muestra la nueva selección, pero el ViewModel conserva la anterior hasta salir de la fila.
- **Causa:** la fila tiene un `BindingGroup`, que retiene los cambios de los enlaces con `UpdateSourceTrigger` por omisión.
- **Solución/Prevención:** declarar `UpdateSourceTrigger=PropertyChanged` y probar seleccionando en el control de la ventana mostrada; asignar la propiedad del ViewModel no detecta el fallo.

### Un `private set` declarado en la clase base no se mapea en `Dal`
- **Fecha/Estado:** 2026-12-08 · comportamiento documentado (change `fix-dal-mapping-followups`)
- **Síntoma:** una propiedad heredada queda con su valor inicial y el mapeo estricto no la exige.
- **Causa:** al reflejar desde el tipo derivado, el descriptor `set` privado de la base no es visible (`CanWrite` es `false`).
- **Prevención:** en modelos con herencia usa `protected set`, `init` o `set` público.

### La cancelación no siempre trae el mensaje de `DaoContext`
- **Fecha/Estado:** 2026-12-08 · comportamiento documentado (change `fix-dal-mapping-followups`)
- **Síntoma:** al cancelar, la `OperationCanceledException` no lleva el mensaje propio ni `InnerException`.
- **Causa:** un proveedor puede lanzar él mismo `OperationCanceledException`; se propaga tal cual.
- **Prevención:** detecta la cancelación por el tipo de la excepción y comprobando `token.IsCancellationRequested`; no compares `CancellationToken` de la excepción ni dependas del texto o de `InnerException`.

### Una propiedad ocultada con `new` se mapea dos veces en `Dal`
- **Fecha/Estado:** 2026-12-08 · abierta (`P-30`)
- **Síntoma:** con tipos distintos en la base y en la derivada, el mapeo falla al convertir (`FormatException` en `Translate<T>()`, `DataException` en `WithResult<T>()`).
- **Causa:** la reflexión devuelve las dos propiedades y ambas reciben el valor de la misma columna.
- **Prevención:** no ocultes propiedades con `new` en modelos de mapeo.

### El actualizador no envía el token por `http`
- **Fecha/Estado:** 2026-12-08 · resuelta (`fix-updater-token-over-http`)
- **Síntoma:** un repositorio privado servido por `http` (GitHub Enterprise interno) termina en `Failed` con `NotFound` o `Unauthorized` al descargar por la ruta heredada.
- **Causa:** con una URL que no es `https` la solicitud es anónima, para no mandar el token en claro.
- **Prevención:** configura el servidor y las URL con `https`.
