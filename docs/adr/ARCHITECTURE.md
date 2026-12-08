# ARCHITECTURE.md — Arquitectura y registro de decisiones de KUtilitiesCore

> **Uso (agente):** léelo antes de tocar límites entre proyectos o contratos públicos. Actualízalo cuando un change agregue un proyecto, cambie una dependencia entre proyectos o fije un contrato de comportamiento (sección 4), y registra cada decisión duradera como ADR (sección 6).
> **Fuente:** describe solo lo que existe en el código (`*.csproj`, tipos públicos); si discrepa del código, manda el código y se corrige este archivo.

## 1. Visión

KUtilitiesCore es una suite de **librerías de clases .NET 10** que se publican como paquetes NuGet (`KUtilitiesCore.<Proyecto>`) y que otras aplicaciones consumen: no contiene una aplicación, una API ni un proyecto de base de datos. Cada proyecto resuelve un problema transversal (validación, cifrado, MVVM, acceso a datos, importación/exportación, logging, actualización) con dependencias mínimas y contratos documentados en español.

## 2. Mapa de componentes

Una flecha `A --> B` significa que A tiene un `ProjectReference` a B (verificado en los `.csproj`).

```mermaid
flowchart LR
    subgraph Base
        Enc["Encryption"]
        Core["KUtilitiesCore"]
        Log["Logger (netstandard2.0)"]
    end
    subgraph Presentacion["Presentación"]
        MVVM["MVVM"]
        Msg["MVVM.Messaging"]
        WPF["Data.WPF (net10.0-windows)"]
        Win["Data.Win (net10.0-windows)"]
    end
    subgraph Datos["Datos / ETL"]
        Data["Data"]
        Wizard["Data.Wizard"]
    end
    subgraph Acceso["Acceso a datos"]
        DA["DataAccess (netstandard2.1)"]
        Dal["Dal (SQL Server)"]
        EfCore["DataAccess.EfCore"]
        Http["DataAccess.Http"]
    end
    GH["GitHubUpdater"]

    Core --> Enc
    MVVM --> Core
    Data --> Core
    Wizard --> Data
    Win --> Data
    Win --> Wizard
    WPF --> Wizard
    WPF --> Data
    WPF --> MVVM
    Dal --> Enc
    Dal --> Log
    Dal --> DA
    Dal --> Core
    EfCore --> DA
    Http --> DA
    GH --> Enc
```

## 3. Módulos y límites

| Módulo | Carpeta | TFM | Puede depender de | Contrato público principal |
| :--- | :--- | :--- | :--- | :--- |
| `KUtilitiesCore` | `KUtilitiesCore/` | net10.0 | `Encryption` | Validación, conversión, extensiones, `IMetrics` |
| `Encryption` | `KUtiitiesCore.Encryption/` (triple «i») | net10.0 | — | AES/Base64, DPAPI (solo Windows), hash |
| `Logger` | `KUtilities.Logger/` | netstandard2.0 | — | Proveedores de `ILogger` (archivo, SQL Server, consola) |
| `MVVM` | `KUtilitiesCore.MVVM/` | net10.0 | `KUtilitiesCore` | `RelayCommand`, ViewModels base, `ISupportMessageService` |
| `MVVM.Messaging` | `KUtilitiesCore.MVVM.Messaging/` | net10.0 | — | Bus de mensajes con referencias débiles |
| `Data` | `KUtilitiesCore.Data/` | net10.0 | `KUtilitiesCore` | Importación/exportación CSV y Excel (ClosedXML), `ImportManager` |
| `Data.Wizard` | `KUtilitiesCore.Data.Wizard/` | net10.0 | `Data` | `ImportWizardController` (agnóstico de UI) |
| `Data.Win` | `KUtilitiesCore.Data.Win/` | net10.0-windows | `Data`, `Data.Wizard` | `ImportWizardForm` (WinForms) |
| `Data.WPF` | `KUtilitiesCore.Data.WPF/` | net10.0-windows | `Data`, `Data.Wizard`, `MVVM` | `ImportWizardWindow`, `WpfMessageService` |
| `DataAccess` | `KUtilitiesCore.DataAccess/` | netstandard2.1 | — | Unit of Work, repositorios, Specification, paginación, `ITransaction` |
| `Dal` | `KUtilitiesCore.Dal/` | net10.0 | `DataAccess`, `KUtilitiesCore`, `Encryption`, `Logger` | `DaoContext`, `DaoUnitOfWork`, `DataReaderConverter`, `BulkInsert` |
| `DataAccess.EfCore` | `KUtilitiesCore.DataAccess.EfCore/` | net10.0 | `DataAccess` | Implementación EF Core 10 de `DataAccess` |
| `DataAccess.Http` | `KUtilitiesCore.DataAccess.Http/` | net10.0 | `DataAccess` | Cliente REST con Polly que implementa `DataAccess` |
| `GitHubUpdater` | `KUtilitiesCore.GitHubUpdater/` | net10.0 | `Encryption` | Actualización desde releases de GitHub |

**Reglas de dependencia:**
- `DataAccess` no depende de ningún proyecto: es la capa de abstracciones y las implementaciones (`Dal`, `EfCore`, `Http`) dependen de ella, nunca al revés ni entre sí.
- `Data.Wizard` no referencia WinForms ni WPF; la UI (`Data.Win`, `Data.WPF`) depende del asistente, no al revés.
- `Data.WPF` no referencia Windows Forms (`UseWPF` sin `UseWindowsForms`).
- Sin `InternalsVisibleTo`: los tipos internos se ejercitan desde las pruebas a través de las puertas públicas (p. ej. `DaoContext.ExecuteReaderCore`).

## 4. Contratos de comportamiento vigentes

Contratos fijados por changes archivados de OpenSpec (la spec viva está en `openspec/specs/`). Migrados desde el `AGENTS.md` anterior a la inicialización del Harness.

### 4.1 Dal: mapeo de resultados

- `IMappingStrategy.Map(DataTable)` es interno de `Dal`. Estrategias: `ObjectMappingStrategy<TResult>` (reflexión, requiere `class, new()`), `DelegateMappingStrategy<TResult>` (delegado, sin restricciones) y `DataTableMappingStrategy` (`DataTable` crudo).
- `IReaderResultSet.GetResult<TResult>()` exige `where TResult : class, new()`; `GetResultUnsafe<TResult>()` no tiene restricciones (para structs o records sin constructor sin parámetros).
- `DataReaderConverter` es un builder fluido: `.Create().WithResult<T>().WithResult<T>(mapper).WithDefaultDataTable()`.
- El mapeo por reflexión de `WithResult<T>()` y `Translate<T>()` resuelve columnas con las mismas reglas (helper interno `ColumnNameResolver`): sin distinguir mayúsculas, después sin los prefijos de `ColumnPrefixesToRemove` y, por último, sin `_` ni espacios. Los prefijos `null` o vacíos se ignoran y, de los demás, se quita solo el primero que coincide, aunque la columna resultante no exista. Se mapean las propiedades públicas de instancia, sin índice y escribibles desde el modelo (`PropertyInfo.CanWrite`: `set` público, `private` o `init`); no lo son un `private set` declarado en la clase base ni un `override` que solo declara `get`. Una propiedad ocultada con `new` se asigna dos veces (`P-30`). Con `StrictMapping`, una propiedad mapeable sin columna falla salvo `OptionalMappingAttribute`; `IgnoreMappingAttribute` la excluye del mapeo y de la validación (changes `fix-dal-strict-mapping` y `fix-dal-mapping-followups`; spec `dal-result-mapping`).
- `ExecuteReader` y `ExecuteReaderAsync` aceptan `translate` nulo: cada conjunto de resultados se devuelve como `DataTable`.
- Las carpetas `SPHelper/` y `Paging/` de `Dal`/`DataAccess` están excluidas de la compilación (`<Compile Remove>`).

### 4.2 Dal: hooks `OnConnectionOpened` (change `dal-onconnectionopened-reentrancy`)

- `DaoContext` publica la conexión abierta en el campo volátil `_openedConnection` **antes** de invocar los hooks; por eso leer `Connection` dentro de `OnConnectionOpened`/`OnConnectionOpenedAsync` es seguro (no hay error de reentrada del `Lazy`).
- Orden en `CreateConnection()`: `CreateConnectionCore()` (crea y abre, sin hooks ni publicación) → publica `_openedConnection` → `EnableSqlLogging` → hook síncrono → hook asíncrono (`.GetAwaiter().GetResult()`). Los hooks se disparan **una vez por conexión lógica**; los accesos concurrentes esperan en el `Lazy` y comparten la instancia.
- `DatabaseExists()` sondea con `CreateConnectionCore()`: no dispara hooks ni materializa la conexión lógica.
- **Fail-closed:** si un hook (o `EnableSqlLogging`) lanza, se libera la conexión, se anula `_openedConnection` y el error se envuelve en `DataAccessException`; el `Lazy` (`ExecutionAndPublication`) lo cachea y todo acceso posterior relanza **la misma** excepción: el consumidor debe crear un contexto nuevo. `Dispose()` también anula `_openedConnection`.
- `OnConnectionOpenedAsync` (`Func<ISqlExecutorContext, Task>?`) bloquea la materialización hasta completar; los handlers deben usar `ConfigureAwait(false)`. Es un miembro nuevo de `ISqlExecutorContext`: cambio incompatible para implementadores externos.

### 4.3 Dal: transacciones del Unit of Work (change `dal-explicit-transactions`)

- El UoW de `Dal` **nunca abre transacciones implícitas**: `DaoUowContext.Transaction` solo devuelve la transacción registrada explícitamente (o `null`), con un chequeo de vitalidad que anula la referencia si el consumidor la terminó fuera del UoW.
- `DaoUnitOfWork.BeginTransaction(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)` delega en `IDaoContext.BeginTransaction` (cuyo valor por omisión sigue siendo `Snapshot`; `BulkOperationsService` no depende de él: sin transacción externa abre la suya en `ReadCommitted`, la confirma al terminar y la revierte si falla, change `fix-bulk-local-transaction`) y registra la transacción. Llamar a `IDaoContext.BeginTransaction` directamente **no** la registra en el UoW.
- `SaveChanges` devuelve 1 solo con una transacción registrada viva (hace commit y la limpia); si no, devuelve 0 (autocommit). `Rollback` revierte la registrada o no hace nada. La participación es por operación mediante el parámetro opcional `ITransaction?`; una transacción de otra conexión lanza `DataAccessException` antes de ejecutar.
- `TransactionBase.Dispose` sin `Commit` previo hace rollback: un `using` sin `Commit()` revierte.
- `SaveChangesAsync` es la fachada asíncrona: sin transacción completa síncronamente (`Task.FromResult(0)`); con transacción, delega el commit bloqueante al thread pool (sync-over-async documentado; `CommitAsync` se evaluó y se rechazó).

### 4.4 Importación: `ImportManager` y asistentes (changes `importwizard-etl-improvements`, `import-wizard-validate-on-load`, `fix-wizard-revalidation-failures` y `fix-wizard-revalidation-followups`)

- `ImportManager.ReadData(DataTable)` **adopta** la tabla del llamador sin clonarla: el llamador la libera; el manager pinta los errores (`SetColumnError`) sobre ella. `ValidateDataTypes()` devuelve `false` con cero filas, coherente con `ValidationErrors.IsValid`.
- `ImportManager.CreateResultTable()` devuelve una proyección **tipada y propiedad del llamador** (columnas según `TargetType`, sin `_RowIndex`/`_IsValid`); `DataSource` sigue siendo todo `string` para pintar errores en la UI.
- `ImportWizardForm.ResultData` es una proyección tipada creada con `CreateResultTable()` y liberada por el asistente: se puede leer tras liberar el formulario. `ValidationFailure.PropertyName` lleva el `FieldName`; la grilla de errores resuelve el `DisplayName`.
- La vista previa enlaza un `DataView` con la columna `_HasError` (filtro `[_HasError] = true`); las ediciones pendientes de la grilla se confirman con `CurrencyManager.EndCurrentEdit()` antes de validar (`CommitPendingGridEdit`).
- Costuras de prueba de WinForms: métodos gancho `[EditorBrowsable(EditorBrowsableState.Never)]` en los controles de configuración y la subclase `TestableImportWizardForm` en `KUtilitiesCore.Data.WinTests`.
- `ImportManager.ValidateDataTypes()` señala todo fallo (obligatorio, tipo o regla de negocio) en la celda, cuando hay columna, y en `DataRow.RowError` con una línea `{DisplayName}: {mensaje}` por fallo. Una fila que incumple una regla no es válida.
- `ImportWizardController.Load`/`LoadAsync` validan después de `LoadCompleted`, en el hilo del llamador y con `IsLoading` activo, solo si hay filas. Es síncrono porque `DataTable` tiene afinidad de hilo; se descartó validar en segundo plano.
- `CanImport` es la única regla de disponibilidad para todas las vistas: filas sin borrar, datos vigentes y una validación completada sin errores.
- Una excepción en la validación inicial no es un fallo de lectura: se notifica por `ValidationFailed`, se descarta el resultado y la importación queda deshabilitada.
- La importación ignora las filas borradas de la tabla adoptada, pendientes de aceptar o ya retiradas: no se mapean, no se validan, no reciben marcas ni llegan al resultado; el índice de un error sigue siendo la posición de su fila en la tabla. Una fila borrada pierde las marcas que tenía: al borrarse, si la observa `ImportWizardController`, y al leerse con `ImportManager.ReadData`. Se descartó llamar a `AcceptChanges()` porque modifica el estado de una tabla del llamador.
- `ImportWizardController` observa `DataTable.RowDeleted` mientras usa la tabla y programa una revalidación diferida. Sin filas vigentes (`ActiveRowCount == 0`) no hay resultado ni errores y la importación queda deshabilitada. No se soporta `DataTable.Clear()` durante el uso.
- Una excepción en la revalidación diferida no se propaga: se descarta el resultado, se retiran las marcas, se deshabilita la importación y se notifica `ValidationFailed` con `IsBackground`; las vistas avisan solo en la barra de estado. `Revalidate()` e `Import()` explícitos siguen propagando la excepción.
- `ImportWizardController` protege solo la lectura del origen y la validación; dispara sus eventos con el estado ya completo. La excepción de un suscriptor llega a quien disparó el evento (el llamador o, en la revalidación diferida, el temporizador de la interfaz) y nunca se notifica como `LoadFailed` ni como `ValidationFailed`.
- `RevalidateSilently()` es la revalidación inmediata de las vistas: el fallo de una regla se notifica con `ValidationFailed` e `IsBackground`, igual que en la diferida. El detalle de ese fallo se abre pulsando el aviso o con Ctrl+D en ambos asistentes.

### 4.6 Dal: parámetros (change `fix-dal-sql-parameters`)

- Una cadena (`DbType.String`) agregada sin tamaño, o con tamaño 0, se declara: de entrada, 4000 si tiene hasta 4000 caracteres (o es nula) y -1 si tiene más; de salida o entrada/salida, -1. Un tamaño explícito se respeta.
- En `Input` e `InputOutput`, `null` se envía como `NULL` en todas las sobrecargas de `Add`; `GetParamValue<T>` devuelve `default` ante `NULL`.
- El tamaño y los nulos se resuelven en `Add`; cambiar `DbParameter.Value` después no los recalcula.

### 4.7 Dal: cancelación de los métodos asíncronos (changes `fix-dal-async-cancellation` y `fix-dal-mapping-followups`)

- `ExecuteNonQueryAsync`, `ScalarAsync`, `ExecuteReaderAsync` y `FillDataSetAsync` de `DaoContext` terminan cancelados con `OperationCanceledException` cuando el token se cancela durante la ejecución, y se registra en `Debug`. Si el proveedor informa con una `DbException`, la excepción lleva el token recibido y esa `DbException` como `InnerException`; si lanza él mismo `OperationCanceledException`, se propaga esa instancia sin envolverla, con su propio token.
- Es cancelación solo si el token está cancelado y la excepción no trae un error del servidor (`SqlError` con número distinto de 0 y severidad 11 o mayor); si lo trae, sigue siendo `DataAccessException`.
- El contexto no confirma, revierte ni libera la transacción del llamador al cancelar, y sigue utilizable mientras la conexión siga abierta.
- La lectura de filas posterior a la ejecución no observa el token; en `UpdateDataSetAsync` el token solo evita empezar.

## 5. Flujo representativo (consulta con Unit of Work de `Dal`)

```mermaid
sequenceDiagram
    participant App as Aplicación consumidora
    participant UoW as DaoUnitOfWork
    participant Ctx as DaoContext
    participant SQL as SQL Server
    App->>UoW: BeginTransaction(ReadCommitted)
    UoW->>Ctx: BeginTransaction(level)
    Ctx->>SQL: abre conexión (hooks una vez)
    App->>Ctx: ExecuteReader(sp, parámetros, tx)
    Ctx->>SQL: EXEC sp
    SQL-->>Ctx: result sets
    Ctx-->>App: IReaderResultSet (DataReaderConverter)
    App->>UoW: SaveChanges()
    UoW->>SQL: COMMIT
    UoW-->>App: 1
```

### 4.5 GitHubUpdater: repos privados y token (change `github-updater-private-releases`)

- El token se obtiene de `IGitHubTokenProvider` **una vez por operación** y nunca se persiste ni se guarda en caché en la biblioteca; `IAppUpdateInfo` e `IGitHubRepositoryInfo` no lo exponen y `SaveChanges` no lo escribe. La caché, si hace falta, es del proveedor.
- El token solo viaja en la **primera** solicitud HTTP. Las redirecciones (301/302/303/307/308) se siguen a mano, solo a `https`, con 5 saltos como máximo y sin `Authorization`.
- Las fallas de GitHub, red, integridad, configuración y proveedor son `GitHubUpdateException` con `Reason` (`GitHubUpdateFailureReason`); la cancelación del llamador es `OperationCanceledException` sin envolver. `TryCheckForUpdatesAsync` nunca lanza.
- Con `RequireChecksum`, `SHA256SUMS.txt` (máx. 1 MB) se valida **antes** de descargar el instalador; este se descarga a un temporal, se verifica su SHA-256 y solo entonces se mueve al destino y se emite `Downloaded`. Ante falla o cancelación el temporal se borra y un archivo previo se conserva.
- La biblioteca no envía el token a ninguna URL que no sea `https`; las rutas heredadas envían entonces la solicitud de forma anónima.
- `Draft` nunca se ofrece, en ningún canal; gana la mayor `SemanticVersion`, no la fecha. Ni el token ni su texto cifrado aparecen en mensajes, eventos, resultados ni `Trace`.

## 6. Registro de ADR

| ID | Título | Estado | Fecha |
| :--- | :--- | :--- | :--- |
| ADR-001 | Abstracciones en `DataAccess` con implementaciones intercambiables | Aceptado (retroactivo) | 2026-11-30 |
| ADR-002 | MSTest + Moq como marco de pruebas en lugar de xUnit + NSubstitute del Harness | Aceptado | 2026-11-30 |
| ADR-003 | Fuente única de skills (`IA-Specs/skills/`) con enlaces por agente | Aceptado | 2026-11-30 |
| ADR-004 | Token fuera de la configuración, SemVer propio y DPAPI por anotación | Aceptado | 2026-12-01 |

### ADR-001 — Abstracciones en `DataAccess` con implementaciones intercambiables

- **Contexto:** los consumidores necesitan acceso a datos por SQL Server con SP, por EF Core o por una API REST sin cambiar su código de dominio.
- **Decisión:** `DataAccess` (netstandard2.1, `Nullable disable`) define Unit of Work, repositorios, Specification y paginación; `Dal`, `DataAccess.EfCore` y `DataAccess.Http` los implementan en proyectos separados.
- **Consecuencias:** un cambio en `DataAccess` es potencialmente incompatible para las tres implementaciones y para implementadores externos; se evalúa con `codegraph_impact` o búsqueda de implementadores antes de aplicarlo.
- **Alternativas rechazadas:** un único proyecto con las tres implementaciones (arrastra dependencias de EF Core y Polly a todos los consumidores).

### ADR-002 — MSTest + Moq como marco de pruebas

- **Contexto:** el estándar del Harness fija xUnit + NSubstitute para proyectos nuevos, pero KUtilitiesCore ya tiene 8 proyectos de pruebas con MSTest (Microsoft.Testing.Platform) y Moq en `DataAccessTests`, y el desarrollador declaró MSTest + Moq como infraestructura deseada.
- **Decisión:** las pruebas nuevas usan MSTest y, si necesitan dobles, Moq. `KUtilitiesCore.MVVMTests.EventCommandBinder` se mantiene en xunit.v3 como excepción histórica.
- **Consecuencias:** las plantillas de prueba del Harness (p. ej. en `docs/ia-harness-wpf.md`) se adaptan a MSTest; no se introducen NSubstitute ni xUnit en proyectos nuevos.
- **Alternativas rechazadas:** migrar a xUnit + NSubstitute (costo alto sin beneficio para una librería ya cubierta).

### ADR-003 — Fuente única de skills con enlaces por agente

- **Contexto:** el proyecto se trabaja con OpenCode, Claude Code, Cursor y Codex; cada uno lee skills de su propia carpeta y antes había copias divergentes (`.agents/skills/`, `.opencode/skills/`).
- **Decisión:** los skills viven solo en `IA-Specs/skills/<skill>/SKILL.md` y los subagentes en `IA-Specs/agents/` (Claude Code y Cursor), `IA-Specs/agents-opencode/` y `IA-Specs/agents-codex/`. `tools/Sync-AgentSkills.ps1` crea enlaces (*junctions* en Windows) en `.opencode/skills/`, `.claude/skills/`, `.cursor/skills/`, `.agents/skills/` y en las carpetas `agents` de cada herramienta. Los enlaces no se versionan.
- **Consecuencias:** tras clonar, o al crear, renombrar o borrar un skill, hay que ejecutar el script. Los skills de OpenSpec generados por el CLI se mueven a `IA-Specs/skills/` tras cada `openspec update`.
- **Alternativas rechazadas:** copias por agente (divergen) y enlaces simbólicos de Git (en Windows requieren privilegios y se degradan a texto plano).

### ADR-004 — Token fuera de la configuración, SemVer propio y DPAPI por anotación

- **Contexto:** `AppUpdateInfo` persistía el token cifrado con una clave literal embebida y nunca lo recuperaba; DPAPI no se compilaba en `net10.0` por `#if WINDOWS`/`#if windows`; la versión descartaba el sufijo de prelanzamiento. En una aplicación instalada en la PC del cliente, cualquier token presente se puede extraer.
- **Decisión:** el token sale de la configuración y se obtiene con `IGitHubTokenProvider` (memoria, archivo cifrado o API del consumidor); `SemanticVersion` propio (SemVer 2.0.0, sin dependencias nuevas); DPAPI se compila siempre con `[SupportedOSPlatform("windows")]` y guarda `OperatingSystem.IsWindows()`, sin TFM `-windows`. Cambio incompatible: `v3.0.0.0`, con Encryption y GitHubUpdater publicados juntos.
- **Consecuencias:** `SecureString` deja de usarse (en .NET moderno no protege); quien llame a DPAPI sin guarda recibe `CA1416`; los consumidores de 2.x migran con la guía de la wiki.
- **Alternativas rechazadas:** conservar el token en `AppUpdateInfo` con `[Obsolete]` (dos formas de persistir); `NuGet.Versioning` o `Semver` (aceptan cuatro partes o añaden una dependencia); un servicio DPAPI propio en GitHubUpdater (duplica código).

## 7. Plantilla de ADR

```markdown
### ADR-NNN — Título

- **Contexto:** problema y fuerzas en juego.
- **Decisión:** qué se decide, en una o dos frases.
- **Consecuencias:** qué cambia, qué se vuelve más fácil o más difícil.
- **Alternativas rechazadas:** cuáles y por qué.
```
