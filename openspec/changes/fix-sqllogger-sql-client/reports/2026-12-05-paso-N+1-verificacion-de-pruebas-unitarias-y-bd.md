# Paso N+1: verificación de pruebas unitarias y de base de datos

**Change:** `fix-sqllogger-sql-client` · **Fecha:** 2026-12-05 · **Rama:** `fix/fix-sqllogger-sql-client`

## Base usada

SQL Server 2019 Developer local, base `tempdb`, autenticación integrada (sin credenciales):

```powershell
$env:KUTILS_IT_SQL_CONNECTION = "Server=localhost;Database=tempdb;Integrated Security=true;TrustServerCertificate=true"
```

## Línea base

| Comando | Resultado |
| :--- | :--- |
| `dotnet build KUtilitiesCore.sln --no-incremental` | 0 warnings, 0 errores |
| `dotnet test --project KUtilitiesCore.LoggerTests` | 12: 11 correctas, 1 omitida |

## Rojo (antes de corregir)

Cada prueba se ejecutó en su propio proceso (`--filter`): juntas fallaban 12 porque el indicador estático por categoría impedía crear las tablas de las pruebas siguientes, que es el defecto de validación por destino.

- Fallan: precisión de `Timestamp` (3 de 3 ejecuciones), usuario nulo, `ApplicationName` largo, usuario largo, tabla con `]` y `'`, intento de inyección y misma categoría con otra tabla.
- Pasan (regresión): mensaje largo, excepción, sin excepción, nombres simples, otra categoría con el mismo destino, destino que falla y luego responde, sin creación automática y servidor inaccesible.

El criterio original de precisión («no es múltiplo exacto de 1 ms») pasaba con el código anterior. Con aprobación del desarrollador se cambió a «al menos un valor no redondeado a `datetime`».

## Verde (después de corregir)

| Comando | Resultado |
| :--- | :--- |
| `dotnet test --project KUtilitiesCore.LoggerTests` con la variable | 27: 26 correctas, 1 omitida (`[Ignore]` previo) |
| Igual, sin la variable | 27: 12 correctas, 15 omitidas, 0 fallidas |
| `dotnet build KUtilitiesCore.sln --no-incremental` (`Debug` y `Release`) | 0 warnings, 0 errores |
| `dotnet test --solution KUtilitiesCore.sln` sin la variable | 661: 623 correctas, 38 omitidas, 0 fallidas |

No se eliminó ni debilitó ninguna aserción de las pruebas existentes.

## Tablas y bases creadas

Cada prueba crea tablas `LogIt_<guid>` (o con `]` y `'`), la centinela `Sentinel<guid>` y una base `LogItDb_<guid>`, y las borra al terminar. Tras las ejecuciones, una consulta a `tempdb` y a `sys.databases` no devolvió restos.

## Qué no verifica la CI

La CI no define `KUTILS_IT_SQL_CONNECTION`: todas las pruebas de `SqlLoggerIntegrationTests` quedan `Inconclusive` salvo `Log_WithUnreachableServer_DoesNotThrow`. No hay prueba de concurrencia de `SqlLogTableRegistry`.

## Correcciones tras la revisión adversarial

La revisión (sesión aparte, Opus 5.5) rechazó el change por H1 y H2. Las cifras de esta sección sustituyen a las anteriores.

| Hallazgo | Mutante o estado previo | Prueba que falla |
| :--- | :--- | :--- |
| H1 | Clave del registro sin la cadena de conexión | `CreateLogger_SameCategoryAndTableOtherConnectionString_CreatesTable` |
| H2 | `TimestampScale = 3` | `Log_StoresTimestampWithFullPrecision` y `CreateLogger_CreatesColumnsWithDeclaredTypes` |
| H3 | `LogLevelSize = 20` | `CreateLogger_CreatesColumnsWithDeclaredTypes` |
| H3 | `EventId` siempre 0 | `Log_StoresEventId` |
| H7 | `Dispose` anterior | `Dispose_WhenDroppingTableFails_StillDropsDatabases` |

El rojo de H7 dejó una base `LogItDb_<guid>`, borrada a mano. H4, H5 y H6 se resolvieron en spec, `proposal.md`, `design.md`, XML docs y wiki; para H6 se documenta el candado global en lugar de cambiarlo.

| Comando | Resultado |
| :--- | :--- |
| `LoggerTests` con la variable | 31: 30 correctas, 1 omitida; sin restos en la base |
| Solución sin la variable | 665: 623 correctas, 42 omitidas, 0 fallidas |
| Compilación `Debug` y `Release` | 0 warnings, 0 errores |
