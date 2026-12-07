# Verificación de pruebas unitarias

Fecha: 2026-12-06. Rama: `fix/fix-dal-strict-mapping`. Sin verificación de base de datos (el change no lo pide).

## Comandos

```powershell
dotnet test --project KUtilitiesCore.DataAccessTests --filter "FullyQualifiedName~DataReaderConverterTests"
dotnet build KUtilitiesCore.sln --no-incremental
dotnet build KUtilitiesCore.sln -c Release --no-incremental
dotnet test --solution KUtilitiesCore.sln
```

## Rojo y verde (`DataReaderConverterTests`)

| Paso | Rojo | Verde |
| :-- | :-- | :-- |
| Mapeo estricto y atributos (tareas 1.x) | 2 de 9 fallan: no se lanza con la propiedad requerida sin columna; la propiedad ignorada se asignaba («Bob» en lugar de «unchanged») | 9 de 9 |
| Resolución de columnas (tarea 3.1) | 3 de 12 fallan: `InvalidOperationException` por `Id, Name` (minúsculas), `Id, UserName` (snake_case) y `UsrName` (prefijo) | 12 de 12 |

## Resultado final

| Comando | Resultado |
| :-- | :-- |
| `dotnet build` en `Debug` y `Release` con `--no-incremental` | 0 warnings, 0 errores |
| `dotnet test --solution KUtilitiesCore.sln` | 715: 648 correctas, 67 omitidas, 0 fallidas |

Antes de la segunda corrección la solución daba 712 (645 correctas, 67 omitidas). Las pruebas existentes no se modificaron.

## Qué no se verificó

- Las 67 omitidas necesitan SQL Server (`KUTILS_IT_SQL_CONNECTION` o la base local de `DaoContextTests`), Windows o un token de GitHub. Entre ellas `DaoContextTests.ExecuteReader_WithResult_Test`, que usa mapeo estricto: contra una base real puede empezar a fallar si `ActiveTypeModel` tiene propiedades sin columna.
- No se ejecutó contra PostgreSQL; el comportamiento con columnas en minúsculas se cubre con el lector simulado.
