# Verificación de pruebas unitarias y base de datos

Fecha: 2026-12-05. Rama: `fix/fix-dal-sql-parameters`.

## Línea base

- `dotnet build KUtilitiesCore.sln --no-incremental`: 0 warnings, 0 errores.
- `dotnet test --project KUtilitiesCore.DataAccessTests`: 59 pruebas, 48 correctas, 11 omitidas, 0 fallidas.

## Rojo y verde

| Clase | Rojo | Verde |
| :-- | :-- | :-- |
| `DaoParameterCollectionTests` | 17 de 28 fallan | 28 de 28 |
| `DaoContextExtTests` | 4 de 7 fallan (token en la ejecución y en la apertura) | 7 de 7 |
| `DaoParameterIntegrationTests` | No se ejecutó en rojo (se escribió después de la corrección) | 3 de 3 con base; 3 omitidas sin ella |

## Resultado final

| Comando | Resultado |
| :-- | :-- |
| `dotnet test --project KUtilitiesCore.DataAccessTests` sin variable | 97: 83 correctas, 14 omitidas |
| Igual, con `KUTILS_IT_SQL_CONNECTION` | 97: 97 correctas |
| `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` | 0 warnings, 0 errores |
| `dotnet test --solution KUtilitiesCore.sln` | 640: 621 correctas, 19 omitidas, 0 fallidas |

Base de integración: SQL Server local, `tempdb`, autenticación integrada.

Las pruebas existentes no se modificaron.

## Comprobaciones del proveedor (sonda fuera del repositorio)

Con Microsoft.Data.SqlClient 7.1.2 y SQL Server local:

- `SqlParameter.Size` devuelve la longitud del valor si no se fijó un tamaño, incluso tras asignar 0.
- Antes de la corrección, un texto de 600 caracteres sin tamaño llegaba completo; con `Size = 500` y valor asignado después, llegaban 500.
- Un `InputOutput` sin `Size` con valor `"abc"` devuelve 3 caracteres aunque el servidor asigne 20.
- `sp_set_session_context` acepta 4000 caracteres y falla con el error 15600 con 4001 (`Size = -1`).

## Qué no verifica la CI

Las 3 pruebas nuevas de integración quedan `Inconclusive` sin `KUTILS_IT_SQL_CONNECTION`.

## Tras la revisión adversarial

Las cifras anteriores son previas a la revisión. Después de corregir los hallazgos:

| Comando | Resultado |
| :-- | :-- |
| `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` | 0 warnings, 0 errores |
| `dotnet test --project KUtilitiesCore.DataAccessTests` con `KUTILS_IT_SQL_CONNECTION` | 103: 103 correctas |
| `dotnet test --solution KUtilitiesCore.sln` sin la variable | 646: 622 correctas, 24 omitidas, 0 fallidas |

- H2: al quitar `InputOutput` de la conversión de `null`, falla `Add_NullInputOutput_SendsDbNullWithMaxSize` (28 de 29); restaurado, 29 de 29.
- H5: 6 casos de integración (tres extensiones, conexión abierta y cerrada); en total 8 pruebas nuevas de integración quedan `Inconclusive` sin la variable.
- H1: el escenario «Cancelación durante la ejecución» no tiene prueba automatizada; lo midió la revisión con una sonda (`WAITFOR DELAY`). Corrección en `P-17`.
