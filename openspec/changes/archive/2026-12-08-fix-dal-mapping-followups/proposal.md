# Proposal

## Why

Las revisiones adversariales de `fix-dal-strict-mapping` (PR 145) y de `fix-dal-async-cancellation` (PR 143) dejaron huecos de contrato en `KUtilitiesCore.Dal` que el desarrollador decidió el 2026-12-08 (`docs/MEMORY.md`, `docs/WORKLOG.md`). Conviene cerrarlos antes de publicar la `3.0.0`, porque todos tocan contratos públicos que aún no están en NuGet. Revisado en el código el 2026-12-08:

- **Qué propiedades se mapean.** La spec `dal-result-mapping` y `docs/adr/ARCHITECTURE.md` §4.1 hablan de «propiedad pública escribible». El código (`ColumnNameResolver.GetMappableProperties`) toma las públicas de instancia, sin índice, con descriptor `set` de cualquier visibilidad (`private set` e `init` incluidas). Lo que dice el código no está en el contrato ni tiene pruebas.
- **Prefijos `null` o vacíos.** Un prefijo vacío coincide con cualquier propiedad y se quita sin cambiar nada: con `SetColumnPrefixesToRemove("", "Usr")`, `UsrName` ya no se resuelve con la columna `Name`. Un prefijo `null` lanza `ArgumentNullException` (envuelta en `DataException` por `WithResult<T>()`; sin envolver al enumerar `Translate<T>()`).
- **`P-15`: `translate` nulo.** `ExecuteReader`, `ExecuteReaderAsync`, `ExecuteReaderCore` y `ExecuteReaderAsyncCore` declaran `IDataReaderConverter` no anulable, pero aceptan `null` y usan `DataReaderConverter.GetDefault()`. Quien pasa `null` recibe un warning por un uso que la librería admite.
- **`Q-13`: dependencia de SqlClient.** La spec `dal-async-cancellation` exige el mensaje propio y la excepción del proveedor en `InnerException`. Eso supone que SqlClient 7.x informa la cancelación con una `SqlException`. Si un proveedor lanza directamente `OperationCanceledException`, hoy se propaga sin pasar por el registro en `Debug`, y ninguna prueba cubre esa ruta.

## What Changes

- **Propiedades mapeables (sin cambio de código).** Se especifica y se prueba en las dos rutas (`WithResult<T>()` y `Translate<T>()`): se mapean las propiedades públicas de instancia, sin parámetros de índice y con descriptor `set` (público, `private` o `init`). No se mapean ni se exigen las de solo lectura, las estáticas, los indexadores ni las de `IgnoreMappingAttribute`.
- **Prefijos `null` o vacíos se ignoran.** Se ignoran en `SetColumnPrefixesToRemove` y en `TranslateOptions.ColumnPrefixesToRemove`, en las dos rutas, y los demás prefijos se aplican. Deja de lanzarse `ArgumentNullException` por un prefijo `null`.
- **`P-15`.** El parámetro `translate` pasa a `IDataReaderConverter?` en `IDaoContext.ExecuteReader`, `IDaoContext.ExecuteReaderAsync` y sus implementaciones y variantes `*Core` de `DaoContext`. La XML doc indica que con `null` cada resultado se devuelve como `DataTable`.
- **`Q-13`.** La spec se relaja: la excepción del proveedor va en `InnerException` «si la hay». Cuando el proveedor lanza `OperationCanceledException` durante la ejecución con el token cancelado, los cuatro métodos asíncronos la propagan tal cual, sin envolverla en `DataAccessException`, y la registran en `Debug`. Las dos formas, una `SqlException` sin error del servidor y una `OperationCanceledException` directa, se cubren con el proveedor simulado.
- **Documentación.** `docs/adr/ARCHITECTURE.md` §4.1 (qué propiedades se mapean) y §4.7 (cancelación «si la hay»). La aprobación del desarrollador para los dos contratos está registrada en `docs/WORKLOG.md` (2026-12-08). También la wiki `docs/KUtilitiesCore.Dal.md` y `docs/PITFALLS.md`.

**Compatibilidad (paquete NuGet `KUtilitiesCore.Dal`):**

- Prefijos: quien pasaba un prefijo `null` recibía una excepción; ahora el prefijo se ignora. Quien pasaba `""` antes de otros prefijos veía cómo esos prefijos dejaban de aplicarse; ahora se aplican. Cambio de comportamiento observable sin cambio de firma, a favor del consumidor. Va en las notas de la `3.0.0`.
- `P-15`: compatible a nivel binario (la anulabilidad es un atributo). Compatible en código para los llamadores: desaparece el warning al pasar `null`. Un implementador externo de `IDaoContext` que conserve `IDataReaderConverter` no anulable recibe el warning `CS8767`. No afecta a `DataAccess` ni a sus implementadores.
- `Q-13`: sin cambio para SqlClient 7.x. Con un proveedor que lance `OperationCanceledException` directamente, el resultado sigue siendo esa excepción; solo se añade la entrada de `Debug`.
- Propiedades mapeables: sin cambio de comportamiento; solo se documenta.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `dal-result-mapping`: precisa qué propiedades se mapean y se exigen. Añade los requisitos de prefijos `null` o vacíos y del convertidor por omisión cuando `translate` es `null`.
- `dal-async-cancellation`: la excepción del proveedor en `InnerException` pasa a ser «si la hay». Se añade la propagación de una `OperationCanceledException` del proveedor y su registro en `Debug`.
- `dal-context-extensions`: el token de la excepción de cancelación solo es el recibido cuando el proveedor informa con una `DbException` (sin cambio de código; añadido tras la segunda revisión adversarial).

Parte de los changes archivados `2026-12-06-fix-dal-strict-mapping` y `2026-12-05-fix-dal-async-cancellation`. No requiere ADR: no hay proyectos, dependencias ni límites nuevos (`AGENTS.md` §4, `Q-14`).

## Impact

| Proyecto | Efecto |
| :--- | :--- |
| `KUtilitiesCore.Dal` | `Helpers/ColumnNameResolver.cs` (prefijos `null` o vacíos; XML doc de las propiedades mapeables), `IDAOContext.cs` y `DaoContext.cs` (`IDataReaderConverter?` y `catch` de `OperationCanceledException` en los cuatro métodos asíncronos), XML doc de `IDataReaderConverter.SetColumnPrefixesToRemove` y `TranslateOptions.ColumnPrefixesToRemove` |
| `KUtilitiesCore.DataAccessTests` | Pruebas nuevas en `DataReaderConverterTests`, `DataReaderTranslateTests`, `DaoContextTests` y `DaoContextCancellationTests`; `CancellationFakeProvider` acepta cualquier `Exception` |
| `KUtilitiesCore.DataAccess` | Sin cambios: la abstracción no conoce `IDataReaderConverter` ni `DaoContext` |
| `DataAccess.EfCore`, `DataAccess.Http`, `Logger` | Sin cambios: no usan `DataReaderConverter` ni `DaoContext` |
| `KUtilitiesCore`, `Encryption` | Sin cambios: `Dal` los usa, pero nada de ellos interviene |
| `Data*`, `MVVM*`, UI | Sin cambios: no hablan con la base de datos (sin checklist manual de UI) |

Sin paquetes nuevos. Documentación: `docs/KUtilitiesCore.Dal.md`, `docs/adr/ARCHITECTURE.md` §4.1 y §4.7, `docs/PITFALLS.md`, `docs/PLAN.md` y `docs/WORKLOG.md`.

## Fuera de alcance

- Mapear una propiedad heredada cuyo `set` privado está declarado en la clase base. La reflexión desde el tipo derivado no ve ese descriptor: hoy no se mapea ni se exige. Se fija con una prueba y se documenta; cambiarlo requiere otra decisión.
- Prefijos formados solo por espacios: se tratan como cualquier otro prefijo.
- `TranslateOptions.RequiredProperties` e `IgnoreMissingColumns`: siguen sin usarse.
- Unificar el mensaje y el tipo de error del mapeo estricto de `Translate<T>()` (`InvalidOperationException` con la primera propiedad) con el de `WithResult<T>()`.
- Observar el token durante la lectura de filas (`P-20`) y `ConfigureAwait(false)` en `ExecuteReaderAsync` (`P-25`).
- Las notas de la `3.0.0`: se redactan después, en su propia tarea de `PLAN.md`, con las líneas de compatibilidad de esta proposal.
