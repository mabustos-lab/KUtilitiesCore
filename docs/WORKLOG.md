# WORKLOG.md — Bitácora de trabajo

> **Uso (agente):** agrega una entrada al cerrar cada sesión de trabajo (la más reciente arriba); registra también lo que **no** se pudo ejecutar o verificar y su motivo.
> **Formato de entrada:** `## AAAA-MM-DD — título` con Rama, Cambios, Pruebas ejecutadas / no ejecutadas, Documentación actualizada y Pendientes.

## 2026-12-24 — Publicación de la `3.0.2`

- **Rama:** `feature/release-3.0.2`, desde `Dev-NET10`; PR contra `Dev-NET10`.
- **Cambios:** a petición del desarrollador, PR 152 de `Dev-NET10` a `master` fusionado (`1f23887`), etiqueta `v3.0.2` publicada, notas en `docs/release-notes-3.0.2.md` y release de GitHub `v3.0.2`. `NuGet.yml` en verde: 14 paquetes `3.0.2` subidos (pendientes de indexación al comprobarlo).
- **Pruebas:** antes del PR 152, 825 pruebas, 758 correctas, 67 omitidas; 0 warnings en `Debug` y `Release`; sin paquetes vulnerables. CI de `master` en verde.
- **Documentación:** notas de la versión, `PLAN.md`, `MEMORY.md`.
- **Pendiente:** confirmar la indexación en nuget.org.

## 2026-12-25 — Actualización de paquetes NuGet

- **Rama:** `mabg/determined-johnson-pb7tda`, desde `master`, con `Dev-NET10` fusionada antes del PR.
- **Cambios:** corregidas las vulnerabilidades altas de `System.Text.Json` 11.0.0 (transitiva; `GHSA-jhxf-6qff-p2jg`, `GHSA-mr7c-36pq-2g89`) al subir los paquetes de .NET a 11.0.1. Actualizados además EF Core y `WebUtilities` a 10.0.16, `Microsoft.NET.Test.Sdk` 18.13.0 y `xunit.v3` 4.0.4.
- **Sin actualizar:** EF Core y `WebUtilities` 11.0.1 solo admiten `net11.0`. `Microsoft.Data.SqlClient` 8.0.0 se probó y se revirtió: trae `Microsoft.Bcl.Cryptography` 10.0.15 (vulnerable), `KUtilitiesCore.Dal` deja de compilar (`using Microsoft.IdentityModel.Abstractions`) y cambia valores por omisión de conexión.
- **Verificación:** con el SDK 10.0.401 de `global.json`, en un clon temporal: 0 warnings en `Debug` y `Release`, sin paquetes vulnerables. 643 pruebas, 51 fallos en `DataAccessTests`, el mismo número que sin los cambios, en Linux.
- **No ejecutado:** `Data.WinTests` y `Data.WPFTests` (requieren Windows).
- **Pendiente:** decidir la migración a `Microsoft.Data.SqlClient` 8.

## 2026-12-08 — Pendientes de mantenimiento tras la `3.0.1`

- **Rama:** `Dev-NET10`, a petición del desarrollador y sin publicar versiones ni etiquetas.
- **Cambios:** fusionada la historia de `master` en `Dev-NET10` (sin cambios de archivos); casillas de notas de versión marcadas en `PLAN.md`; creados los releases de GitHub `v3.0.0` y `v3.0.1` con sus notas, sobre las etiquetas existentes (`NuGet.yml` no se volvió a ejecutar).
- **No ejecutado:** compilación ni pruebas (solo cambia documentación); marcar la `3.0.0` como obsoleta en nuget.org; comprobación visual en WinForms a 125-150 %.
- **Pendiente:** lo anterior y la actualización de `IA-Harness` (desarrollador).

## 2026-12-06 — `fix-dal-strict-mapping`: mapeo estricto y resolución de columnas de `WithResult<T>()`

- **Rama:** `fix/fix-dal-strict-mapping`, desde `Dev-NET10`; commits `3e5ef83` y `4fb4258` (fix) y commit de archivo; PR contra `Dev-NET10`.
- **Cambios:** `ReaderResultSet` valida el mapeo estricto sobre todas las propiedades, respeta `OptionalMappingAttribute` e `IgnoreMappingAttribute` y usa `ColumnNameResolver` (extraído de `Translator<T>`) para resolver columnas sin distinguir mayúsculas, con prefijos y en snake_case. Origen: el estándar de API del IA-Harness documentaba el fallo con PostgreSQL 15.
- **Pruebas:** 7 nuevas en `DataReaderConverterTests`, con rojo comprobado antes de cada corrección. Solución 715 (648 correctas, 67 omitidas); 0 warnings en `Debug` y `Release`; `openspec validate --strict` válido. Reporte en `reports/` del change.
- **No ejecutado:** pruebas contra SQL Server o PostgreSQL reales; `adversarial-review` (el desarrollador pidió cerrar y abrir el PR).
- **Documentación:** wiki de `Dal`, `ARCHITECTURE.md` §4.1 (aprobado por el desarrollador), `PITFALLS.md`, `PLAN.md`.
- **Pendiente:** revisión y fusión del PR; notas de la versión; documentos del IA-Harness al publicar.

## 2026-12-05 — Fusión del PR 144 (`fix-sqllogger-lost-entries`)

- **Rama:** `fix/fix-sqllogger-lost-entries`, fusionada en `Dev-NET10` (`ddf5632`) a petición del desarrollador y eliminada en local y remoto.
- **Verificación:** check `test` de GitHub en verde antes de fusionar (no ejecuta las pruebas de integración).
- **No ejecutado:** compilación ni pruebas locales sobre el commit de fusión.
- **Documentación:** `docs/PLAN.md` y `docs/WORKLOG.md`.
- **Pendiente:** notas de la versión (tabla recreada con `AutoCreateTable = true` y rotación de tablas), `P-26` y `P-27`.

## 2026-12-05 — Commit, archivo y PR de `fix-sqllogger-lost-entries`

- **Rama:** `fix/fix-sqllogger-lost-entries`; commit del fix `3157beb` y commit de archivo, a petición del desarrollador.
- **Cambios:** change archivado en `openspec/changes/archive/2026-12-05-fix-sqllogger-lost-entries` y spec `sql-logger` sincronizada (`openspec validate --specs`: 18 de 18).
- **No ejecutado:** compilación ni pruebas nuevas; desde la última verificación solo cambian documentación y specs.
- **Pendiente:** CI del PR, revisión y fusión por el desarrollador, y notas de la versión.

## 2026-12-05 — Correcciones de la revisión adversarial de `fix-sqllogger-lost-entries`

- **Cambios:** `CreateTableIfMissing` da por creada la tabla si el `CREATE` falla y la tabla existe (carrera entre procesos, hallazgo 1); prueba del usuario de respaldo (hallazgo 4). Spec delta, design, proposal, tasks, wiki, `PITFALLS.md` y backlog `P-27` (hallazgo 2).
- **Pruebas:** con SQL Server local, `LoggerTests` 45 (44 correctas, 1 omitida) y solución 708 (703 correctas, 5 omitidas); sin la variable, `LoggerTests` 12 correctas y 33 omitidas. `Debug` y `Release` sin warnings; `openspec validate --strict` válido.
- **No verificado:** la CI no ejecuta las pruebas de integración; la carrera real entre dos procesos de la aplicación se simula con un trigger DDL. La solución completa no se corrió sin la variable.
- **Pendiente:** revisión del desarrollador, commit, PR y archivo.

## 2026-12-05 — Implementación de `fix-sqllogger-lost-entries` (`P-18` y `P-19`)

- **Rama:** `fix/fix-sqllogger-lost-entries`, desde `Dev-NET10`; sin commit, a la espera de la revisión del desarrollador.
- **Cambios:** `SqlLogger` guarda la entrada sin usuario si falla su resolución y, con `AutoCreateTable`, recrea la tabla ante el error 208 y reintenta una vez (`SqlLogTableRegistry.Revalidate`). XML docs, wiki y pruebas de integración opcionales.
- **Pruebas:** con SQL Server 2019 local, `LoggerTests` 43 (42 correctas, 1 omitida) y solución 706 (701 correctas, 5 omitidas); sin la variable, `LoggerTests` 12 correctas y 31 omitidas. `Debug` y `Release` sin warnings; `openspec validate --strict` válido. Reporte en `reports/` del change.
- **No verificado:** la CI no ejecuta las pruebas de integración; la solución completa no se corrió sin la variable. El mutante «revalidar ante cualquier `SqlException`» no se detecta.
- **Documentación:** wiki de `Logger`, `PLAN.md` (backlog `P-26` propuesto), `MEMORY.md` y `PITFALLS.md`.
- **Tarea 5.3:** el desarrollador aprobó la frase de `docs/sql-client-standards.md` §2 y quedó aplicada; 19 de 19 tareas.
- **Pendiente:** commit, PR, `adversarial-review` y archivo.

## 2026-12-05 — Fusión del PR 143 (`fix-dal-async-cancellation`)

- **Rama:** `fix/fix-dal-async-cancellation`, fusionada en `Dev-NET10` (`c8781f3`) a petición del desarrollador y eliminada en local y remoto.
- **Verificación:** check `test` de GitHub en verde sobre `c597149` antes de fusionar.
- **No ejecutado:** compilación ni pruebas locales sobre el commit de fusión.
- **Documentación:** `docs/PLAN.md` y `docs/WORKLOG.md`, sin commit.
- **Pendiente:** `P-25`, `Q-13`, `Q-14` y la línea de «Cambios incompatibles» en las notas de la versión.

## 2026-12-05 — Pruebas de `P-24` (cancelación en `Dal`)

- **Origen:** el desarrollador pidió añadir las pruebas que señaló la revisión adversarial; el change ya estaba archivado y solo cambian pruebas.
- **Cambios:** criterio de error del servidor comprobado sin SQL Server (conexión rechazada), tiempo de espera `-2` y lote `PRINT` + `THROW` (integración), registro `Debug` en los cuatro métodos y `GetPublishedServerNameAsync`.
- **Pruebas:** solución con SQL Server local 694, 689 correctas y 5 omitidas, `Debug` y `Release` sin warnings; `DataAccessTests` sin la variable 132, 102 correctas y 30 omitidas. Cada mutante de la revisión (hallazgos 1 a 3) hace fallar alguna prueba.
- **No verificado:** la CI de GitHub con estas pruebas; sigue sin ejecutar las de integración.

## 2026-12-05 — Revisión adversarial y archivo de `fix-dal-async-cancellation`

- **Rama:** `fix/fix-dal-async-cancellation` (PR 143 contra `Dev-NET10`, sin fusionar).
- **Revisión:** en sesión aparte con `adversarial-review`; veredicto aprobado con brechas, sin bloqueantes ni mayores. Hallazgos menores: huecos de pruebas (`P-24`), `ConfigureAwait(false)` en `ExecuteReaderAsync` (`P-25`, previo), notas de la versión para implementadores externos de `ISqlExecutorContext`/`IDaoContext`, y `PITFALLS.md` y `PLAN.md` imprecisos (corregidos). Preguntas `Q-13` (dependencia de la versión de SqlClient) y `Q-14` (§4.7 de `ARCHITECTURE.md` sin ADR). El desarrollador decidió archivar y dejarlos como seguimiento.
- **Cambios:** change archivado en `openspec/changes/archive/2026-12-05-fix-dal-async-cancellation/`; spec nueva `dal-async-cancellation` y requisito «El token de cancelación llega a la ejecución» de `dal-context-extensions` sincronizado.
- **Verificación:** `dotnet build KUtilitiesCore.sln --no-incremental -c Release` sin warnings; `openspec validate --specs` 18 de 18; con SQL Server local, `dotnet test --project KUtilitiesCore.DataAccessTests --filter "FullyQualifiedName~Cancellation"` 22 de 22.
- **No verificado:** la suite completa no se volvió a ejecutar al archivar (solo cambian specs y documentación).
- **Pendiente:** fusión del PR 143; `P-24`, `P-25`, `Q-13`, `Q-14`.

## 2026-12-05 — Implementación de `fix-dal-async-cancellation`

- **Rama:** `fix/fix-dal-async-cancellation`, con PR contra `Dev-NET10`.
- **Cambios:** los métodos asíncronos de `DaoContext` lanzan `OperationCanceledException` al cancelar durante la ejecución, sin ocultar errores del servidor (`P-17`); XML docs y pruebas.
- **Pruebas:** con SQL Server local, `DataAccessTests` 125 de 125 y solución 687, 682 correctas y 5 omitidas, en `Debug` y `Release` sin warnings; sin la variable, `DataAccessTests` 97 correctas y 28 omitidas.
- **No verificado:** la CI no tiene `KUTILS_IT_SQL_CONNECTION`; `XACT_ABORT ON` y cancelación durante la lectura de filas.
- **Documentación:** wiki de `Dal`, `PITFALLS.md`, `PLAN.md` (`P-20` a `P-23`).
- **Pendiente:** revisión adversarial en otra sesión, fusión y archivo. El desarrollador aprobó los cambios de `sql-client-standards.md` (§4 y §9) y `ARCHITECTURE.md` §4.7.

## 2026-12-05 — Archivo y fusión de `fix-sqllogger-sql-client`

- **Cambios:** PR 141 fusionado en `Dev-NET10` (`35b88b0`); change archivado en `openspec/changes/archive/2026-12-05-fix-sqllogger-sql-client/`; spec nueva `sql-logger`. Cierra `P-16`.
- **Verificación:** check de CI del PR correcto; `openspec validate --specs`: 17 de 17. No se compiló ni se ejecutaron pruebas al archivar (solo cambian specs y documentación).
- **No verificado:** la revisión adversarial no se repitió tras corregir H1 a H7.
- **Pendiente:** `P-17`, `P-18`, `P-19`, y las notas de la versión (recorte de textos largos y nombres fijos al construir el logger; descripción del PR 141).

## 2026-12-05 — Hallazgos de la revisión adversarial de `fix-sqllogger-sql-client`

- **Origen:** revisión en sesión aparte; veredicto rechazado por H1 y H2 (huecos de pruebas y spec).
- **Cambios:** pruebas de otra cadena de conexión, precisión bajo 1 ms, `EventId`, columnas creadas y limpieza del entorno (H1-H3, H7); documentación de H4-H6. En `Logger` solo cambian XML docs.
- **Verificación:** cada prueba nueva falla con su mutante; `LoggerTests` con SQL Server local 30 correctas y 1 omitida; solución 665, 623 correctas, 42 omitidas; `Debug` y `Release` sin warnings.
- **Seguimiento:** dos comportamientos previos apuntados en `PLAN.md` (`P-18`, `P-19`).
- **Pendiente:** PR y archivo.

## 2026-12-05 — Implementación de `fix-sqllogger-sql-client`

- **Rama:** `fix/fix-sqllogger-sql-client` (sin push).
- **Cambios:** `SqlLogger` escribe con parámetros tipados (recorta textos largos, envía `NULL`), delimita esquema y tabla, y valida la tabla una vez por destino (`SqlLogTableRegistry`); pruebas de integración opcionales en `LoggerTests`. Con aprobación del desarrollador se corrigió el criterio del escenario de precisión de `Timestamp`, que pasaba con el código anterior.
- **Pruebas:** `LoggerTests` con SQL Server local, 26 correctas y 1 omitida; sin la variable, 12 correctas y 15 omitidas; solución 661, 623 correctas, 38 omitidas, 0 fallidas; `Debug` y `Release` sin warnings.
- **No verificado:** la CI no tiene `KUTILS_IT_SQL_CONNECTION`; no hay prueba de concurrencia del registro de destinos.
- **Documentación:** `sql-client-standards.md`, wiki de `Logger`, `AGENTS.md` §6, `development_guide.md` §4, `PLAN.md`.
- **Pendiente:** PR contra `Dev-NET10`, revisión adversarial en otra sesión y archivo.

## 2026-12-05 — Archivo y fusión de `fix-dal-sql-parameters`

- **Cambios:** change archivado en `openspec/changes/archive/2026-12-05-fix-dal-sql-parameters/`; specs nuevas `dal-parameters` y `dal-context-extensions`; PR 140 fusionado en `Dev-NET10` (`d56211c`); rama `fix/fix-dal-sql-parameters` eliminada en local y remoto.
- **Verificación:** `openspec validate --specs`: 16 de 16; solución 646 pruebas, 622 correctas, 24 omitidas, 0 fallidas; check de CI del PR correcto.
- **Nota:** estas anotaciones no entraron en el commit de archivo (la edición no se aplicó) y se registran después de la fusión.
- **Pendiente:** `fix-sqllogger-sql-client`, `P-17`, y la sección de cambios incompatibles en las notas de la versión (descripción del PR 140).

## 2026-12-05 — Segunda revisión adversarial de `fix-dal-sql-parameters`

- **Veredicto:** aprobado con brechas; tres hallazgos menores corregidos (spec de cancelación y `P-17`, D6 y tareas 4.2/4.3, XML docs sobre `DBNull.Value`).
- **Verificación:** `Debug` y `Release` sin warnings; `DataAccessTests` con SQL Server local, 103 de 103.
- **Pendiente:** commit, PR y archivo.

## 2026-12-05 — Hallazgos de la revisión adversarial de `fix-dal-sql-parameters`

- **Origen:** revisión en sesión aparte; veredicto rechazado por H1 y H2.
- **Cambios:** pruebas de `null` en `InputOutput` (H2) y de token ya cancelado en las tres extensiones (H5); documentación corregida (H3, H4, H7). Sin cambios de código en `Dal`.
- **H1:** documentado como se comporta hoy; la corrección queda en `P-17`.
- **Sin acción:** H6 (guarda sin efecto observable).

## 2026-12-05 — Implementación de `fix-dal-sql-parameters`

- **Rama:** `fix/fix-dal-sql-parameters`.
- **Cambios:** tamaño de las cadenas sin tamaño, `null` como `NULL`, `GetParamValue` ante `DBNull` y token de cancelación en `DaoContextExt`. Propuesta y diseño corregidos: el truncado a 500 no afectaba a los valores pasados en `Add`, y `SetSessionContextAsync` conserva su firma (decisiones del desarrollador).
- **Verificación:** `Debug` y `Release` sin warnings; solución 640 pruebas, 621 correctas, 19 omitidas, 0 fallidas; `DataAccessTests` con SQL Server local (`tempdb`), 97 de 97.
- **No ejecutado:** revisión adversarial.
- **Pendiente:** commit, PR y archivo. Contrato de parámetros añadido a `ARCHITECTURE.md` §4.6 con aprobación del desarrollador.

## 2026-12-05 — Archivo de `fix-wizard-revalidation-failures`

- **Rama:** `fix/fix-wizard-revalidation-failures`.
- **Cambios:** commit `fix(KUtilitiesCore.Data.Wizard)`; change archivado en `openspec/changes/archive/2026-12-05-fix-wizard-revalidation-failures/`; specs `import-wizard`, `import-wizard-core` y `single-source-import` sincronizadas.
- **Verificación:** `openspec validate --specs`: 14 de 14. Sin nueva compilación ni pruebas: el código no cambió desde la última verificación (602 pruebas, 586 correctas, 16 omitidas).
- **No ejecutado:** la revisión adversarial no se repitió tras corregir H1 a H5.
- **Pendiente:** push y PR contra `Dev-NET10`; seguimientos H6 a H8.

## 2026-12-05 — Detalle al pulsar el aviso en `fix-wizard-revalidation-failures`

- **Origen:** observación del desarrollador en el checklist; eligió abrir el detalle al hacer clic en el aviso (2026-12-04).
- **Cambios:** ambos asistentes guardan el último fallo en segundo plano y muestran el aviso como enlace; `ImportWizardViewModel` suma `HasErrorDetail` y `ShowErrorDetailCommand`; un texto nuevo en cada `.resx`. Artefactos del change actualizados antes de implementar (D6).
- **Verificación:** compilación `Debug` y `Release` sin warnings; solución 599 pruebas, 583 correctas, 16 omitidas, 0 fallidas.
- **Checklist:** el desarrollador repitió el bloque «Regla que lanza» y lo informó correcto.
- **Revisión adversarial:** H1 a H5 corregidos (specs, tres pruebas comprobadas por mutación y detalle al pulsar en `RevalidateAfterEdit`); H6 a H8 como seguimiento en `PLAN.md`. Build `Debug` y `Release` sin warnings; solución 602 pruebas, 586 correctas, 16 omitidas.
- **Pendiente:** commits, archivo y PR. Sin commit.

## 2026-12-04 — Implementación de `fix-wizard-revalidation-failures`

- **Rama:** `fix/fix-wizard-revalidation-failures`, desde `ce99f33`. Sin commit.
- **Cambios:** `ImportManager.ReadData(DataTable)` omite las filas borradas; `ImportWizardController` observa `RowDeleted`, expone `ActiveRowCount` y captura el fallo de la revalidación diferida (`ValidationFailedEventArgs.IsBackground`); ambos asistentes avisan de ese fallo solo en la barra de estado.
- **Pruebas ejecutadas:** TDD; build `--no-incremental` en `Debug` y `Release` sin warnings; solución 586 pruebas, 570 correctas, 16 omitidas, 0 fallidas.
- **No ejecutado:** checklist manual de UI (lo ejecuta el desarrollador; demo temporal indicada en el propio checklist).
- **Documentación:** wiki de `Data`, `Data.Wizard`, `Data.WPF` y `Data.Win`; `PITFALLS.md`, `PLAN.md`; reporte y checklist en `reports/` del change.
- **Pendientes:** revisión, commits, archivo y PR.
- **Después (mismo día):** checklist ejecutado por el desarrollador sin errores críticos y con dos observaciones sobre Excel (numeración tras borrar y fallo sin detalle), sin decidir; texto de `ARCHITECTURE.md` §4.4 aprobado y aplicado. 17 de 17 tareas.

## 2026-12-04 — Archivo de `import-wizard-validate-on-load`

- Archivado en `openspec/changes/archive/2026-12-04-import-wizard-validate-on-load`; 10 requisitos añadidos y 2 modificados en tres specs. Windows bloqueó el borrado de la carpeta de origen: se verificó la copia y se eliminó el resto a mano.
- `openspec validate --specs --strict` falla en `build-hygiene` y `target-frameworks`, que este change no toca.
- Dos commits en `feature/import-wizard-validate-on-load` y PR contra `Dev-NET10`.

## 2026-12-04 — Revisión adversarial de `import-wizard-validate-on-load`

- Revisión en sesión limpia (Opus 5.5): 0 bloqueantes, 2 mayores, 8 menores. Corregidos con pruebas; `CanImport` es `false` hasta validar.
- Pruebas: build `Debug` y `Release` sin warnings; solución 552, 536 correctas, 16 omitidas.
- El desarrollador repitió el paso 13 en ambos asistentes: correcto. Commits, archivo y PR a continuación.

## 2026-12-03 — Implementación de `import-wizard-validate-on-load`

- **Rama:** `feature/import-wizard-validate-on-load`, desde `b0043e4`. Sin commit.
- **Cambios:** los dos asistentes validan al cargar; la importación queda deshabilitada con errores; número de fila desde 1 e icono con el resumen de la fila; evento `ImportWizardController.ValidationFailed`.
- **Pruebas ejecutadas:** build `--no-incremental` en `Debug` y `Release` sin warnings; solución 537 pruebas, 521 correctas, 16 omitidas, 0 fallidas.
- **Checklist manual de UI:** ejecutado por el desarrollador; falló la corrección por mapeo en WPF (defecto previo), ya corregida con TDD. Suite repetida: 538 pruebas, 522 correctas, 16 omitidas. El desarrollador repitió los pasos 13 y 14: checklist aprobado.
- **Documentación:** wiki de `Data`, `Data.Wizard`, `Data.WPF` y `Data.Win`; `PLAN.md`, `PITFALLS.md`, `ARCHITECTURE.md` §4.4 (aprobado); reporte y checklist en `reports/` del change.
- **Pendientes:** commits, PR, revisión y archivo.
- **Nota de migración para la próxima versión mayor:**
  - `Load`/`LoadAsync` validan: disparan `ErrorsChanged`, aplican `DefaultValue` en la tabla y materializan `ResultData`.
  - `ImportWizardController.CanImport` es `false` con errores o datos obsoletos; WinForms deshabilita el botón.
  - `ImportManager`: las reglas de negocio marcan la celda e invalidan la fila; toda fila con errores recibe `RowError`.
  - Las listas de errores numeran las filas desde 1; `RowIndex`/`IndexRow` no cambian.

## 2026-12-03 — Fusión de los PR 133 y 135 en `Dev-NET10`

- PR 133 fusionado con merge commit (`fb1afa9`). PR 134 cerrado sin fusionar: lo sustituye el PR 135 (rama `fix/bulk-local-transaction`, commits `3ac5db9` y `fa7080b`, árbol idéntico al del 134), fusionado con merge commit (`b605757`). Sin push forzado ni ramas borradas.
- Verificado antes de fusionar el 135: `dotnet build --no-incremental` con 0 warnings en `Debug` y `Release`; `DataAccessTests` 59 de 59 y solución 486 pruebas, 481 correctas y 5 omitidas en `Debug` y `Release` (con `KUTILS_IT_SQL_CONNECTION`); CI en verde (la CI no ejecuta las pruebas de integración de `Dal`).
- Pendiente: revisión del PR de este registro (rama `docs/record-merges`).

## 2026-12-03 — Archivado de `fix-bulk-local-transaction`

- `adversarial-review` (otra sesión): aprobado con brechas, sin bloqueantes ni mayores; el revisor ejecutó las 59 pruebas de `DataAccessTests` contra `tempdb`. Se corrigieron m6 (PLAN y PR) y m8 (alcance de la transacción local en `<remarks>` y en `sql-client-standards.md` §5); el resto de menores queda en `PLAN.md`.
- Change archivado en `openspec/changes/archive/2026-12-03-fix-bulk-local-transaction` y delta de `dal-transactions` sincronizado (dos requisitos añadidos). `git mv` falló por un bloqueo de Windows: se copió y borró.
- Pendiente: fusionar el PR 133 y después el 134.

## 2026-12-03 — La carga masiva confirma su transacción local (`fix-bulk-local-transaction`)

- **Rama:** `fix/fix-bulk-local-transaction`, desde `feature/sql-client-standards` (PR 133 sin fusionar).

### Cambios

- `BulkOperationsService` sin transacción externa usa una transacción local `ReadCommitted` que confirma o revierte y libera; la externa no se toca. XML docs actualizados.
- Pruebas de integración opcionales (`KUTILS_IT_SQL_CONNECTION`) en `DataAccessTests`.

### Pruebas ejecutadas / no ejecutadas

- Contra `tempdb` local: rojo 7 de 11 y verde 11 de 11; `DataAccessTests` 59 de 59; solución 486 pruebas, 470 correctas y 16 omitidas (sin la variable); 0 warnings en `Debug` y `Release`.
- No ejecutado: la CI no corre las pruebas nuevas; sin base con snapshot activo, Azure SQL ni reversión con la conexión rota.

### Documentación actualizada

- `sql-client-standards.md` §5 y §9, wiki de `Dal`, `AGENTS.md` §6, `development_guide.md` §4, `PITFALLS.md` (trampa nueva: el pool conserva el nivel de aislamiento), `MEMORY.md`, `PLAN.md` y el reporte del change.

### Pendientes

- `adversarial-review` en otra sesión y archivado. La frase de `ARCHITECTURE.md` §4.3 se corrigió tras la aprobación del desarrollador (2026-12-03).

## 2026-12-03 — Estándar de SQL cliente (`P-14`)

- Rama `feature/sql-client-standards` desde `Dev-NET10`. Solo documentación: no se tocó código de producción ni de pruebas.
- Nuevo `docs/sql-client-standards.md`, sacado del código de `Dal` (`DaoContext`, `DaoParameterCollection`, `DaoContextExt`, `BulkOperationsService`, `SecureConnectionBuilder`) y de `SqlLogger`; enlazado desde `AGENTS.md` §5 y §7, `docs/base-standards.md` §8, las wikis de `Dal` y `Logger` y el agente `backend-developer` (Claude, OpenCode y Codex).
- Hallazgos (§9 del estándar, propuesta `P-16`): la carga masiva sin transacción externa abre una transacción que nunca confirma (el ejemplo 4 de la wiki de `Dal` se corrigió para pasar una); las cadenas sin tamaño se truncan a 500; `null` no se convierte en `DBNull.Value`; tres extensiones no propagan el `CancellationToken`. Registrados en `PITFALLS.md` como preventivos.
- No ejecutado: compilación y pruebas (sin cambios de código); los hallazgos no se reprodujeron con pruebas (quedan para `P-16`, con TDD).
- Pendiente: revisión del PR; copia genérica del estándar en `IA-Harness` (`P-09`).

## 2026-12-03 — Archivado de `eliminate-test-warnings`

- Change archivado en `openspec/changes/archive/2026-12-03-eliminate-test-warnings` y delta de `build-hygiene` sincronizado; `Purpose` editado a mano. PR 132.
- La puerta pasa a «cero warnings en toda la solución». No se hizo revisión adversarial (solo pruebas y documentación).

## 2026-12-03 — Cero warnings en las pruebas (`eliminate-test-warnings`)

- **Rama:** `feature/eliminate-test-warnings` (desde `Dev-NET10`), sin commit.

### Cambios

- Corregidos los 30 warnings de cinco proyectos de pruebas: campos asignados en el constructor, `TestContext` por constructor, modelos mapeados con `string?`, `DataReaderConverter.GetDefault()` en lugar de `null` y `[TestMethod]` sin argumento. Sin supresiones y sin tocar librerías ni `.csproj`.
- La puerta pasa a cero warnings en toda la solución (`Debug` y `Release`).

### Pruebas ejecutadas / no ejecutadas

- Build `--no-incremental` en `Debug` y `Release`: de 30 warnings a 0.
- Suite: 475 pruebas, 470 correctas, 5 omitidas, antes (`Debug`) y después (`Debug` y `Release`), con la misma lista y el mismo resultado por prueba. `DataAccessTests` contra SQL Server local: 48 de 48 (la CI omite las que usan SQL Server).
- No ejecutado: CI (no hay PR).

### Documentación actualizada

- `AGENTS.md` §3 y §8, `development_guide.md` §5, `openspec/config.yaml`, `PITFALLS.md`, `MEMORY.md`, `PLAN.md` y el reporte del paso N+1.

### Pendientes

- Commit, PR contra `Dev-NET10`, `adversarial-review` y archivado (editar a mano el `Purpose` de `build-hygiene`).

## 2026-12-03 — Resolución de las preguntas abiertas

- **Rama:** `feature/resolve-open-questions` (desde `Dev-NET10`).

### Cambios

- Resueltas Q-01, Q-02, Q-03, Q-05, Q-06, Q-07, Q-08, Q-11 y Q-12 (detalle en `MEMORY.md`).
- `wpf-import-wizard` archivado con specs sincronizadas y checklist manual de UI aprobado.
- `docs/superpowers/` movido a `docs/archive/`; nueva guía `docs/ia-harness-winforms.md` (copia genérica en `IA-Harness`, sin commit).

### Pruebas ejecutadas / no ejecutadas

- Suite: 475 pruebas, 470 correctas, 5 omitidas (tras archivar `wpf-import-wizard`; solo cambió documentación). Checklist de UI ejecutado por el desarrollador.

### Pendientes

- Aprobados sin ejecutar: `P-03` (warnings), `P-08` (`.resx` de `Data.WPF`), `P-14` (estándar SQL cliente). Además, publicar `v3.0.0`.

## 2026-12-03 — Archivado de `github-updater-private-releases`

- Revisión adversarial aprobada sobre `25bb8d7`. Change archivado en `openspec/changes/archive/2026-12-03-github-updater-private-releases` y specs sincronizadas (`encryption-dpapi`, `github-asset-download`, `github-release-discovery`, `github-updater-credentials`); `ARCHITECTURE.md` §4.5 al día.
- `openspec validate --specs --strict`: las cuatro nuevas pasan; `build-hygiene` y `target-frameworks` fallan por requisitos demasiado largos (anterior a este change).
- **Pendiente:** fusionar el PR 130 y publicar `v3.0.0.0`.

## 2026-12-03 — Hallazgos de la revisión adversarial

- **Rama:** `feature/github-updater-private-releases` (PR 130).

### Cambios

- M1: con integridad, `Downloaded` solo se emite tras verificar (temporal + movimiento al destino). m1: guarda de redirección recorre `DelegatingHandler`. m2: `UpdateChannel` en blanco no filtra. m7: `API_URL` `https`; sin token por `http`. `GitHubIssueReporter`: falla del proveedor como `TokenUnavailable`.
- Specs, diseño, tareas (grupo 17) y wiki actualizados; menores restantes en `PLAN.md` (P-13).

## 2026-12-03 — CI en .NET 10 y corrección de concurrencia

- **Rama:** `feature/github-updater-private-releases` (PR 130).

### Cambios

- `dotnet.yml` y `NuGet.yml` usan el SDK de `global.json`; `dotnet.yml` con `--solution` y también en `Dev-NET10` (Q-04 resuelta). Se corrigió la afirmación de que la publicación estaba bloqueada: `v2.0.1.1` se publicó con éxito.
- `EncryptedFileTokenProvider`: `SetToken` fallaba con `UnauthorizedAccessException` ante lecturas continuas; ahora lecturas y escrituras del mismo archivo se turnan dentro del proceso.
- `.env.example` de `GitHubUpdaterTests` versionado sin secretos.

### Pruebas ejecutadas / no ejecutadas

- `Release`: 0 errores, 30 warnings; suite 463 pruebas, 458 correctas, 5 omitidas, 5 pasadas seguidas.
- La concurrencia **entre procesos** no se probó.

## 2026-12-03 — Integración real contra repositorio privado (tarea 11.3)

- **Rama:** `feature/github-updater-private-releases` (sin commits).

### Cambios

- Repo aparte `mabustos-lab/TestPrivateRelease`: app WinForms mínima y workflow que publica el zip y `SHA256SUMS.txt` al subir un tag `vX.Y.Z[-pre]`; publicado `v1.0.0`. Usa objetos git SHA-256, por lo que se desactivó SourceLink en su `.csproj`.

### Pruebas ejecutadas / no ejecutadas

- `PrivateRepositoryIntegrationTests` (ejecutada por el desarrollador): 1 correcta, 0 omitidas. Evidencia: `openspec/changes/archive/2026-12-03-github-updater-private-releases/reports/2026-12-03-integracion-repositorio-privado.md`.

### Seguridad

- El desarrollador eliminó el token de la prueba, el `.env` local y el token antiguo del historial (Q-10, resuelta). Informó que eliminará el repositorio de prueba.

### Pendientes

- Commits y PR contra `Dev-NET10` con la evidencia; `adversarial-review` en otra sesión; archivar; publicar `v3.0.0.0`.

## 2026-12-01 — `github-updater-private-releases` (implementación)

- **Rama:** `feature/github-updater-private-releases` (desde `Dev-NET10`).

### Cambios

- `Encryption`: DPAPI compilado en `net10.0` con `[SupportedOSPlatform("windows")]` (H10).
- `GitHubUpdater` 3.0 (BREAKING): `IGitHubTokenProvider` con `InMemoryTokenProvider` y `EncryptedFileTokenProvider`; el token sale de `IAppUpdateInfo`/`AppUpdateInfo`; descarga por la API con redirección manual sin token; verificación SHA-256 (`SHA256SUMS.txt`); `SemanticVersion`, canales, `GitHubUpdateException`/`UpdateCheckResult` e `IGitHubReleaseUpdater`.
- Pruebas: manejador HTTP falso y dobles; migradas `AppUpdateInfoTests`, `GitHubUpdateServiceTests` y `GitHubUpdateManagerIntegrationTests`.

### Pruebas ejecutadas / no ejecutadas

- Compilación: 0 errores, 30 warnings (igual que la línea base). Suite: 462 pruebas, 457 correctas, 5 omitidas, 0 fallidas. Reporte: `openspec/changes/archive/2026-12-03-github-updater-private-releases/reports/2026-12-01-paso-N+1-verificacion-de-pruebas-unitarias.md`.
- **No ejecutado:** prueba de integración contra el repositorio privado real (la hace el desarrollador, tarea 11.3); pruebas «fuera de Windows» (no hay CI en Linux).

### Documentación actualizada

- Wiki y README de `GitHubUpdater` y `Encryption`, `development_guide.md`, `AGENTS.md` §6 y §8, `MEMORY.md` (decisiones y `Q-12`), `PITFALLS.md`, `docs/adr/ARCHITECTURE.md` §4.5 y ADR-004 (aprobados).

### Pendientes

- Evidencia de la prueba de integración real; publicación manual de `v3.0.0.0`; revisión `adversarial-review`; archivar el change.
- Q-10: el token del historial sigue sin resolverse.

## 2026-12-01 — Cierre de pendientes del AI Harness

- **Rama:** `feature/ai-harness-init` (PR #129 abierto contra `Dev-NET10`).

### Cambios

- `.gitignore`: se ignora `/.codegraph/codegraph.lock` (archivo de bloqueo local de CodeGraph, junto a `daemon.pid`).
- `docs/PLAN.md`: commit y PR del Harness marcados como hechos; queda la revisión y fusión del PR.

### Verificación

- Las copias antiguas de `.agents/skills/` ya no están en el índice (`git ls-files` sobre las cuatro carpetas de enlaces: 0 archivos).
- Sin cambios de código: no se ejecutaron compilación ni pruebas.

### Pendientes

- **Urgente (desarrollador):** revocar el token de GitHub del historial (Q-10).
- `docs/briefs/` sigue sin versionar a propósito (Q-08); el brief `github-updater-private-releases.md` está listo para `/openspec-propose`.

## 2026-11-30 — Inicialización del AI Harness

- **Rama:** `Dev-NET10` (sin commits; cambios en el árbol de trabajo para revisión del desarrollador).
- **Origen:** repositorio base `C:\Developer\Repos\mabustos-lab\IA-Harness` (solo lectura, no modificado).

### Cambios

- `AGENTS.md` reescrito en español con las 8 secciones del Harness (114 líneas). El contenido anterior se migró: contratos de arquitectura → `docs/adr/ARCHITECTURE.md` §4; trampas de pruebas → `docs/PITFALLS.md`; convenciones de commits y PR → `docs/base-standards.md` §6 y `AGENTS.md` §2.
- `CLAUDE.md` mínimo (`@AGENTS.md`), `.claude/settings.json` (`model: sonnet`) y `.claude/rules/model-routing.md`.
- `docs/`: nuevos `base-standards.md`, `documentation-standards.md`, `development_guide.md`, `MEMORY.md`, `PLAN.md`, `PITFALLS.md`, `WORKLOG.md`, `adr/ARCHITECTURE.md` (ADR-001…003); copiados y adaptados `ia-harness-wpf.md` y `reuse-first.md`; nota de perfil en `openspec-tasks-mandatory-steps.md`.
- `openspec/config.yaml`: contexto fusionado (sin borrar el anterior), reglas reubicadas a IDs válidos y `operations.apply/archive`.
- `IA-Specs/skills/` (16 skills), `IA-Specs/agents*/` (3 subagentes × 3 formatos), `tools/Sync-AgentSkills.ps1`; enlaces generados en `.opencode/`, `.claude/`, `.cursor/`, `.agents/` y `.codex/`.
- `.gitignore`: sección «AI Harness - KUtilitiesCore». `README.md`: sección «Setup del AI Harness».

### Curación del Harness

**Perfil (evidencia):** LIB (14 `Microsoft.NET.Sdk`, sin `Sdk.Web`) + WPF (`Data.WPF`: `UseWPF`, 4 `.xaml`, componentes de librería) + WinForms (`Data.Win`: `UseWindowsForms`) + cliente SQL Server (`Dal`, `Logger`: `Microsoft.Data.SqlClient`; EF Core 10) **sin** proyecto de BD (ni `.sqlproj` ni `.sql` versionados). Sin API ni WEB (`DataAccess.Http` es un cliente).

| Estándar del base | Decisión | Evidencia / motivo |
| :--- | :--- | :--- |
| `ia-harness-wpf.md` | Copiado y adaptado | `Data.WPF` usa WPF; adaptado a librería de componentes, MSTest y espacio de nombres propio |
| `reuse-first.md` | Copiado y adaptado | Escrito para consumidores de KUtilitiesCore; aquí el paso 1 busca en la propia solución |
| `openspec-tasks-mandatory-steps.md` | Ya existía (idéntico); se agregó la nota de perfil | LIB: solo pruebas unitarias; WPF/WinForms: checklist manual; sin curl ni Playwright |
| `ai-harness-dotnet10-api.md` | Omitido | No hay API HTTP |
| `ai-harness-SQL-Development-Standards.md` | Omitido | Trata objetos T-SQL/SSDT que el repositorio no tiene (Q-01) |
| `adr/ARCHITECTURE.md` | Generado desde cero | El `docs/adr/` del base está vacío |

| Skill | Decisión | Motivo |
| :--- | :--- | :--- |
| `commit` | Adaptado (referencias) | Citaba `backend-standards.md`/`frontend-standards.md`, inexistentes; ahora cita `base-standards.md` §6 |
| `explain`, `update-docs`, `using-git-worktrees` | Tal cual | Genéricos; rutas válidas |
| `meta-prompt` | Adaptado | Referencias a documentos de Siomax |
| `refine-user-story` | Adaptado | Autor y fuentes de contexto (`@documentation` → docs reales) |
| `adversarial-review` | Adaptado | Lista de verificación por capas reescrita (API pública/NuGet, clientes SQL, HTTP, importación, UI de librería); rama base `Dev-NET10` |
| `mutation-testing` | Adaptado | Proyectos, prioridades y mutantes de KUtilitiesCore; MSTest + Moq |
| `show-spec-working` | Adaptado | Sin `curl` ni navegador: demostración con pruebas, fragmento de uso y checklist manual de UI |
| `openspec`, `openspec-apply-change`, `-archive-change`, `-explore`, `-propose`, `-sync-specs`, `-update-change` | Generados con `openspec update` / `openspec init --profile core` (2.2.0) y movidos a `IA-Specs/skills/` | `openspec-propose` y `openspec-update-change` con `model: claude-opus-5-5` y `effort: high` |
| Copias anteriores en `.agents/skills/` (8) y `.opencode/skills/` (5) | Reemplazadas | Eran versiones genéricas previas de los mismos skills, sin contenido propio del proyecto; quedan en el historial de Git |

| Subagente | Decisión | Motivo |
| :--- | :--- | :--- |
| `product-strategy-analyst` | Tal cual (salvo la ruta de salida → `.agents/doc/{feature_name}/product-strategy.md`; description entrecomillada para YAML válido) | Sin stack |
| `backend-developer` | Reescrito (3 formatos) | De TypeScript/Prisma a librerías .NET: DataAccess, Dal, EfCore, Http, Data, Encryption, Logger |
| `frontend-developer` | Reescrito (3 formatos) | De React a componentes WPF/WinForms de librería (`Data.WPF`, `Data.Win`, MVVM) |

| Pruebas (capa) | Estado | Decisión |
| :--- | :--- | :--- |
| Librerías base, MVVM, Data, Dal/DataAccess, Data.Win, Data.WPF | Existe (MSTest; Moq en `DataAccessTests`; xunit.v3 en `EventCommandBinder`) | Se conserva MSTest + Moq (ADR-002) en lugar de xUnit + NSubstitute del Harness, por decisión declarada del desarrollador |
| `DataAccess.EfCore`, `DataAccess.Http` | Falta | No se creó proyecto: propuesta P-05 (el primer change de la capa lo crea) |
| Integración `Dal` con SQL Server real, automatización de UI | Falta y requiere aprobación | Propuestas P-06 (Testcontainers) y P-07 (FlaUI) |

### Pruebas ejecutadas

- `dotnet build KUtilitiesCore.sln`: 0 errores, 30 warnings preexistentes (todos en proyectos de pruebas).
- `dotnet test --solution KUtilitiesCore.sln`: 225 pruebas, 223 correctas, 1 omitida, 1 fallida preexistente (`GitHubUpdateServiceTest`, 401 sin `GITHUB_TOKEN`). Ejecutado antes de los cambios; no se modificó código de producción ni de pruebas, así que no se repitió.
- `openspec/config.yaml`: parser YAML + `openspec instructions proposal|specs|design|tasks|apply|archive` (contexto, reglas y guía inyectados, sin advertencias).
- `tools/Sync-AgentSkills.ps1` (pwsh 7.7): `-WhatIf`, ejecución (68 enlaces) y segunda ejecución «sin cambios»; 16 *junctions* por carpeta y 4 carpetas `agents` enlazadas, 0 advertencias.
- Frontmatter de los 16 skills (`name` = carpeta, `description`); YAML de los subagentes Claude/OpenCode; TOML de Codex (`tomllib`); paridad de description y cuerpo entre los tres formatos.
- `.gitignore`: `git check-ignore --no-index` sobre 13 rutas que deben ignorarse y 10 que no.
- Referencias a rutas en `AGENTS.md`, `docs/`, skills, subagentes y `openspec/config.yaml`: todas existen (salvo `.claude/settings.local.json`, opcional por diseño).

### No ejecutado / no verificado

- **Diagramas Mermaid:** no verificados con parser (no hay `mmdc`; instalarlo con `npx` descargaría un paquete sin aprobación).
- Carga real de skills y subagentes dentro de cada agente (OpenCode, Cursor, Codex): no verificada; Claude Code requiere `/reload-skills` en sesiones abiertas y Codex solo carga `.codex/` en proyectos de confianza.
- Gemini CLI: no se configuró (no está en la lista de agentes del proyecto).

### Pendientes

- **Urgente:** revocar el token de GitHub encontrado en el historial (Q-10).
- Sacar del índice las copias antiguas de `.agents/skills/` (comando en el resumen de cierre).
- Revisión del desarrollador y commit; backlog en `docs/PLAN.md`; preguntas abiertas en `docs/MEMORY.md`.
- Coincidencias de «Siomax» justificadas (contenido histórico ajeno al Harness): `docs/briefs/` (sin versionar, del desarrollador), `docs/superpowers/specs/2026-04-02-github-updater-refactor-design.md` y un reporte archivado de OpenSpec; mencionan a Siomax como consumidor real de KUtilitiesCore.

## 2026-12-03 — Publicación aplazada y propuesta de `P-08`

- El desarrollador aplazó `v3.0.0`.
- Change `data-wpf-localize-ui-texts` propuesto y validado (`openspec validate --strict`) en `feature/data-wpf-resx`; `FieldMappingItem.IgnoreSourceColumn` se mantiene como constante.
- Sin cambios de código ni pruebas ejecutadas; sin commit.

## 2026-12-03 — Implementación de `data-wpf-localize-ui-texts`

- Textos de `Data.WPF` migrados a `Properties/Strings.resx` con TDD; `Exporter.ShowExportDataDialog` usa `string? titleDialog = null`.
- Compilación `Debug` y `Release` sin warnings; suite: 498 pruebas, 482 correctas, 16 omitidas, 0 fallidas.
- Pendiente: checklist manual de UI (tarea 4.6), revisión, archivo y commits.

## 2026-12-03 — Checklist de UI de `data-wpf-localize-ui-texts`

- Aprobado por el desarrollador (15 pasos); 20 de 20 tareas completas.
- Observación: los datos no se validan al cargar; se propone como change aparte.
- Pendiente: revisión adversarial, archivo, commits y PR.

## 2026-12-03 — Archivo de `data-wpf-localize-ui-texts`

- Archivado y spec `wpf-ui-localization` creada; el desarrollador omitió la revisión adversarial.
- Dos commits en `feature/data-wpf-resx` y PR contra `Dev-NET10`.
- `import-wizard-validate-on-load` queda propuesto y sin versionar, para después de fusionar este PR.

## 2026-12-07 — Implementación de `fix-wizard-revalidation-followups`

- H6, H7 y H8 implementados con TDD; 0 warnings en `Debug` y `Release`; solución 733 pruebas, 666 correctas, 67 omitidas, 0 fallidas. Cuatro mutaciones detectadas.
- Decisiones del desarrollador: `ImportWizardViewModel.Revalidate()` sin diálogo, atajo Ctrl+D y sin `Spring` (la barra no ocultaba el aviso).
- Revisión adversarial del PR 145 lanzada en una sesión aparte.
- `ARCHITECTURE.md` §4.4 actualizado con aprobación del desarrollador.
- Checklist manual de UI aprobado por el desarrollador.
- Revisión adversarial: rechazada por 1 mayor, corregido con TDD (`ImportWizardViewModel.LoadDataAsync`); 735 pruebas, 668 correctas, 67 omitidas; 0 warnings.
- Menores 1 y 2 corregidos con TDD por decisión del desarrollador; 738 pruebas, 671 correctas, 67 omitidas; 0 warnings. Resto de menores en la proposal.
- Change archivado como `2026-12-07-fix-wizard-revalidation-followups` y specs sincronizadas.
- PR 146 abierto contra `Dev-NET10`; pendiente de fusión.
- Segunda revisión adversarial aprobada con brechas: añadidas dos pruebas (cada una detecta su mutación), completadas las notas de versión y corregido D3.
- PR 146 fusionado en `Dev-NET10` con squash (`8303d07`); eliminadas las ramas ya integradas. Pendiente: PR 145.
- PR 145, segunda revisión adversarial aprobada con observaciones: `WithResult<T>()` convierte enumeraciones como `Translate<T>()` (`MappedValueConverter`), se ignoran los indexadores y se cubren ocho mutaciones que sobrevivían. `Dev-NET10` integrado en la rama. 771 pruebas, 704 correctas, 67 omitidas; 0 warnings en `Debug` y `Release`.
- PR 145 fusionado en `Dev-NET10` con squash (`a3de0c2`) a petición del desarrollador.

## 2026-12-08 — Decisiones sobre los pendientes de `PLAN.md`

- El desarrollador aprobó las recomendaciones: `Q-13` (relajar la spec de cancelación), `Q-14` (ADR solo para proyectos, dependencias o límites nuevos; aplicado en `AGENTS.md` §4), `private set`/`init` se mapean, prefijo vacío o `null` ignorado, `P-15` como `IDataReaderConverter?` y cambios del asistente en la `3.0.0`.
- Aprobado con ello precisar en `ARCHITECTURE.md` §4.1 qué propiedades se mapean (incluidas las de `private set` o `init`).
- Implementado `fix-dal-mapping-followups` en `fix/fix-dal-mapping-followups` (propuesta redactada en otra sesión). El desarrollador la aprobó con sus tres lecturas, incluida la edición de `ARCHITECTURE.md` §4.7 además de §4.1.
- Pruebas: 800 en la solución, 733 correctas, 67 omitidas; 0 warnings en `Debug` y `Release`. Rojo comprobado antes de cada corrección y dos mutantes sobre la selección de propiedades. Reporte en `reports/` del change.
- No ejecutado: pruebas contra SQL Server real; revisión adversarial. Sin commit del código.
- Documentación: wiki de `Dal`, `ARCHITECTURE.md` §4.1 y §4.7, `PITFALLS.md` y `PLAN.md`.
- Commit `cee3972` y revisión adversarial en otra sesión (Opus 5.5): rechazada por 1 mayor de texto. El desarrollador pidió aplicar las correcciones y anotar los preexistentes (`P-28` a `P-30`): token de la cancelación del proveedor en spec, XML docs, `ARCHITECTURE.md` §4.7 y `PITFALLS.md`; casos de herencia y primer prefijo en spec y wiki; 11 pruebas más.
- Descartado un menor del informe: la interfaz se llama `IDaoContext` (solo el archivo es `IDAOContext.cs`).
- Segunda revisión adversarial: aprobada con 3 menores de texto y una nota. El desarrollador pidió aplicarlos todos, hacer commit y archivar: spec delta de `dal-context-extensions`, `P-28`, `ARCHITECTURE.md` §4.1 (edición aprobada con ello) y dos pruebas del primer prefijo (mueren ante el mutante que prueba todos los prefijos). 813 pruebas, 746 correctas, 67 omitidas; 0 warnings en `Debug` y `Release`.
- Change archivado como `2026-12-08-fix-dal-mapping-followups`; specs `dal-async-cancellation`, `dal-context-extensions` y `dal-result-mapping` sincronizadas. Pendiente: push y PR.
- PR 147 abierto contra `Dev-NET10`; pendiente de CI y fusión.
- PR 147 fusionado en `Dev-NET10` con squash (`95c5da8`) a petición del desarrollador; rama eliminada en local y remoto.
- A petición del desarrollador: archivadas las dos sesiones auxiliares y eliminadas sus ramas `claude/*` y worktrees. Se conservan `Dev-NET10`, `master` y `origin/Dev`.
- Redactado el borrador `docs/release-notes-3.0.0.md` a partir de los changes posteriores a `v2.0.1.1`; no se publica nada.
- A petición del desarrollador: PR 148 fusionado en `master` (`8ced46e`), rama `feature/release-3.0.0` eliminada y etiqueta `v3.0.0` publicada. `NuGet.yml` en verde: 14 paquetes `3.0.0` subidos a nuget.org (pendientes de indexación al comprobarlo). Antes se ensayó el empaquetado en local.
- Cambiar a la `master` antigua rompió 8 enlaces de `.agents/skills`; regenerados con `tools/Sync-AgentSkills.ps1` (16 skills, 0 advertencias).
- El desarrollador aprobó la propuesta `fix-updater-token-over-http` con las opciones recomendadas (D1 anónima, D2 solo esquema, D3 conservar el token en `https`), incluida la edición de `ARCHITECTURE.md` §4.5.
- Implementado con TDD: `GitHubHttp.CreateRequest` solo añade `Authorization` a URI `https`. 822 pruebas, 755 correctas, 67 omitidas; 0 warnings en `Debug` y `Release`. No probado contra un GitHub real.
- Commit `9d58b31` y revisión adversarial en otra sesión (Opus 5.5): aprobada con brechas. A petición del desarrollador se aplicaron los menores (pruebas `ws://`, spec del proveedor de token, XML docs, README) y se anotaron `P-33` y `P-34`. 825 pruebas, 758 correctas, 67 omitidas; 0 warnings en `Debug` y `Release`.
- Change archivado como `2026-12-08-fix-updater-token-over-http`; specs `github-asset-download` y `github-updater-credentials` sincronizadas y válidas. Pendiente: push, PR contra `Dev-NET10` y publicar la `3.0.1`.
- PR 149 fusionado en `Dev-NET10` con squash (`e14b54d`) con el check `test` en verde, a petición del desarrollador; rama eliminada en local y remoto. No se compiló ni probó en local sobre el commit de fusión.
- Preparada la `3.0.1` en `feature/release-3.0.1`: notas en `docs/release-notes-3.0.1.md` (la versión sale de la etiqueta; ningún `*.csproj` cambia). 825 pruebas, 758 correctas, 67 omitidas; 0 warnings en `Debug` y `Release`; ensayo local de empaquetado con 14 paquetes `3.0.1`. No publicado.
- A petición del desarrollador: PR 150 fusionado en `master` (`eac73c9`) con el check `test` en verde, etiqueta `v3.0.1` publicada y rama `feature/release-3.0.1` eliminada. `NuGet.yml` en verde: 14 paquetes `3.0.1` subidos (pendientes de indexación al comprobarlo; la `3.0.0` ya aparece).
