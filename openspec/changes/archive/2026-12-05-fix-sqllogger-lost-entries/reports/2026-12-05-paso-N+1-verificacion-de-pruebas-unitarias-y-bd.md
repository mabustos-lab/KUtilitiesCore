# Paso N+1: verificación de pruebas unitarias y de base de datos

**Change:** `fix-sqllogger-lost-entries` · **Fecha:** 2026-12-05 · **Rama:** `fix/fix-sqllogger-lost-entries` · **Agente:** Claude Code (Sonnet 5.5)

## Base usada

SQL Server 2019 Developer local (15.0.2210.4), base `tempdb`, autenticación integrada (sin credenciales). La variable se definió solo en los procesos de prueba; no está en el entorno del usuario ni del equipo:

```powershell
$env:KUTILS_IT_SQL_CONNECTION = "Server=localhost;Database=tempdb;Integrated Security=true;TrustServerCertificate=true"
```

## Comandos ejecutados

```powershell
dotnet build KUtilitiesCore.sln --no-incremental -c Debug
dotnet build KUtilitiesCore.sln --no-incremental -c Release
dotnet test --project KUtilitiesCore.LoggerTests
dotnet test --solution KUtilitiesCore.sln
openspec validate fix-sqllogger-lost-entries --strict
```

## Línea base (antes de cambiar código)

| Comando | Resultado |
| :--- | :--- |
| `dotnet build KUtilitiesCore.sln --no-incremental` | 0 warnings, 0 errores |
| `LoggerTests` sin la variable | 31: 12 correctas, 19 omitidas, 0 fallidas |
| `LoggerTests` con la variable | 31: 30 correctas, 1 omitida (`[Ignore]` previo) |
| Solución con la variable | 694: 689 correctas, 5 omitidas, 0 fallidas |

## Rojo

- `P-18`: 33 pruebas, 2 fallidas: `Log_WhenResolveUserThrows_StoresEntryWithNullUser` y `Log_WhenResolveUserFailsOnce_ResolvesAgainForNextEntry`.
- `P-19`: 43 pruebas, 7 fallidas: `Log_AfterTableIsDropped_RecreatesItAndStoresEntry`, `Log_AfterRecovery_OtherCategoryWritesToRecreatedTable`, `Log_WhenDestinationWasUnavailableAtCreation_CreatesTableAndStoresEntry`, `Log_FromManyThreadsAfterTableIsDropped_StoresEveryEntryOnce`, `Log_WhenSchemaIsDropped_LosesEntryAndRecoversAfterSchemaReturns`, `CreateLogger_AfterFailedRecovery_ValidatesAgain` y `Log_AfterTableIsDropped_ResolvesUserOnce`.
- Ya pasaban antes de implementar (regresión): `Log_WithoutAutoCreateTable_AfterTableIsDropped_DoesNotRecreateIt` y `Log_WithOtherWriteError_DoesNotModifyTable`.
- `Dispose_DropsCreatedSchemasAndTables` cubre el entorno de pruebas, no el código de producción.

## Verde

| Comando | Resultado |
| :--- | :--- |
| `LoggerTests` con la variable | 43: 42 correctas, 1 omitida (`[Ignore]` previo), 0 fallidas |
| `LoggerTests` sin la variable | 43: 12 correctas, 31 omitidas, 0 fallidas |
| Solución con la variable | 706: 701 correctas, 5 omitidas, 0 fallidas (52 s) |
| Compilación `Debug` y `Release` | 0 warnings, 0 errores |
| `openspec validate --strict` | Válido |
| Prueba de 20 hilos repetida 10 veces | 10 correctas |

No se eliminó ni debilitó ninguna aserción de las pruebas existentes: en la diferencia de las pruebas solo cambian un comentario y la firma de `CreateOptions` (parámetro opcional de esquema).

## Mutantes (design D4)

| Mutante | Prueba que falla |
| :--- | :--- |
| Sin reintento tras recrear | 6, entre ellas `Log_AfterTableIsDropped_RecreatesItAndStoresEntry` |
| Sin `try/catch` al resolver el usuario | Las dos de `P-18` (es el rojo) |
| Fallo de resolución recordado | `Log_WhenResolveUserFailsOnce_ResolvesAgainForNextEntry` |
| Resolver el usuario de nuevo en el reintento | `Log_AfterTableIsDropped_ResolvesUserOnce` |
| `Revalidate` sin quitar la clave | `CreateLogger_AfterFailedRecovery_ValidatesAgain` |
| Revalidar con `AutoCreateTable = false` | `Log_WithoutAutoCreateTable_AfterTableIsDropped_DoesNotRecreateIt` |
| Revalidar ante cualquier `SqlException` | **No detectado** (previsto en D4): con otro error la tabla existe, la validación no cambia nada y el reintento vuelve a fallar; solo cambia el coste. Queda cubierto por revisión de código |

## Estado de la base de datos

| Objetos | Antes | Después |
| :--- | :--- | :--- |
| Tablas de prueba (`LogIt_*` y variantes) en `tempdb` | 0 | 0 |
| Esquemas `LogItSch_*` | 0 | 0 |
| Bases `LogItDb_*` | 0 | 0 |
| `tempdb.dbo.ApplicationLogs` | No existe | No existe |

Las pruebas crean y borran sus tablas, esquemas y bases. No hizo falta restaurar nada.

## Qué no verifica la CI

La CI no define `KUTILS_IT_SQL_CONNECTION`: todas las pruebas nuevas quedan `Inconclusive`, así que allí no se verifica ni `P-18` ni `P-19`. Tampoco hay pruebas de los textos escritos en `Debug`.

## Resultado

- Estado del paso N+1: **APROBADO**.
- Problemas de bloqueo: ninguno.

## Correcciones tras la revisión adversarial

Informe: `2026-12-05-revision-adversarial.md`. El desarrollador decidió corregir los hallazgos 1 y 4. **Las cifras de esta sección sustituyen a las anteriores.**

### Hallazgo 1: carrera entre procesos

- Reproducción previa, fuera de la suite: dos sesiones de `sqlcmd` ejecutando a la vez `IF OBJECT_ID ... CREATE TABLE`; la perdedora recibió 2714 en 36 de 40 intentos y la tabla existía después. Tablas `dbo.ArvRace*` borradas.
- Sondeo de bloqueos (tablas y esquema `ArvS` desechables, borrados): ningún bloqueo detiene el `CREATE` sin detener también `OBJECT_ID`, así que la carrera no se puede forzar desde fuera. La prueba la simula con un trigger DDL en una base `LogItDb_*`.
- Rojo: `Log_WhenAnotherSessionRecreatesTableFirst_StoresEntry` (la tabla existía y la entrada se perdió).
- Verde tras tolerar el `CREATE` fallido cuando la tabla existe.
- Mutante «tolerarlo sin comprobar la tabla»: falla `CreateLogger_AfterFailedRecovery_ValidatesAgain`.

### Hallazgo 4: usuario de respaldo

`Log_WithoutResolveUser_StoresEnvironmentUserName` pasa con el código actual y falla con el mutante `: Environment.UserName` → `: null`. Código restaurado.

### Verificación final

| Comando | Resultado |
| :--- | :--- |
| Compilación `Debug` y `Release` con `--no-incremental` | 0 warnings, 0 errores |
| `LoggerTests` con la variable | 45: 44 correctas, 1 omitida, 0 fallidas |
| `LoggerTests` sin la variable | 45: 12 correctas, 33 omitidas, 0 fallidas |
| Solución con la variable | 708: 703 correctas, 5 omitidas, 0 fallidas |
| Pruebas de carrera y de 20 hilos repetidas 10 veces | 20 de 20 correctas |
| `openspec validate --strict` | Válido |
| Restos en la base (tablas, esquemas y bases de prueba) | 0 antes y 0 después |

### Sin cambios de código

- Hallazgo 2: riesgo en el backlog (`P-27`). Hallazgo 3: anotado en design D2 (el comentario de `SqlLogger.cs` sobre el 208 «al compilar» no contempla el caso del trigger).
- Hallazgo 5: quitar `MarkValidated` en `Revalidate` es un mutante casi equivalente (solo repite un `OBJECT_ID`); no lo detecta ninguna prueba.
- Hallazgo 6: nota de la versión registrada en `docs/PLAN.md`.
