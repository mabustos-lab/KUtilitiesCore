# PLAN.md — Plan de trabajo

> **Uso (agente):** léelo al iniciar sesión para saber el objetivo activo; marca `[x]` cada subtarea al verificarla y actualízalo al cerrar sesión. Lo que requiere aprobación del desarrollador va al backlog con su ADR pendiente y no se ejecuta hasta que se apruebe.
> **Formato:** una tarea por objetivo, con subtareas verificables; los bloqueos citan la pregunta de `docs/MEMORY.md` que los causa.

## Objetivo activo

Change `github-updater-private-releases` (GitHubUpdater 3.0 para repositorios privados), rama `feature/github-updater-private-releases`.

- [x] Implementación y pruebas (grupos 0-13 de `tasks.md`; 462 pruebas, 0 fallidas).
- [x] Documentación (wiki, README, guía, `AGENTS.md`, MEMORY, PITFALLS, WORKLOG).
- [x] ADR-004 y `ARCHITECTURE.md` §4.5 (aprobado por el desarrollador).
- [x] Evidencia de la prueba de integración real (2026-12-03, contra `mabustos-lab/TestPrivateRelease` v1.0.0).
- [x] Commits y PR 130 contra `Dev-NET10`, con la evidencia.
- [x] `adversarial-review` en otra sesión y archivado.
- [ ] Fusionar el PR 130 y publicar `v3.0.0` (etiqueta tras fusionar en `master`).
- [x] CI en .NET 10 y disparador en `Dev-NET10`; corregido el fallo de `SetToken` con lecturas concurrentes.
- **Siguiente change propuesto:** firma Ed25519 de `SHA256SUMS.txt` (hoy solo se verifica el hash, no al publicador).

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
- [ ] Revisión y fusión del PR #129 por el desarrollador.

## Backlog propuesto (requiere aprobación)

| ID | Propuesta | Motivo | Requiere |
| :--- | :--- | :--- | :--- |
| P-13 | Menores de la revisión adversarial de `github-updater-private-releases` sin corregir: token con salto de línea da `Unknown` (m4); `Failed` no se emite si fallan las sumas antes de descargar (m6); `301` de un repositorio renombrado da `InvalidResponse` (m8); `SHA256SUMS.txt` con rutas (`./`, `dist/`) no coincide (m9); huecos de prueba (m10); `DownloadAsync(url)` y `DownloadUpdateAsync` envían el token a URLs de asset `http` (preexistente); un suscriptor que lanza en `Downloaded` produce `Downloaded` y luego `Failed`; sin tiempo de inactividad en la lectura del cuerpo | Endurecer el actualizador | Aprobación (change aparte) |
| P-14 | Redactar `docs/sql-client-standards.md` (parámetros, ciclo de vida de la conexión, transacciones, errores, carga masiva, asincronía, qué no se registra) y enlazarlo desde `AGENTS.md` §5 | Decidido en `Q-01` (2026-12-03) | Aprobado; pendiente de ejecutar |
| P-15 | Decidir la nulabilidad de `translate` en `ExecuteReader`, `ExecuteReaderAsync` y `ExecuteReaderCore` de `Dal`: se declara `IDataReaderConverter` no anulable, pero la implementación acepta `null` y usa `DataReaderConverter.GetDefault()` | Hallazgo de `eliminate-test-warnings` (2026-12-03) | Aprobación (cambia un contrato público) |
| P-03 | Eliminar los 30 warnings de los proyectos de pruebas (22 `CS86xx`, 8 `MSTEST0056`) en un change que solo toque pruebas, y actualizar `AGENTS.md` §3 y §8 a «cero warnings» en toda la solución | Decidido en `Q-05` (2026-12-03) | Hecho el 2026-12-03 (change `eliminate-test-warnings`); pendiente de commit, PR y archivado |
| P-04 | Configuración de calidad compartida: `.editorconfig` y, opcionalmente, `Directory.Build.props` con `TreatWarningsAsErrors` en librerías | Hoy no hay analizadores ni formato común | ADR pendiente |
| P-05 | Proyectos de pruebas MSTest para `DataAccess.EfCore` y `DataAccess.Http` | No tienen pruebas (`AGENTS.md` §6) | Aprobación (y, para EF Core, decidir proveedor de pruebas) |
| P-06 | Pruebas de integración de `Dal`/`Logger` contra SQL Server real (Testcontainers o instancia local) | Hoy solo hay `DbDataReader` simulado | ADR pendiente (Testcontainers es dependencia nueva) |
| P-07 | Automatización de UI para `Data.WPF`/`Data.Win` (p. ej. FlaUI) | Hoy el E2E es checklist manual | ADR pendiente (dependencia nueva) |
| P-08 | Migrar los textos de `Data.WPF` (XAML y C#) a un `.resx` neutro en español, sin traducciones, y repetir el checklist manual de UI | Decidido en `Q-03` (2026-12-03) | Aprobado; pendiente de ejecutar |
| P-09 | Mejorar en `IA-Harness` la guía `docs/ia-harness-winforms.md` (versión inicial copiada el 2026-12-03) y registrarla en el prompt de inicialización; crear allí el estándar de SQL cliente tras `P-14` | `Q-01`, `Q-02` | Se hace en el repositorio base |
| P-11 | Evaluar herramientas de contexto y ahorro de tokens (CodeGraph, Graphify, RTK) como parte documentada del Harness | Ya se usan localmente (`.codegraph/`, `graphify-out` en `.gitignore`) pero no están documentadas | Aprobación |

## Bloqueos

- Ninguno para el flujo de trabajo normal.
