# MEMORY.md — Memoria del proyecto

> **Uso (agente):** léela al iniciar cada sesión (junto con `PLAN.md` y `PITFALLS.md`); agrega decisiones, hallazgos y preferencias en cuanto aparezcan, y mueve a «Resueltas» las preguntas que el desarrollador conteste.
> **Formato:** entradas breves y fechadas; lo que ya registran el código, el historial de Git o los ADR no se duplica aquí, se enlaza.

## Contexto vigente

- Rama de integración: `Dev-NET10` (la rama principal de PR históricos es `master`). Migración a .NET 10 completa (change `migrate-to-dotnet10`, archivado el 2026-10-02).
- Change de OpenSpec activo: `wpf-import-wizard` (sin archivar; su código ya está fusionado en `Dev-NET10` por el PR #126).
- AI Harness inicializado el 2026-11-30 desde `IA-Harness` (ver `WORKLOG.md`, «Curación del Harness»).

## Decisiones técnicas

| Fecha | Decisión | Dónde |
| :--- | :--- | :--- |
| 2026-11-30 | Pruebas con MSTest + Moq en lugar de xUnit + NSubstitute del Harness | ADR-002 |
| 2026-11-30 | Fuente única de skills `IA-Specs/skills/` con enlaces por agente | ADR-003 |
| 2026-11-30 | Las versiones de los skills del base reemplazan a las copias anteriores de `.agents/skills/` (eran versiones genéricas previas, sin contenido propio del proyecto) | `WORKLOG.md` |
| 2026-12-01 | `GitHubUpdater` 3.0: el token sale de la configuración y se obtiene con `IGitHubTokenProvider` en cada operación (nunca se guarda ni persiste en la biblioteca); `AppUpdateInfo` sin token ni clave literal | `openspec/changes/archive/2026-12-03-github-updater-private-releases` |
| 2026-12-01 | Ningún canal de releases ofrece `Draft`; gana la mayor versión SemVer propia (`SemanticVersion`), no la fecha | `openspec/changes/archive/2026-12-03-github-updater-private-releases` |
| 2026-12-01 | DPAPI en `Encryption` se compila en `net10.0` con `[SupportedOSPlatform("windows")]` (sin `#if` ni TFM `-windows`) | `openspec/changes/archive/2026-12-03-github-updater-private-releases` |
| 2026-12-01 | La suite se publica como `v3.0.0.0`; Encryption y GitHubUpdater juntos | `docs/development_guide.md` §7 |
| 2026-11-30 | Perfil del proyecto: LIB + WPF (componentes de librería) + WinForms + cliente SQL Server; sin API, sin WEB, sin proyecto de BD | `WORKLOG.md` |

## Hallazgos

- Las librerías compilan sin warnings; los 30 warnings de la solución están en proyectos de pruebas (nullable `CS86xx` y `MSTEST0056`).
- Línea base de pruebas (2026-11-30): 225 en total, 223 correctas, 1 omitida, 1 fallida (`GitHubUpdateServiceTest`, 401 sin `GITHUB_TOKEN`, preexistente).
- `Data.WPF` no tiene archivos `.resx`: sus textos de UI no salen de recursos (brecha frente a `docs/ia-harness-wpf.md` §2).

## Preferencias del desarrollador

- Documentación, comentarios, commits y PR en español; asuntos de commit sin acentos (`importacion`, `anadir`).
- Dos commits por change: `feat(<proyecto>)` y `docs(openspec): archivar cambio <nombre> y sincronizar specs`.
- Instalar herramientas globales sin preguntar (p. ej. CLI de OpenSpec): autorizado en la inicialización del Harness.

## Preguntas abiertas

| ID | Pregunta | Estado | Afecta a |
| :--- | :--- | :--- | :--- |
| Q-01 | ¿Se adopta un estándar para el código cliente de SQL Server (`Dal`, `Logger`)? El estándar SQL del Harness trata objetos T-SQL/SSDT, que este repositorio no tiene, y no se copió. | Abierta | `Dal`, `Logger`, `adversarial-review` |
| Q-02 | No hay estándar de WinForms en el repositorio base. ¿Se crea uno en `IA-Harness` o se aplica por analogía `docs/ia-harness-wpf.md`? | Abierta | `Data.Win` |
| Q-03 | ¿Se migran los textos de UI de `Data.WPF` a `.resx` (localización), como exige `docs/ia-harness-wpf.md` §2? | Abierta | `Data.WPF` |
| Q-05 | ¿Se eliminan los 30 warnings de los proyectos de pruebas para que la puerta «cero warnings» aplique a toda la solución? | Abierta | Proyectos de pruebas |
| Q-06 | ¿Política de versionado y notas de versión de los paquetes NuGet? | Abierta | Publicación |
| Q-07 | El change `wpf-import-wizard` está fusionado pero sin archivar. ¿Se archiva? | Abierta | OpenSpec |
| Q-08 | `docs/superpowers/` (planes y specs generados por otro flujo) y `docs/briefs/` (sin versionar): ¿se migran a OpenSpec, se conservan como histórico o se retiran? | Abierta | `docs/` |
| Q-12 | ¿Fuente de publicación de los paquetes (nuget.org o GitHub Packages)? **SUPUESTO:** nuget.org, la que ya usa `NuGet.yml`. | Abierta | Publicación de `v3.0.0.0` |
| Q-11 | ¿Se versiona `.claude/settings.json` (modelo por omisión `sonnet`) o se deja solo local? | Abierta | Claude Code |

## Resueltas

| ID | Respuesta | Fecha |
| :--- | :--- | :--- |
| Q-10 | El desarrollador eliminó el token antiguo en GitHub. El historial no se reescribió: la cadena sigue en commits antiguos, pero ya no es válida. | 2026-12-03 |
| Q-04 | Sí: los workflows usan el SDK de `global.json` (.NET 10) y `dotnet.yml` se dispara también en `Dev-NET10`. | 2026-12-03 |
| Q-09 | Los comandos `.opencode/commands/opsx-*.md` los retiró `openspec update` (OpenSpec 2.x instala solo skills). | 2026-11-30 |

## Checkpoints

- 2026-11-30 — Inicialización del AI Harness (fases 1-9).
