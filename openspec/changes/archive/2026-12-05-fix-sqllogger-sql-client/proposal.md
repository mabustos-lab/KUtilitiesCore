# Proposal

## Why

`docs/sql-client-standards.md` §9 registra la brecha de `SqlLogger` (`KUtilitiesCore.Logger`, propuesta `P-16`, tercera parte). Se comprobó en el código el 2026-12-05 (`KUtilities.Logger/SqlLogger.cs`):

- **`AddWithValue`.** Los ocho parámetros del `INSERT` infieren el tipo del valor. Hay tres efectos:
  - `Timestamp` viaja como `datetime` y pierde precisión frente a la columna `datetime2(7)`.
  - Un `UserName` nulo (si `ResolveUser` devuelve `null`) hace fallar el `INSERT`.
  - Cada longitud distinta de mensaje genera un plan distinto.

  Como el logger se traga los errores (los escribe en `Debug`), la entrada se pierde sin aviso.
- **Identificadores.** `SchemaName` y `TableName` se interpolan entre corchetes sin duplicar `]`, y dentro del literal de `OBJECT_ID(N'...')` sin duplicar `'`: un nombre con esos caracteres rompe el SQL o permite inyectarlo desde la configuración.
- **Validación de la tabla.** El indicador «tabla validada» es un campo estático de `SqlLogger<T>`, así que existe una vez por tipo de categoría. Un segundo logger del mismo tipo con otra cadena de conexión, otro esquema u otra tabla nunca crea su tabla, y todas sus escrituras fallan en silencio.
- Hallazgo menor: el mensaje de error de `EnsureDatabaseCreated` está en inglés (`AGENTS.md` §2.1).

## What Changes

- `WriteLog` declara cada parámetro con su tipo y tamaño, iguales a los de la tabla que crea `EnsureDatabaseCreated`:
  - `Timestamp` → `datetime2(7)`; `EventId` → `int`.
  - `LogLevel` → `nvarchar(50)`; `Category` y `UserName` → `nvarchar(255)`; `ApplicationName` → `nvarchar(100)`.
  - `Message` y `Exception` → `nvarchar(max)`.
  - Todo valor nulo se envía como `NULL`.
- **Recorte (decisión del desarrollador, 2026-12-05):** un valor más largo que su columna (`LogLevel`, `Category`, `UserName`, `ApplicationName`) se recorta al tamaño declarado en lugar de perder toda la entrada. Es coherente con la regla «registrar no debe romper la aplicación» (`docs/sql-client-standards.md` §4).
- `SchemaName` y `TableName` se escriben siempre como identificadores entre corchetes con `]` duplicado. `OBJECT_ID` recibe el nombre calificado como **parámetro**, no como literal.
- La validación o creación de la tabla se recuerda **por destino**: cadena de conexión, esquema y tabla, compartido por todos los tipos de categoría del proceso. Un destino que falla no se marca como validado, así que el siguiente logger lo reintenta, como hoy.
- Mensaje de error de `EnsureDatabaseCreated` en español.
- Pruebas de integración **opcionales** contra SQL Server real en `KUtilitiesCore.LoggerTests` con `KUTILS_IT_SQL_CONNECTION` (`Inconclusive` sin ella). Es la decisión del desarrollador del 2026-12-05: sin API pública nueva ni `InternalsVisibleTo`.

**Compatibilidad (paquete NuGet `KUtilitiesCore.Logger`):** no cambia ninguna firma pública ni el esquema de la tabla. Cambia el comportamiento observable:

- `Timestamp` se guarda con precisión de `datetime2(7)`.
- Las entradas con `UserName` nulo o con un texto más largo que su columna ahora se registran (antes se perdían).
- Un esquema o una tabla con `]` o `'` funcionan (antes fallaban en silencio).
- Cada destino distinto crea su tabla.
- `SchemaName` y `TableName` se leen al construir el logger: cambiarlos después en `SqlLoggerOptions` ya no redirige las escrituras. La cadena de conexión, `ApplicationName` y `ResolveUser` se siguen leyendo en cada escritura.

No hay incompatibilidades para los consumidores que usaban nombres simples y no cambiaban las opciones después de crear el logger.

## Capabilities

### New Capabilities

- `sql-logger`: contrato del proveedor de logging a SQL Server: tipos de los valores escritos, nulos, recorte de textos largos, nombres de esquema y tabla seguros, y validación de la tabla por destino.

### Modified Capabilities

Ninguna (no hay specs vivas de `Logger`).

## Impact

| Proyecto | Efecto |
| :--- | :--- |
| `KUtilitiesCore.Logger` | `SqlLogger.cs` (`WriteLog`, `EnsureDatabaseCreated`) y un tipo interno nuevo para recordar los destinos validados |
| `KUtilitiesCore.LoggerTests` | Pruebas de integración opcionales nuevas y su ayudante de entorno |
| `Dal`, `DataAccess*` | Sin cambios: `Logger` no depende de ellos (`Dal` depende de `Logger`, no de `SqlLogger`) |
| `KUtilitiesCore`, `Encryption`, `Data*`, `MVVM*`, `GitHubUpdater`, UI | Sin cambios: no usan `SqlLogger` |

Sin paquetes nuevos (`Microsoft.Data.SqlClient` ya está referenciado). `netstandard2.0` se mantiene. Documentación: `docs/sql-client-standards.md` §1.5 y §9; wiki `docs/KUtilitiesCore.Logger.md`; `AGENTS.md` §6 y `docs/development_guide.md` §4 (la variable de integración pasa a usarse también en `LoggerTests`).

## Fuera de alcance

- Los parámetros de `Dal` y la cancelación de `DaoContextExt`: change `fix-dal-sql-parameters`.
- Escritura asíncrona o por lotes, y reintentos de escritura.
- Crear el esquema si no existe y validar formato o longitud de `SchemaName`/`TableName` (un nombre vacío sigue fallando en silencio, como hoy).
- Migrar o retirar la prueba `CreateLogger_And_LogMessage_ToSql` (`[Ignore]`, servidor fijo en `localhost`): sigue igual.
- `P-15` y los menores m4/m5/m7 de `fix-bulk-local-transaction`.
