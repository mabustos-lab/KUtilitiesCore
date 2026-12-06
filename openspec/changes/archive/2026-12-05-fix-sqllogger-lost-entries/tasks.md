# Tasks: `fix-sqllogger-lost-entries`

## Encabezado

- **Change:** `fix-sqllogger-lost-entries` (backlog `P-18` y `P-19` de `docs/PLAN.md`; origen: revisión adversarial de `fix-sqllogger-sql-client`, archivado en `openspec/changes/archive/2026-12-05-fix-sqllogger-sql-client`).
- **Rama:** `fix/fix-sqllogger-lost-entries`, desde `Dev-NET10`.
- **Paquetes:** ninguno nuevo. Sin cambios de API pública ni de esquema; sí de comportamiento observable (entradas que ya no se pierden y tabla que se recrea).

## Visión general (SOLID)

- **Responsabilidad única:** `SqlLogger` decide cuándo recuperarse (error 208, un reintento); `SqlLogTableRegistry` solo recuerda y revalida destinos (design D3).
- **Abierto/cerrado:** el contrato público (`ISqlLoggerService<T>`, `SqlLoggerOptions`, `SqlLoggerServiceProvider`) no cambia.
- **DRY:** la creación de la tabla (`CreateTableIfMissing`) y el `INSERT` se reutilizan tal cual en la recuperación.

## Contexto de arquitectura

| Capa | Proyecto | Qué cambia |
| :-- | :-- | :-- |
| Abstracción | — | Nada |
| Implementación | `Logger` | `SqlLogger.cs`, `SqlLogTableRegistry.cs` y XML docs de `SqlLoggerOptions.ResolveUser` |
| Pruebas | `LoggerTests` | `SqlLoggerIntegrationEnvironment` (esquemas, borrado de tablas, tabla incompleta) y `SqlLoggerIntegrationTests` |
| UI | — | No se toca (sin checklist manual) |

## Modelo de errores

- Ninguna excepción sale de `WriteLog` ni de `EnsureDatabaseCreated`, como hoy.
- Fallo de `ResolveUser` (o de `Environment.UserName`): `UserName` `NULL` y `Debug` en español con el tipo de la excepción, sin su mensaje (design D1).
- `SqlException` con algún `SqlError.Number == 208` y `AutoCreateTable = true`: `Debug`, revalidación y un reintento (D2-D3). Cualquier otro error, o un fallo de la revalidación o del reintento: `Debug` (mensaje actual, sin cadena de conexión) y entrada perdida.

## Orden de implementación

0 (rama y línea base) → 1 (`P-18`: rojo, verde, XML docs) → 2 (`P-19`: entorno, rojo, verde, mutantes, XML docs) → 3 (pruebas existentes) → 4 (ejecución y reporte) → 5 (wiki, plan, bitácora y estándar).

## Dependencias

- SQL Server local con `KUTILS_IT_SQL_CONNECTION` (permiso para crear esquemas y bases; si falta, las pruebas que lo necesitan quedan `Inconclusive`, como en el change anterior).
- `docs/sql-client-standards.md` §2 se cambia solo con aprobación del desarrollador (tarea 5.3).

## 0. Configuración: crear la rama (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Crear `fix/fix-sqllogger-lost-entries` desde `Dev-NET10` y verificar con `git branch --show-current` (sin cambiar de rama en una carpeta compartida con otra sesión: `docs/PITFALLS.md`)
- [x] 0.2 Línea base: `dotnet build KUtilitiesCore.sln --no-incremental` (0 warnings) y `dotnet test --project KUtilitiesCore.LoggerTests` con y sin `KUTILS_IT_SQL_CONNECTION` (anotar correctas, omitidas y fallidas)

## 1. `P-18`: un fallo al resolver el usuario no pierde la entrada

- [x] 1.1 Pruebas que fallan primero en `SqlLoggerIntegrationTests`: `Log_WhenResolveUserThrows_StoresEntryWithNullUser` y `Log_WhenResolveUserFailsOnce_ResolvesAgainForNextEntry` (spec «Un fallo al resolver el usuario no pierde la entrada»). Verificar el **rojo** de ambas con la variable
- [x] 1.2 `WriteLog` calcula los valores de la entrada antes de conectar y `GetSafeResolveduser` captura cualquier excepción, devuelve `null` y escribe en `Debug` «No se pudo resolver el usuario del registro SQL ({tipo}); la entrada se guarda sin usuario.» (design D1). Verificar que 1.1 pasa y que el mutante «fallo recordado» la hace fallar
- [x] 1.3 XML docs en español: `<remarks>` de `SqlLogger<T>` y de `SqlLoggerOptions.ResolveUser` (se llama una vez por entrada; si lanza, el usuario queda `NULL`). Verificar `dotnet build KUtilities.Logger --no-incremental` con 0 warnings

## 2. `P-19`: una escritura sobre una tabla desaparecida se recupera

- [x] 2.1 `SqlLoggerIntegrationEnvironment` (design D4): `DropTable(schema, table)`, `CreateSchema(name)` con borrado en `Dispose` (tablas, luego esquemas, luego bases; se intentan todos) y creación de una tabla de registro sin `ApplicationName`. Verificar con una prueba de limpieza que no quedan esquemas ni tablas tras `Dispose`
- [x] 2.2 Pruebas que fallan primero, una por escenario de la spec: tabla borrada después de validarla, otro logger del mismo destino tras la recuperación, destino no disponible al crear el logger, 20 hilos con `Barrier` y dos categorías, tabla que no se puede recrear, recuperación fallida no recordada, `AutoCreateTable = false` con tabla borrada, otro error de escritura (columna ausente) y usuario resuelto una vez por entrada. Verificar el **rojo** de las que dependen de la recuperación y anotar las que ya pasan (regresión: `AutoCreateTable = false` y otro error)
- [x] 2.3 `SqlLogTableRegistry.Revalidate` interno: bajo `ValidationLock` quita la clave, valida sin doble comprobación y la vuelve a agregar solo si termina bien (D3). XML doc en español
- [x] 2.4 `WriteLog`: método privado que detecta el 208 por `SqlError.Number`, `InsertEntry` reutilizable y, con `AutoCreateTable`, `Debug` «La tabla del registro SQL no existe; se vuelve a crear.», `Revalidate` y un único reintento con los mismos valores (D2-D3). Verificar que 2.2 pasa completa
- [x] 2.5 Mutantes de la tabla de design D4 (sin reintento, resolver de nuevo en el reintento, `Revalidate` sin quitar la clave, revalidar con `AutoCreateTable = false`): cada uno hace fallar su prueba. Anotar en el reporte el mutante que no se detecta (revalidar ante cualquier `SqlException`)
- [x] 2.6 XML docs en español: `<remarks>` de `SqlLogger<T>` y de `EnsureDatabaseCreated` (recreación y un reintento solo ante el error 208 con `AutoCreateTable`; coste solo en esa ruta). Verificar `dotnet build KUtilities.Logger --no-incremental` con 0 warnings

## 3. Revisar y actualizar las pruebas unitarias existentes (OBLIGATORIO)

- [x] 3.1 Revisar `SqlLoggerTests` y las pruebas de `SqlLoggerIntegrationTests` del change anterior (en especial `Log_WithNullUser_StoresNull`, `CreateLogger_AfterFailedValidation_ValidatesAgain`, `CreateLogger_WithoutAutoCreateTable_DoesNotCreateTable` y `Log_WithUnreachableServer_DoesNotThrow`): ninguna aserción se elimina ni se debilita y siguen en verde

## 4. Ejecutar las pruebas (OBLIGATORIO)

- [x] 4.1 `dotnet test --project KUtilitiesCore.LoggerTests` con `KUTILS_IT_SQL_CONNECTION` (todas las nuevas en verde) y sin ella (`Inconclusive` salvo las que no usan la variable; 0 fallidas)
- [x] 4.2 `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` (0 errores, 0 warnings) y `dotnet test --solution KUtilitiesCore.sln` sin regresiones respecto de 0.2
- [x] 4.3 Comprobar en la base de pruebas que no quedan tablas `LogIt_*`, esquemas ni bases `LogItDb_*` creados por las pruebas; restaurar y documentar si quedara alguno
- [x] 4.4 Reporte `openspec/changes/fix-sqllogger-lost-entries/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias-y-bd.md`: comandos, rojo y verde, mutantes (incluido el no detectado), base usada (sin credenciales), objetos creados y borrados, y qué no verifica la CI. Marcar el paso solo con el reporte creado

## 5. Documentación (OBLIGATORIO)

- [x] 5.1 Wiki `docs/KUtilitiesCore.Logger.md`, «Comportamiento de `SqlLogger`»: usuario `NULL` si la resolución falla; recreación y un reintento ante una tabla desaparecida con `AutoCreateTable` (y cómo evitarlo con `false`); los demás errores siguen perdiendo la entrada
- [x] 5.2 `docs/PLAN.md`: `P-18` y `P-19` hechos; proponer al desarrollador una entrada nueva del backlog para los mensajes de `Debug` que no existen en `Release` (hallazgo de `proposal.md`). Entrada en `docs/WORKLOG.md`; `docs/PITFALLS.md` si aparece una trampa nueva
- [x] 5.3 Si el desarrollador lo aprueba: `docs/sql-client-standards.md` §2, frase de `SqlLogger` («valida su tabla una vez por destino ... un fallo no se recuerda») ampliada con «y otra vez cuando una escritura informa que la tabla no existe (error 208), con un reintento». `docs/adr/ARCHITECTURE.md` no se toca (no tiene contrato de `SqlLogger`)

## 6. Correcciones tras la revisión adversarial (hallazgos 1 a 4; decisión del desarrollador: corregir 1 y 4)

- [x] 6.1 Hallazgo 1: prueba en rojo `Log_WhenAnotherSessionRecreatesTableFirst_StoresEntry` y `CreateTableIfMissing` tolera un `CREATE` fallido si la tabla existe (design D3, «Entre procesos»). Spec delta, `proposal.md`, XML docs y wiki. Verificar los mutantes
- [x] 6.2 Hallazgo 4: `Log_WithoutResolveUser_StoresEnvironmentUserName`; verificar que falla sin el respaldo y restaurar el código
- [x] 6.3 Hallazgo 2 como riesgo en el backlog de `docs/PLAN.md` (`P-27`), hallazgo 3 en design D2 y hallazgo 6 como nota de la versión en `docs/PLAN.md`
- [x] 6.4 Repetir la verificación (`Debug` y `Release` con 0 warnings, solución en verde, `openspec validate --strict`) y actualizar el reporte y `docs/WORKLOG.md`

## Workflow follow-up

- Commit `fix(KUtilitiesCore.Logger): no perder entradas por usuario o tabla del registro sql` y PR contra `Dev-NET10`, con el cambio de comportamiento (tabla que se recrea) en la descripción y en las notas de la versión.
- `adversarial-review` en otra sesión antes de archivar.
- Archivar con `openspec-archive-change` y commit `docs(openspec): archivar cambio fix-sqllogger-lost-entries y sincronizar specs`.
