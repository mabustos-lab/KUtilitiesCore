# Notas de la versión 3.0.0

> Publicada en nuget.org el 2026-12-08. Cubre los cambios desde `v2.0.1.1`. GitHub genera la lista de PR; lo que sigue se añade a mano (`docs/development_guide.md` §7). Todos los paquetes `KUtilitiesCore.*` se publican con la versión `3.0.0`. Respecto de esa versión no cambian los frameworks de destino ni las dependencias de paquetes externos.

## Resumen

- **GitHubUpdater:** releases de repositorios privados, token entregado por un proveedor, verificación SHA-256 y versiones SemVer.
- **Asistente de importación:** valida al cargar, marca los errores por celda y fila y permite borrar filas.
- **Dal:** la cancelación termina como cancelación, y se corrigen parámetros, mapeo de resultados y carga masiva.
- **Logger:** el registro en SQL Server deja de perder entradas.

## Cambios incompatibles y migración

### KUtilitiesCore.GitHubUpdater

El token deja de formar parte de la configuración.

| Antes (2.x) | Ahora (3.0) |
| :--- | :--- |
| `IAppUpdateInfo.GetToken()` y `SetPlaintextToken(string)` | Eliminados. Implementa o usa un `IGitHubTokenProvider` |
| `EncryptedToken` en `IGitHubRepositoryInfo` y `GitHubRepositoryInfo` | Eliminado |
| `AppUpdateInfo` con `IEncryptionService` | `AppUpdateInfo(string filePath = "")` |
| `GitHubAssetDownloader(SecureString)` | `GitHubAssetDownloader(IGitHubTokenProvider, HttpMessageHandler? = null)` |
| `GitHubIssueReporter(IAppUpdateInfo)` | `GitHubIssueReporter(IAppUpdateInfo, IGitHubTokenProvider, HttpMessageHandler? = null)` |

Qué hacer:

1. Elige un proveedor: `InMemoryTokenProvider`, `EncryptedFileTokenProvider` (con `CreateWithDpapi` en Windows) o uno propio.
2. **Repositorios privados:** `GitHubUpdateService(IAppUpdateInfo)` sigue compilando, pero ahora accede de forma **anónima**. Usa la sobrecarga que recibe el proveedor.
3. Vuelve a guardar el token con el proveedor: el `encryptedToken` de un JSON anterior se ignora.
4. Actualiza `KUtilitiesCore.Encryption` y `KUtilitiesCore.GitHubUpdater` a la vez (el segundo depende del primero en `3.0.0`).

### KUtilitiesCore.Dal

**Cancelación.** En `ExecuteNonQueryAsync`, `ScalarAsync`, `ExecuteReaderAsync` y `FillDataSetAsync`, cancelar durante la ejecución lanza `OperationCanceledException` en lugar de `DataAccessException`, y la tarea queda `Canceled`.

- Si capturabas `DataAccessException` para detectar una cancelación, captura `OperationCanceledException`.
- Un error del servidor sigue siendo `DataAccessException`, aunque el token ya esté cancelado.
- El token recibido y el mensaje propio van en la excepción cuando el proveedor informa con una `DbException` (caso de SqlClient). Si el proveedor lanza su propia `OperationCanceledException`, se propaga con sus datos.
- La transacción activa no se confirma ni se revierte: la decide quien llama.
- Quien implemente o decore `ISqlExecutorContext` o `IDaoContext` debe cumplir este contrato.

**Parámetros de texto sin tamaño.**

- De entrada: se declaran como `nvarchar(4000)` o `nvarchar(max)` según la longitud.
- Un texto asignado a `Value` después de `Add` ya no se corta a 500 caracteres. **Si dependías de ese recorte**, indica el tamaño. Una columna más corta responde con un error; un parámetro de procedimiento más corto recorta sin avisar.
- De salida: ya no se recortan.

**Mapeo de `WithResult<T>()`.**

- Con `SetStrictMapping(true)`, ahora lanza si falta la columna de alguna propiedad. Marca las opcionales con `OptionalMappingAttribute`.
- Sin mapeo estricto, se llenan propiedades que antes quedaban vacías (otras mayúsculas, snake_case o prefijo).
- Las propiedades con `IgnoreMappingAttribute`, las estáticas y los indexadores no se asignan.

**Anulabilidad.** `translate` es `IDataReaderConverter?` en `ExecuteReader` y `ExecuteReaderAsync`. Quien implemente `IDaoContext` con el parámetro no anulable recibe el warning `CS8767`.

### Asistente de importación (Data, Data.Wizard, Data.Win, Data.WPF)

**Validación al cargar.**

- `Load` y `LoadAsync` validan: disparan `ErrorsChanged`, aplican `DefaultValue` en la tabla y crean `ResultData` si todo es válido.
- No se puede importar mientras haya errores, tampoco en WinForms.
- Un fallo de regla de negocio marca la celda y la fila, y la fila deja de contar como válida.
- `ImportManager` escribe `DataRow.RowError` en cada fila con errores; esto afecta también a `MultiSourceImportManager`.
- La lista de errores numera las filas desde 1. `RowIndex` e `IndexRow` siguen empezando en 0.

**Excepciones y avisos.**

- Si un manejador de `LoadCompleted`, `ErrorsChanged` o `ValidationFailed` lanza, la excepción ya no se convierte en `LoadFailed` ni en `ValidationFailed`: se propaga. Controla las excepciones dentro de tus manejadores.
- En WPF, una excepción así durante `LoadDataCommand` llega al manejador de excepciones no controladas de la aplicación y, sin contexto de interfaz, puede cerrar el proceso.
- Un fallo al adoptar la tabla leída sale de `Load` y `LoadAsync`.
- `ImportWizardViewModel.Revalidate()` ya no abre un diálogo: muestra un aviso con detalle (clic o Ctrl+D).
- Si una regla lanza en `RevalidateAfterEdit`, no se invoca `OnProcessImportFinished`; si lanza tu sobrescritura de ese método, la excepción se propaga.
- Al recargar con errores previos, `ErrorsChanged` se dispara una sola vez, después de `LoadCompleted`.

### KUtilitiesCore.Logger

- `SchemaName` y `TableName` se leen al crear el logger: cambiarlos después no redirige las escrituras.
- Con `AutoCreateTable = true`, una tabla borrada se vuelve a crear. Si rotas la tabla de registro (renombrar y crear otra), usa `AutoCreateTable = false` o crea la nueva antes de renombrar.

## Novedades

- **GitHubUpdater:** descarga de assets privados por la API sin reenviar el token tras la redirección; verificación opcional con `SHA256SUMS.txt`; errores tipados (`GitHubUpdateException`); `TryCheckForUpdatesAsync`; `SemanticVersion` y canales `Stable` y `PreRelease`.
- **Encryption:** el cifrado DPAPI vuelve a estar disponible en `net10.0` (solo Windows).
- **Asistente de importación:** número de fila e icono de error en la vista previa; recuento de errores en la barra de estado; borrado de filas con revalidación automática.
- **Data.WPF:** textos de la interfaz en recursos (`KUtilitiesCore.Data.WPF.Properties.Strings`).

## Correcciones

- **Dal:** la carga masiva sin transacción externa ahora confirma los datos.
- **Dal:** un parámetro `null` se envía como `NULL`.
- **Dal:** las extensiones de contexto propagan la cancelación hasta la consulta.
- **Dal:** `WithResult<T>()` llena enumeraciones desde su valor numérico.
- **Dal:** los prefijos de columna `null` o vacíos se ignoran.
- **Logger:** se registran las entradas sin usuario o con textos más largos que su columna, y funcionan los nombres de esquema o tabla con `]` o `'`.
- **Asistente de importación:** borrar filas o una regla que lanza al revalidar ya no rompen el asistente.
