# Revisión adversarial — fix-sqllogger-lost-entries

- **Fecha:** 2026-12-05
- **Alcance:** change `fix-sqllogger-lost-entries` (backlog `P-18` y `P-19`, `SqlLogger` en `KUtilities.Logger`), rama `fix/fix-sqllogger-lost-entries`.
- **Fuentes:** `proposal.md`, `design.md`, `specs/sql-logger/spec.md`, `tasks.md` y el reporte del paso N+1 de este change; `openspec/specs/sql-logger/spec.md`; diff del árbol de trabajo contra `4ea319d` (merge-base con `Dev-NET10`). No hay commit ni PR: se revisó el árbol de trabajo.
- **Modo:** solo lectura. No se corrigió código, pruebas ni documentación.

## Verificación propia

- `dotnet build KUtilities.Logger --no-incremental -c Release` y `dotnet build KUtilitiesCore.LoggerTests --no-incremental`: 0 warnings, 0 errores.
- `dotnet test --project KUtilitiesCore.LoggerTests` sin la variable: 43 pruebas; 12 correctas, 31 omitidas, 0 fallidas.
- Con `KUTILS_IT_SQL_CONNECTION` (solo en el proceso de prueba) contra el SQL Server local en `tempdb`: 43 pruebas; 42 correctas, 1 omitida (`[Ignore]` previo), 0 fallidas.
- Prueba manual con `sqlcmd` en `tempdb`: un error 208 lanzado desde un trigger del consumidor deja 0 filas, porque la transacción se revierte. La tabla de prueba `ArvTrg_Probe` se borró al terminar; no quedan objetos creados.
- `git status` tras la revisión: los mismos archivos modificados que al empezar; la revisión solo añade este informe.

## Alineación con la spec y las tareas

- **«Un fallo al resolver el usuario no pierde la entrada»:** el `try/catch` está en `GetSafeResolveduser` (`SqlLogger.cs:145-160`), llamado antes de conectar (`:75`). Lo cubren `Log_WhenResolveUserThrows_StoresEntryWithNullUser` y `Log_WhenResolveUserFailsOnce_ResolvesAgainForNextEntry`. El `Debug` registra solo el tipo de la excepción, como pide D1.
- **«Una escritura sobre una tabla desaparecida se recupera»:** los 9 escenarios tienen prueba y están en verde. Filtro `when (LogOptions.AutoCreateTable && IsMissingTable(ex))` (`SqlLogger.cs:84`), `Revalidate` bajo `ValidationLock` (`SqlLogTableRegistry.cs:48-61`) y un único reintento con los mismos valores (`SqlLogger.cs:90`). El orden de candados es siempre `ValidationLock` → `ValidatedTargets`: sin riesgo de interbloqueo.
- **Requisito MODIFIED «La tabla se valida una vez por destino»:** el encabezado coincide con la spec vigente (`openspec/specs/sql-logger/spec.md:69`); la sincronización al archivar no choca.
- **Mutantes de D4:** los seis previstos mueren según el reporte N+1, y el análisis lo confirma. Sobrevive «revalidar ante cualquier `SqlException`», ya declarado.
- **Tareas:** 19 de 19 marcadas. La 5.3 (`sql-client-standards.md` §2) tiene la aprobación anotada en `WORKLOG`. No se tocaron archivos protegidos (`ARCHITECTURE.md`, `*.csproj`, `global.json`, workflows).

## Hallazgos (por severidad)

| # | Severidad | Área | Hallazgo | Evidencia | Arreglo sugerido |
|---|---|---|---|---|---|
| 1 | Menor | código / concurrencia entre procesos | **Con varios procesos sobre la misma tabla, se puede perder una entrada.** `ValidationLock` solo serializa dentro del proceso. Si dos procesos (granja web, reciclado solapado de IIS) reciben el 208 a la vez, ambos ejecutan `IF OBJECT_ID(...) IS NULL CREATE TABLE`, que no es atómico entre sesiones; el perdedor recibe el error 2714, `Revalidate` lanza y su entrada se pierde (como mucho una por proceso perdedor y por borrado). Contradice el objetivo de design («ninguna entrada se pierde por una tabla borrada»); la spec solo tiene escenarios de un proceso. | `SqlLogger.cs:88-90`, `:185-211`; design D3 «Concurrencia» (solo hilos) | **Código:** reintentar el `INSERT` aunque `Revalidate` lance, o tratar el 2714 como éxito en `CreateTableIfMissing`. Como mínimo, **design/docs:** registrarlo en «Risks» y en la wiki. |
| 2 | Menor | código / estado degradado | **Si la tabla no se puede recrear, el registro del proceso se serializa.** Ocurre sin permiso `CREATE TABLE` (login de mínimo privilegio con `AutoCreateTable = true`, valor por omisión), sin el esquema o si el destino es vista o sinónimo. Cada escritura hace el `INSERT` (208), toma el candado **global** `ValidationLock` y hace otro viaje con el `CREATE` fallido; los hilos que registran en cualquier destino afectado, y los constructores de destinos aún no validados, esperan en fila. Antes del cambio cada escritura fallaba rápido y en paralelo. Design «Risks» solo menciona el esquema borrado; la wiki no menciona la serialización ni el permiso. | `SqlLoggerOptions.cs:29`; `SqlLogTableRegistry.cs:51`; design «Risks» punto 2 | **Docs:** en la wiki y en `<remarks>`, recomendar `AutoCreateTable = false` cuando el login no puede crear tablas y explicar la serialización. **Pregunta:** ¿se acepta así o se añade una espera mínima entre revalidaciones fallidas del mismo destino? |
| 3 | Menor | código / premisa de D2 | **El 208 no siempre viene de la tabla de registro.** La premisa de D2 («el `INSERT` solo nombra la tabla de registro») y el comentario de `SqlLogger.cs:86` («el INSERT no llegó a ejecutarse») fallan si un trigger del consumidor nombra un objeto inexistente. Comprobado: no duplica (la fila se revierte), pero cada escritura entra en revalidación y reintento sin ganar nada. | `SqlLogger.cs:84-90`, `:127-135`; `sqlcmd` (Msg 208 «Procedure ArvTrg_Probe_T», 0 filas) | **Código (opcional):** aceptar solo 208 sin procedimiento (`error.Number == 208 && string.IsNullOrEmpty(error.Procedure)`). Si no, **design:** corregir la premisa y el comentario. |
| 4 | Menor | pruebas / mutación | **El usuario de respaldo no tiene prueba.** El mutante `: Environment.UserName` → `: null` sobrevive; esa línea se reescribió en este change. También sobrevive «el `try` envuelve solo el delegado», no probable sin costura; se acepta. | `SqlLogger.cs:149-151`; `Environment.UserName` sin resultados en `KUtilitiesCore.LoggerTests` | **Pruebas:** añadir `Log_WithoutResolveUser_StoresEnvironmentUserName` (integración opcional). |
| 5 | Menor | pruebas / mutación | **Mutante casi equivalente en `Revalidate`.** Quitar `MarkValidated(key)` sobrevive: el siguiente constructor solo repite un `OBJECT_ID`. | `SqlLogTableRegistry.cs:59` | **Docs:** anotarlo como equivalente en el reporte N+1. |
| 6 | Menor | docs / notas de la versión | **La rotación de tablas choca con la recreación automática.** Si un DBA renombra la tabla y crea otra con su propio diseño, la aplicación puede recrearla antes con el esquema de la librería y el `CREATE` del DBA falla con 2714. El proposal solo menciona a quien borra la tabla para «apagar» el registro. | proposal «What Changes»; `docs/KUtilitiesCore.Logger.md` | **Docs:** advertir que quien rota la tabla use `AutoCreateTable = false` o cree la nueva antes de renombrar. |
| 7 | Menor | proceso | **Falta el cierre formal.** Sin commit, PR ni CI. La CI no tiene `KUTILS_IT_SQL_CONNECTION`: allí las pruebas nuevas quedan `Inconclusive` y la evidencia de `P-18`/`P-19` es solo local (reproducida en esta revisión). | `git status`; reporte N+1 «Qué no verifica la CI» | **Proceso:** commit semántico, PR contra `Dev-NET10` con CI en verde y la ejecución local con la variable en la descripción. |
| 8 | Pregunta | spec / docs | **Los mensajes de diagnóstico no existen en el paquete publicado.** `Debug.WriteLine` se elimina en `Release`, así que los dos mensajes nuevos y el requisito vigente «DEBERÁ escribirse en la salida de depuración» no tienen efecto en el paquete. Problema previo, ya registrado como `P-26` y en `PITFALLS`. **SUPUESTO:** se acepta como seguimiento. ¿Conviene que el texto del requisito lo diga? | `openspec/specs/sql-logger/spec.md:93`; `docs/PLAN.md` `P-26` | **Spec (opcional)** o seguimiento de `P-26`. |

## Veredicto

**APROBADO CON BRECHAS.** Sin bloqueantes ni mayores. Las dos correcciones cumplen la spec, son seguras entre hilos de un mismo proceso y no duplican entradas, también con un trigger del consumidor. Las brechas están fuera de los escenarios de la spec: concurrencia entre procesos, un estado degradado que serializa el registro, el respaldo de usuario sin prueba y documentación de notas de la versión.

## Próximos pasos recomendados (antes de archivar)

1. Decidir sobre la carrera 2714 entre procesos (hallazgo 1): corregir en código o registrar en design «Risks», wiki y backlog.
2. Documentar la serialización bajo `ValidationLock` y recomendar `AutoCreateTable = false` con logins de mínimo privilegio (hallazgo 2); decidir si se añade una espera mínima.
3. Corregir la premisa de D2 y el comentario de `SqlLogger.cs:86`, o filtrar por `SqlError.Procedure` (hallazgo 3).
4. Añadir la prueba del respaldo `Environment.UserName` y anotar el mutante equivalente de `MarkValidated` (hallazgos 4 y 5).
5. Añadir el caso de rotación de tablas a las notas de la versión y la wiki (hallazgo 6).
6. Commit `fix(KUtilitiesCore.Logger): ...`, PR contra `Dev-NET10`, CI en verde; después `openspec-archive-change` con su commit `docs(openspec)`.

**¿Archivar ahora?** Todavía no: faltan commit, PR y CI. Después, sí, siempre que los hallazgos 1 y 2 queden corregidos o registrados como riesgo o backlog aceptado.
