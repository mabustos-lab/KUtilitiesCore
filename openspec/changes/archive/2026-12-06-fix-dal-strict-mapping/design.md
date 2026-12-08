# Design

## Context

`KUtilitiesCore.Dal` tiene dos rutas de mapeo por reflexión: `Translator<T>` (extensión `IDataReader.Translate<T>()`, lee del lector) y `ObjectMappingStrategy<T>` → `ReaderResultSet.DataTableToEnumerable<T>` (`DataReaderConverter.WithResult<T>()`, lee de un `DataTable` cargado del lector). La primera ya cumplía el contrato de `TranslateOptions` y de los atributos; la segunda no.

## Decisiones

### D1. Validar el mapeo estricto sobre todas las propiedades candidatas

Candidatas: propiedades públicas escribibles sin `IgnoreMappingAttribute`. Cada una se resuelve contra las columnas; las que no tienen columna y no llevan `OptionalMappingAttribute` se acumulan y, con mapeo estricto, se lanza una sola `InvalidOperationException` que las nombra todas («Mapeo estricto fallido: las propiedades {lista} de {Tipo} no tienen columna en el resultado.»). `Translator<T>` lanza en la primera; se deja así para no cambiar su mensaje.

### D2. Un único resolvedor de columnas (`ColumnNameResolver`, interno)

Se extraen de `Translator<T>` `TryFindColumnIndex`, `RemovePrefixes` y `NormalizeName`, más la construcción del índice (`OrdinalIgnoreCase`; si dos columnas solo difieren en mayúsculas gana la última, como antes en `Translator<T>`). `ReaderResultSet` guarda `Mapping` (propiedad + posición) y lee `row[índice]` en lugar de `row[nombre]`.

**Alternativa rechazada:** que `ReaderResultSet` usara `DataColumnCollection.Contains`, que ya ignora mayúsculas: no aplica prefijos ni normalización y dejaría las dos rutas distintas.

### D3. `IgnoreMappingAttribute` excluye también del mapeo

El XML doc del atributo dice «será ignorada durante la traducción»; `Translator<T>` ya lo hacía. Es un cambio de comportamiento en `WithResult<T>()`, documentado como tal.

## Reutilización (`docs/reuse-first.md`)

| Componente | Opción | Motivo |
| :-- | :-- | :-- |
| Resolución de columnas | Reutilizar la de `Translator<T>` extrayéndola a un helper interno | Ya probada en la otra ruta; evita una tercera variante |
| Representación propiedad-columna | Reutilizar `Mapping` (interno, `IDataReaderExt.cs`) | Mismo propósito |
| Conversión de valores | Sin cambios | Fuera de alcance |

## Risks

- Consumidores de 3.0.0 preliminar que activaban el mapeo estricto con modelos incompletos empezarán a recibir excepciones: se anota en las notas de la versión.
- El emparejamiento normalizado puede asociar una propiedad a una columna no prevista (por ejemplo `UserName` con `user_name` cuando también existe `username`): gana la coincidencia directa sin distinguir mayúsculas, como ya ocurría en `Translator<T>`.
