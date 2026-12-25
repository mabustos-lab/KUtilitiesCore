# PLAN.md — Plan de trabajo

> **Uso (agente):** léelo al iniciar sesión para saber el objetivo activo; marca `[x]` cada subtarea al verificarla y actualízalo al cerrar sesión. Lo que requiere aprobación del desarrollador va al backlog con su ADR pendiente y no se ejecuta hasta que se apruebe.
> **Formato:** una tarea por objetivo, con subtareas verificables; los bloqueos citan la pregunta de `docs/MEMORY.md` que los causa.

## Objetivo activo

**Punto de reanudación (2026-12-08).** `fix-dal-mapping-followups` archivado como `2026-12-08-fix-dal-mapping-followups` y fusionado con squash en `Dev-NET10` (PR 147, `95c5da8`); rama eliminada en local y remoto. `v3.0.0` publicada en nuget.org (PR 148, etiqueta sobre `8ced46e`); notas en `docs/release-notes-3.0.0.md`. `Dev-NET10` ya incorpora la historia de `master`. Releases de GitHub `v3.0.0` y `v3.0.1` creados el 2026-12-08. Pendiente: la actualización de `IA-Harness` (la hace el desarrollador con la `3.0.1`). La parte de seguridad de `P-13` está fusionada en `Dev-NET10` (PR 149, `e14b54d`) y publicada en la `3.0.1` (PR 150, etiqueta sobre `eac73c9`). Fusionados con squash en `Dev-NET10` el PR 146 (`fix-wizard-revalidation-followups`, `8303d07`) y el PR 145 (`fix-dal-strict-mapping`, `a3de0c2`); no quedan PR de estos changes abiertos. Seguimientos anotados abajo en cada change. Antes (2026-12-05): `fix-sqllogger-lost-entries` (`P-18`, `P-19`) implementado, revisado, archivado y fusionado en `Dev-NET10` (PR 144, `ddf5632`); ramas eliminadas en local y remoto. Antes: `fix-dal-async-cancellation` (`P-17`) implementado, revisado (revisión adversarial aprobada con brechas) y archivado y fusionado en `Dev-NET10` (PR 143, `c8781f3`); rama eliminada en local y remoto. Sin preguntas abiertas en `MEMORY.md` (`Q-13` y `Q-14` resueltas el 2026-12-08). En el backlog: `P-20` a `P-23`, `P-25` a `P-34` y `P-13`.

### Hecho

- [x] `github-updater-private-releases` (GitHubUpdater 3.0): implementado, revisado, archivado y fusionado (PR 130).
- [x] Prueba de integración real contra un repositorio privado; token, `.env` y token antiguo eliminados.
- [x] CI en .NET 10 y también en `Dev-NET10`; corregido `SetToken` con lecturas concurrentes.
- [x] Preguntas abiertas de `MEMORY.md` resueltas y `wpf-import-wizard` archivado (PR 131).
- [x] Guía WinForms aquí y en `IA-Harness` (commit `5df4b70`).
- [x] `P-03` / `eliminate-test-warnings`: cero warnings en toda la solución (PR 132).
- [x] `P-14`, estándar de SQL cliente (PR 133), y `fix-bulk-local-transaction` (PR 135) fusionados en `Dev-NET10`.

### Pendiente (en este orden sugerido)

- [x] Confirmar este `PLAN.md` (va en la rama `feature/sql-client-standards`).
- [x] `P-14`: `docs/sql-client-standards.md` redactado y enlazado (rama `feature/sql-client-standards`).
- [x] `P-08`: textos de `Data.WPF` a `.resx` en español (`data-wpf-localize-ui-texts`, rama `feature/data-wpf-resx`), implementado, verificado y con el checklist manual de UI aprobado. Para la próxima versión mayor: `titleDialog` de `Exporter` pasa a `string?`.
- [x] `data-wpf-localize-ui-texts` archivado y spec `wpf-ui-localization` sincronizada (sin `adversarial-review`, por decisión del desarrollador).
- [x] PR 137 (`P-08`) fusionado en `Dev-NET10`.
- [x] Validar al cargar en el asistente de importación (`import-wizard-validate-on-load`, pedido en el checklist de `P-08`): implementado, revisado y archivado en `feature/import-wizard-validate-on-load`.
  - [x] Checklist manual de UI aprobado por el desarrollador, incluidos los pasos 13 y 14 tras la corrección del mapeo (tarea 5.6).
  - [x] Texto de `ARCHITECTURE.md` §4.4 aprobado y aplicado (tarea 6.2).
  - [x] Revisión adversarial (informe en `openspec/changes/archive/2026-12-04-import-wizard-validate-on-load/reports/`): 2 mayores y 8 menores corregidos.
  - [x] Paso 13 del checklist repetido en ambos asistentes (2026-12-04).
  - [x] Commits y archivo; specs `import-wizard`, `import-wizard-core` y `single-source-import` sincronizadas.
  - [x] PR 138 fusionado en `Dev-NET10` por el desarrollador (2026-12-04).
- [x] `fix-wizard-revalidation-failures` (dos seguimientos de esa revisión: excepción sin capturar en la revalidación diferida y borrado de filas en la vista previa).
  - [x] Implementado y verificado el 2026-12-04: 0 warnings en `Debug` y `Release`; solución 586 pruebas, 570 correctas, 16 omitidas.
  - [x] Checklist manual de UI ejecutado por el desarrollador: sin errores críticos (tarea 4.4).
  - [x] Texto de `ARCHITECTURE.md` §4.4 aprobado y aplicado (tarea 4.6).
  - [x] Observaciones del checklist decididas (2026-12-04): la numeración con Excel tras borrar es la esperada; el aviso del fallo en segundo plano abre el detalle al pulsarlo.
  - [x] Detalle al pulsar implementado (2026-12-05): 0 warnings en `Debug` y `Release`; solución 599 pruebas, 583 correctas, 16 omitidas.
  - [x] El desarrollador repitió el bloque «Regla que lanza» del checklist: todo correcto (2026-12-05, tarea 4.10).
  - [x] Revisión adversarial (2026-12-05): H1 a H5 corregidos; solución 602 pruebas, 586 correctas, 16 omitidas.
  - [x] Commits y archivo (2026-12-05); specs `import-wizard`, `import-wizard-core` y `single-source-import` sincronizadas.
  - [x] Push, PR 139 y fusión en `Dev-NET10` (2026-12-05).
  - Seguimientos sin abordar de esa revisión:
    - [x] H6, H7 y H8: implementados en `fix-wizard-revalidation-followups` (2026-12-07).
- [x] `fix-wizard-revalidation-followups` (rama `fix/fix-wizard-revalidation-followups`): implementado y verificado el 2026-12-07 (0 warnings en `Debug` y `Release`; solución 733 pruebas, 666 correctas, 67 omitidas).
  - [x] Checklist manual de UI aprobado por el desarrollador (2026-12-07).
  - [x] Texto de `ARCHITECTURE.md` §4.4 aprobado y aplicado (2026-12-07).
  - [x] Revisión adversarial (2026-12-07): rechazada por 1 mayor (la carga en WPF presentaba el fallo de un suscriptor como error de lectura), corregido; solución 735 pruebas, 668 correctas, 67 omitidas.
  - [x] Menores de la revisión (2026-12-07): corregidos el 1 (recarga con errores previos y suscriptor que lanza) y el 2 (`OnProcessImportFinished` tras un fallo de regla); el resto, en la proposal. Solución 738 pruebas, 671 correctas, 67 omitidas.
  - [x] Archivado el 2026-12-07 y specs sincronizadas (`import-wizard`, `import-wizard-core`, `single-source-import`).
  - [x] PR 146 fusionado en `Dev-NET10` con squash (2026-12-07, `8303d07`) y ramas del change eliminadas.
  - [x] Notas de la versión mayor (en `release-notes-3.0.0.md`, sin mención expresa de las filas borradas sin marcas): excepciones de suscriptores que ahora se propagan; `ImportWizardViewModel.Revalidate()` sin diálogo; Ctrl+D y texto nuevo del aviso; filas borradas sin marcas; en WPF, la excepción de un suscriptor durante `LoadDataCommand` llega al manejador de excepciones no controladas de la aplicación (sin contexto de interfaz puede cerrar el proceso); `OnProcessImportFinished` no se invoca cuando una regla lanza en `RevalidateAfterEdit`.
  - [x] Segunda revisión adversarial (2026-12-07): aprobada con brechas; añadidas las dos pruebas que faltaban.
  - [ ] Seguimiento de la segunda revisión: escenario en `import-wizard` para el suscriptor que lanza al cargar en WPF (en el próximo change que toque esa spec); el XML doc de `Load`/`LoadAsync` dice «estado ya completo» aunque, si lanza `LoadCompleted` en una recarga, no se valida y las vistas conservan los errores anteriores.
- [ ] Comprobar el ancho del número de fila en WinForms a 125-150 % de escala.
- [x] Los cambios de comportamiento de `import-wizard-validate-on-load` salen en la versión mayor `3.0.0` (confirmado el 2026-12-08).
- [x] `P-16`, primera parte (`fix-bulk-local-transaction`): la carga masiva sin transacción externa confirma o revierte su transacción `ReadCommitted`.
- [x] `fix-bulk-local-transaction`: frase de `ARCHITECTURE.md` §4.3 corregida con aprobación (tarea 5.4), `adversarial-review` aprobada con brechas y change archivado. Fusionados en `Dev-NET10` el PR 133 y el PR 135 (sustituye al 134, cerrado sin fusionar).
- [ ] Seguimiento de la revisión adversarial de `fix-bulk-local-transaction` (menores): contrato y `<exception>` en `IBulkOperationsService` con `<inheritdoc/>` y sin el `<remarks>` repetido (m5, m7); prueba versionada de `SqlException` del servidor con y sin `XACT_ABORT` (m3); `TransactionBase.Commit` marca la confirmación antes de confirmar, así que un `Commit` fallido no revierte ni libera (m4); la CI no ejecuta las pruebas de integración de `Dal` (m1, depende de `P-06`).
- [x] `fix-dal-async-cancellation` (`P-17`): implementado, revisión adversarial aprobada con brechas (2026-12-05; integración contra SQL Server local 22 de 22) y archivado; specs `dal-async-cancellation` (nueva) y `dal-context-extensions` sincronizadas.
  - [x] PR 143 fusionado en `Dev-NET10` (2026-12-05, `c8781f3`) con el check `test` en verde.
  - [x] Seguimiento de la revisión (nota publicada; `P-25` sigue en el backlog): pruebas de `P-24` (hechas), `ConfigureAwait` de `P-25`, preguntas `Q-13` y `Q-14`, y una línea en «Cambios incompatibles» de las notas de la versión: quien implemente o decore `ISqlExecutorContext` o `IDaoContext` fuera de la librería debe cumplir el nuevo contrato de cancelación.
- [x] `fix-sqllogger-lost-entries` (`P-18` y `P-19`): implementado y verificado el 2026-12-05 contra SQL Server local (solución 708 pruebas, 703 correctas, 5 omitidas tras la revisión; 0 warnings en `Debug` y `Release`), en la rama `fix/fix-sqllogger-lost-entries` (`3157beb`).
  - [x] Texto de `docs/sql-client-standards.md` §2 aprobado y aplicado (tarea 5.3).
  - [x] Commit, archivo (spec `sql-logger` sincronizada) y PR contra `Dev-NET10`.
  - [x] PR 144 fusionado en `Dev-NET10` (2026-12-05, `ddf5632`) con el check `test` en verde; ramas eliminadas en local y remoto.
  - [x] Revisión adversarial aprobada con brechas (2026-12-05); hallazgos 1 (carrera 2714 entre procesos) y 4 (prueba del usuario de respaldo) corregidos. El 2 queda como riesgo (`P-27`).
  - [x] Notas de la versión: entradas que antes se perdían y tabla borrada que se vuelve a crear con `AutoCreateTable = true`.
  - [x] Notas de la versión: quien rote la tabla de registro (renombrar y crear otra) debe usar `AutoCreateTable = false` o crear la nueva antes de renombrar, o la aplicación puede recrearla con el esquema de la librería.
- [x] `fix-dal-strict-mapping` (2026-12-06): `SetStrictMapping(true)` en `WithResult<T>()` detecta propiedades sin columna, respeta `OptionalMappingAttribute`/`IgnoreMappingAttribute` y resuelve columnas como `Translate<T>()` (mayúsculas, prefijos, snake_case). Solución 715 pruebas, 648 correctas, 67 omitidas; 0 warnings en `Debug` y `Release`. Archivado; spec `dal-result-mapping` sincronizada.
  - [x] Primera revisión adversarial: rechazada; mayores corregidos en `16da39f` (propiedades estáticas, pruebas de `Translate<T>()`, documentación de prefijos).
  - [x] Segunda revisión adversarial (2026-12-07): aprobada con observaciones; corregidos las enumeraciones en `WithResult<T>()`, los indexadores y los huecos de pruebas. Solución con `Dev-NET10` integrado: 771 pruebas, 704 correctas, 67 omitidas; 0 warnings en `Debug` y `Release`.
  - [x] PR 145 fusionado en `Dev-NET10` con squash (2026-12-07, `a3de0c2`).
  - [x] Seguimiento: la spec `dal-result-mapping` y `ARCHITECTURE.md` §4.1 no decían que solo se mapean propiedades de instancia sin índice; decidido el 2026-12-08: las de `private set` o `init` se mapean y el prefijo `null` o vacío se ignora (change `fix-dal-mapping-followups`).
  - [x] Notas de la versión: con mapeo estricto ahora se lanza si faltan columnas; sin él se llenan propiedades que antes quedaban vacías; `IgnoreMappingAttribute` ya no se asigna; las propiedades estáticas y los indexadores no se mapean; `WithResult<T>()` llena enumeraciones desde su valor numérico.
  - [ ] Actualizar en `IA-Harness` `docs/ai-harness-dotnet10-api.md` y su anexo PostgreSQL con la `3.0.1` (lo hace el desarrollador).
- [x] `fix-dal-mapping-followups` implementado (2026-12-08): propiedades mapeables, prefijos `null` o vacíos, `P-15` y `Q-13`. Solución 800 pruebas, 733 correctas, 67 omitidas; 0 warnings en `Debug` y `Release`.
  - [x] Commit `cee3972` y revisión adversarial (2026-12-08): rechazada por 1 mayor de texto (token de la cancelación del proveedor), corregido junto con los menores; preexistentes en `P-28` a `P-30`. Segunda revisión aprobada con menores, aplicados; 813 pruebas, 746 correctas, 67 omitidas.
  - [x] Commit de las correcciones (`c31999e`), archivo y sincronización de specs.
  - [x] PR 147 fusionado en `Dev-NET10` con squash (`95c5da8`).
  - [x] Notas de la versión: los prefijos `null` o vacíos se ignoran (antes lanzaban o anulaban a los siguientes); `translate` es anulable y quien implemente `IDaoContext` fuera de la librería recibe `CS8767`.
- [ ] Decidir `P-13` (menores de la revisión adversarial).
- [x] `fix-updater-token-over-http` (para la `3.0.1`): implementado, revisado, archivado como `2026-12-08-fix-updater-token-over-http` y fusionado en `Dev-NET10` (PR 149, `e14b54d`) el 2026-12-08.
  - [x] Revisión adversarial (2026-12-08): aprobada con brechas; menores aplicados.
  - [x] Notas de la `3.0.1` redactadas en `docs/release-notes-3.0.1.md`.
  - [x] `3.0.1` publicada el 2026-12-08: PR 150 a `master` y etiqueta `v3.0.1`.
  - [ ] Decidir si se marca la `3.0.0` como obsoleta en nuget.org (desarrollador).
- [x] `3.0.2` publicada el 2026-12-24 (actualización de dependencias): PR 152 a `master`, etiqueta `v3.0.2` y notas en `docs/release-notes-3.0.2.md`.
- [ ] Opcional: eliminar el repositorio de prueba `TestPrivateRelease` (el desarrollador dijo que lo haría) y la demo temporal del asistente WPF.
- Propuesta sin aprobar: firma Ed25519 de `SHA256SUMS.txt`. Resto del backlog en la tabla de abajo.

### Aplazado

- Nada aplazado de la publicación. `v3.0.0` se publicó el 2026-12-08: PR 148 a `master` (`8ced46e`), etiqueta `v3.0.0` y `NuGet.yml` en verde (14 paquetes).

### Objetivo anterior

Inicializar el AI Harness en KUtilitiesCore (2026-11-30).

- [x] Inspección del proyecto y del repositorio base (Fase 1).
- [x] Perfil y plan de curación (Fase 2; ver `WORKLOG.md`).
- [x] `AGENTS.md` (8 secciones, ≤ 140 líneas) y ecosistema `docs/` (Fases 3-4).
- [x] Diagnóstico de la infraestructura de pruebas (Fase 5).
- [x] `openspec/config.yaml` fusionado y validado (Fase 6).
- [x] Skills, subagentes y enlaces por agente (Fase 7).
- [x] `.gitignore` endurecido (Fase 8).
- [x] Validación y cierre (Fase 9).
- [x] Commit `docs(harness): ...` en `feature/ai-harness-init` y PR #129 contra `Dev-NET10`.
- [x] Revisión y fusión del PR #129 por el desarrollador (fusionado el 2026-12-01).

## Backlog propuesto (requiere aprobación)

| ID | Propuesta | Motivo | Requiere |
| :--- | :--- | :--- | :--- |
| P-13 | Menores de la revisión adversarial de `github-updater-private-releases` sin corregir: token con salto de línea da `Unknown` (m4); `Failed` no se emite si fallan las sumas antes de descargar (m6); `301` de un repositorio renombrado da `InvalidResponse` (m8); `SHA256SUMS.txt` con rutas (`./`, `dist/`) no coincide (m9); huecos de prueba (m10); (el envío del token a URLs `http` se corrige en `fix-updater-token-over-http`); un suscriptor que lanza en `Downloaded` produce `Downloaded` y luego `Failed`; sin tiempo de inactividad en la lectura del cuerpo | Endurecer el actualizador | Aprobación (change aparte) |
| P-14 | Redactar `docs/sql-client-standards.md` (parámetros, ciclo de vida de la conexión, transacciones, errores, carga masiva, asincronía, qué no se registra) y enlazarlo desde `AGENTS.md` §5 | Decidido en `Q-01` (2026-12-03) | Hecho el 2026-12-03 (rama `feature/sql-client-standards`) |
| P-16 | Corregir las brechas de `docs/sql-client-standards.md` §9 con TDD. Hecha la carga masiva (change `fix-bulk-local-transaction`). Hechos los parámetros y la cancelación (change `fix-dal-sql-parameters`, archivado el 2026-12-05). Hecho `SqlLogger` (change `fix-sqllogger-sql-client`, PR 141, archivado el 2026-12-05): parámetros tipados, nombres delimitados y validación por destino. **Cerrada** | Hallazgos al redactar `P-14` (2026-12-03) | Aprobación (change aparte; puede cambiar comportamiento observable) |
| P-17 | Lanzar `OperationCanceledException` cuando se cancela durante la ejecución en los métodos asíncronos de `DaoContext` (hoy llega `DataAccessException` con la `SqlException` dentro). Debe modificar el escenario «Cancelación durante la ejecución» de la spec `dal-context-extensions` | Revisión adversarial de `fix-dal-sql-parameters`, H1 (2026-12-05) | Hecho el 2026-12-05 (change `fix-dal-async-cancellation`, PR 143, archivado y fusionado) |
| P-18 | En `SqlLogger`, si el delegado `ResolveUser` lanza, se pierde la entrada completa (el error solo se escribe en `Debug`). Decidir si se registra con `UserName` nulo | Revisión adversarial de `fix-sqllogger-sql-client` (2026-12-05); comportamiento previo | Hecho el 2026-12-05 (change `fix-sqllogger-lost-entries`: `UserName` nulo; archivado y fusionado, PR 144) |
| P-19 | `SqlLogger` no vuelve a comprobar un destino ya validado: si se borra la tabla, las escrituras fallan en silencio hasta reiniciar el proceso | Revisión adversarial de `fix-sqllogger-sql-client` (2026-12-05); comportamiento previo | Hecho el 2026-12-05 (change `fix-sqllogger-lost-entries`: recrear y reintentar una vez; archivado y fusionado, PR 144) |
| P-20 | Observar el token durante la lectura de filas y de result sets siguientes en `ExecuteReaderAsync` y `FillDataSetAsync` de `Dal` | Fuera de alcance de `fix-dal-async-cancellation` (design D5) (2026-12-05) | Aprobación (cambia `IDataReaderConverter`) |
| P-21 | Hacer cancelable `UpdateDataSetAsync` (hoy el token solo evita empezar) | Fuera de alcance de `fix-dal-async-cancellation` (2026-12-05) | Aprobación (change aparte) |
| P-22 | Extraer el esqueleto cronómetro, comando, log, envoltorio y devolución al pool repetido en `DaoContext` | `fix-dal-async-cancellation` (design, Repetición detectada) (2026-12-05) | Aprobación (refactorización) |
| P-23 | `TransactionBase.Rollback` llama a `Debug.Fail` si el servidor ya revirtió la transacción (`XACT_ABORT ON`) | `fix-dal-async-cancellation` (design, Risks); sin reproducir (2026-12-05) | Aprobación (change aparte) |
| P-24 | Huecos de pruebas de la cancelación en `Dal`: (a) la CI no comprueba que un error del servidor no se oculte como cancelación (solo lo detecta la integración opcional; ejecutarla en CI o correrla en local antes de cerrar `P-22`); (b) límites del criterio sin prueba: tiempo de espera `-2` con severidad 11 y lote mixto `PRINT` + `THROW` con el token cancelado (técnica de la tarea 4.2); (c) registro `Debug` frente a `Error` solo probado en `ScalarAsync`; (d) `GetPublishedServerNameAsync` sin prueba de cancelación durante la ejecución | Revisión adversarial de `fix-dal-async-cancellation` (2026-12-05) | Hecho el 2026-12-05 (rama `fix/fix-dal-async-cancellation`). (a) queda cubierto en CI con la `SqlException` de una conexión rechazada; los límites de (b) solo con `KUTILS_IT_SQL_CONNECTION` |
| P-25 | `ExecuteReaderAsync` de `DaoContext` hace `await` sin `ConfigureAwait(false)` (lo exige `docs/sql-client-standards.md` en librerías) | Revisión adversarial de `fix-dal-async-cancellation` (2026-12-05); comportamiento previo | Aprobación (change aparte) |
| P-26 | Los fallos de `Logger` que se escriben con `System.Diagnostics.Debug.WriteLine` (entre ellos todos los de `SqlLogger`) no existen en el paquete compilado en `Release`: son totalmente silenciosos. Decidir un canal visible (p. ej. `Trace` o un evento) | Hallazgo de `fix-sqllogger-lost-entries` (`proposal.md`, 2026-12-05) | Aprobación (change aparte; cambia comportamiento observable) |
| P-27 | **Riesgo registrado.** Si `SqlLogger` no puede recrear la tabla (login sin `CREATE TABLE`, esquema ausente, destino que es vista o sinónimo), cada escritura recibe el 208, toma el candado global `ValidationLock` y hace un `CREATE` fallido: el registro de los destinos afectados, y los constructores de destinos sin validar, esperan en fila. Mitigación hoy: `AutoCreateTable = false` con logins de mínimo privilegio. Posible mejora: espera mínima entre revalidaciones fallidas del mismo destino | Revisión adversarial de `fix-sqllogger-lost-entries`, hallazgo 2 (2026-12-05) | Aprobación (change aparte; no se corrige en este) |
| P-28 | Con el token ya cancelado, los métodos asíncronos de `DaoContext` abren la conexión y ejecutan `OnConnectionOpened`/`OnConnectionOpenedAsync` antes de observarlo; una `OperationCanceledException` dentro del hook sale como `DataAccessException` doble con dos registros `Error`. Posible arreglo: `ThrowIfCancellationRequested()` antes de crear el comando; modifica el escenario «Registro con el token ya cancelado al empezar» y sus cuatro pruebas, y obliga a decidir si se sigue registrando en `Debug` | Revisión adversarial de `fix-dal-mapping-followups` (2026-12-08); comportamiento previo | Aprobación (change aparte) |
| P-29 | Una `DbException` durante la lectura de filas se informa como cancelación si el token está cancelado en ese momento, aunque la lectura no observa el token | Revisión adversarial de `fix-dal-mapping-followups` (2026-12-08); comportamiento previo | Aprobación (change aparte; relacionado con `P-20`) |
| P-30 | Una propiedad ocultada con `new` hace que el mapeo de `Dal` asigne la de la base y la derivada desde la misma columna; con tipos distintos falla. Posible arreglo: quedarse con la más derivada | Revisión adversarial de `fix-dal-mapping-followups` (2026-12-08); comportamiento previo | Aprobación (change aparte; cambia comportamiento observable) |
| P-31 | El token del actualizador viaja, por `https`, a cualquier host que figure en `asset.Url`, en la URL de `DownloadAsync` o en `API_URL`. Posible arreglo: lista de hosts permitidos configurable (versión MENOR; sin romper GitHub Enterprise) | Decisión D2 de `fix-updater-token-over-http` (2026-12-08) | Aprobación (change aparte) |
| P-32 | Extraer la comprobación «URI absoluto `https`», repetida seis veces en `GitHubUpdater` | Regla de la tercera repetición (`AGENTS.md` §2) | Aprobación (change aparte) |
| P-33 | `GitHubIssueReporter.CreateIssueAsync` sigue redirecciones automáticas: ante un `301` o `302` .NET repite como `GET` sin cuerpo y el método termina con éxito sin crear el issue (repositorio renombrado o transferido). Posible arreglo: `AllowAutoRedirect = false` y tratar el `3xx` como error | Revisión adversarial de `fix-updater-token-over-http` (2026-12-08); comportamiento previo | Aprobación (change aparte) |
| P-34 | `ARCHITECTURE.md` §4.5 describe las redirecciones manuales como si valieran para todo; `GetLatestReleaseAsync` y `CreateIssueAsync` usan redirección automática (sin fuga: .NET borra `Authorization`) | Misma revisión | Aprobación (archivo protegido) |
| P-15 | Decidir la nulabilidad de `translate` en `ExecuteReader`, `ExecuteReaderAsync` y `ExecuteReaderCore` de `Dal`: se declara `IDataReaderConverter` no anulable, pero la implementación acepta `null` y usa `DataReaderConverter.GetDefault()` | Hallazgo de `eliminate-test-warnings` (2026-12-03) | Hecho el 2026-12-08: `IDataReaderConverter?` (change `fix-dal-mapping-followups`) |
| P-03 | Eliminar los 30 warnings de los proyectos de pruebas (22 `CS86xx`, 8 `MSTEST0056`) en un change que solo toque pruebas, y actualizar `AGENTS.md` §3 y §8 a «cero warnings» en toda la solución | Decidido en `Q-05` (2026-12-03) | Hecho el 2026-12-03 (change `eliminate-test-warnings`); archivado, PR 132 |
| P-04 | Configuración de calidad compartida: `.editorconfig` y, opcionalmente, `Directory.Build.props` con `TreatWarningsAsErrors` en librerías | Hoy no hay analizadores ni formato común | ADR pendiente |
| P-05 | Proyectos de pruebas MSTest para `DataAccess.EfCore` y `DataAccess.Http` | No tienen pruebas (`AGENTS.md` §6) | Aprobación (y, para EF Core, decidir proveedor de pruebas) |
| P-06 | Pruebas de integración de `Dal`/`Logger` contra SQL Server real (Testcontainers o instancia local) | Hoy solo hay `DbDataReader` simulado | ADR pendiente (Testcontainers es dependencia nueva) |
| P-07 | Automatización de UI para `Data.WPF`/`Data.Win` (p. ej. FlaUI) | Hoy el E2E es checklist manual | ADR pendiente (dependencia nueva) |
| P-08 | Migrar los textos de `Data.WPF` (XAML y C#) a un `.resx` neutro en español, sin traducciones, y repetir el checklist manual de UI | Decidido en `Q-03` (2026-12-03) | Hecho el 2026-12-03 (change `data-wpf-localize-ui-texts`, PR 137) |
| P-09 | Mejorar en `IA-Harness` la guía `docs/ia-harness-winforms.md` (versión inicial copiada el 2026-12-03) y registrarla en el prompt de inicialización; crear allí el estándar de SQL cliente tras `P-14` | `Q-01`, `Q-02` | Se hace en el repositorio base |
| P-11 | Evaluar herramientas de contexto y ahorro de tokens (CodeGraph, Graphify, RTK) como parte documentada del Harness | Ya se usan localmente (`.codegraph/`, `graphify-out` en `.gitignore`) pero no están documentadas | Aprobación |

## Bloqueos

- Ninguno para el flujo de trabajo normal.
