# Proposal

## Why

La versión 3.0.0 de `KUtilitiesCore.Dal` todavía no está publicada en NuGet. El estándar de API del AI Harness (`IA-Harness/docs/ai-harness-dotnet10-api.md` y su anexo PostgreSQL) documenta que en 3.0.0 `SetStrictMapping(true)` no detecta columnas que no coinciden; se comprobó contra PostgreSQL 15 con un paquete compilado desde `Dev-NET10`. Revisado en el código el 2026-12-06:

- **Mapeo estricto que nunca lanza.** `ReaderResultSet.GetProperties` (ruta de `DataReaderConverter.WithResult<T>()`) filtraba primero las propiedades que sí tenían columna y después buscaba las faltantes dentro de ese filtro: el conjunto era siempre vacío.
- **Atributos sin efecto.** Esa ruta no leía `OptionalMappingAttribute` ni `IgnoreMappingAttribute`; una propiedad ignorada se asignaba si existía su columna.
- **Dos rutas con reglas distintas.** `Translator<T>` (`IDataReader.Translate<T>()`) busca columnas sin distinguir mayúsculas, aplica `ColumnPrefixesToRemove` y no toma en cuenta guiones bajos ni espacios. `ReaderResultSet` comparaba el nombre exacto. Con PostgreSQL (identificadores sin comillas en minúsculas) `WithResult<T>()` dejaba las propiedades vacías sin avisar.

## What Changes

- `WithResult<T>()` con `SetStrictMapping(true)` lanza `InvalidOperationException` (envuelta en `DataException` por `BuildReaderResultSet`) cuando una propiedad escribible no tiene columna; el mensaje nombra las propiedades y el tipo.
- `OptionalMappingAttribute` permite que la propiedad falte; `IgnoreMappingAttribute` la excluye del mapeo y de la validación, como en `Translator<T>`.
- Nuevo helper interno `ColumnNameResolver`, usado por `Translator<T>` y `ReaderResultSet`: coincidencia sin distinguir mayúsculas, después sin prefijos y, por último, normalizada sin `_` ni espacios.

**Compatibilidad (paquete NuGet `KUtilitiesCore.Dal`):** ninguna firma pública cambia. Cambia el comportamiento observable de `WithResult<T>()`:

- Con mapeo estricto, un resultado sin todas las columnas ahora lanza. **Incompatible** para quien activaba `SetStrictMapping(true)` con modelos que tienen propiedades sin columna.
- Sin mapeo estricto, se llenan propiedades que antes quedaban vacías (columna en otra capitalización, en snake_case o con prefijo).
- Una propiedad con `IgnoreMappingAttribute` ya no se asigna aunque exista su columna.

`Translator<T>` no cambia de comportamiento. No afecta a implementadores externos de `DataAccess`.

## Capabilities

### New Capabilities

- `dal-result-mapping`: contrato del mapeo por reflexión de `DataReaderConverter.WithResult<T>()`: resolución de columnas, mapeo estricto y atributos de mapeo.

### Modified Capabilities

Ninguna.

## Impact

| Proyecto | Efecto |
| :--- | :--- |
| `KUtilitiesCore.Dal` | `Helpers/ReaderResultSet.cs` (`GetMappings`), `Helpers/IDataReaderExt.cs` (`Translator<T>` usa el helper), `Helpers/ColumnNameResolver.cs` (nuevo, interno) |
| `KUtilitiesCore.DataAccessTests` | 7 pruebas nuevas en `DataReaderConverterTests` con `DbDataReader` simulado |
| `KUtilitiesCore.DataAccess` | Sin cambios: la abstracción no se toca |
| `DataAccess.EfCore`, `DataAccess.Http`, `Logger` | Sin cambios: no usan `DataReaderConverter` |
| `Data*`, `MVVM*`, UI | Sin cambios: no hablan con la base de datos |

Sin paquetes nuevos. Documentación: wiki `docs/KUtilitiesCore.Dal.md`, `docs/adr/ARCHITECTURE.md` §4.1 (archivo protegido; aprobado por el desarrollador el 2026-12-06 al pedir cerrar los pendientes), `docs/PITFALLS.md`, `docs/PLAN.md` y `docs/WORKLOG.md`.

## Fuera de alcance

- `TranslateOptions.RequiredProperties` e `IgnoreMissingColumns`: siguen sin usarse en ninguna de las dos rutas.
- Conversión de enumeraciones: `Translator<T>` usa `Enum.ToObject` y `ReaderResultSet` `Convert.ChangeType`; no se unifica aquí.
- `GetResult<T>()` sobre un `DataTable` de `WithDefaultDataTable()` sigue usando opciones por omisión (sin mapeo estricto).
- Actualizar los documentos del IA-Harness: se hace en ese repositorio cuando se publique la versión.
