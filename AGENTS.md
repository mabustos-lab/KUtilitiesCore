# AGENTS.md — KUtilitiesCore

> Instrucción común y canónica para todos los agentes (OpenCode, Claude Code, Cursor, Codex). Constitución completa: `docs/base-standards.md`.

## 1. Propósito y Stack

Suite de **librerías de clases .NET 10** publicadas como paquetes NuGet (`KUtilitiesCore.<Proyecto>`): validación, cifrado, MVVM, acceso a datos, importación/exportación, logging y actualización. Sin aplicación, sin API HTTP y sin proyecto de base de datos. Arquitectura: `docs/adr/ARCHITECTURE.md`; wiki por proyecto: `docs/README.md`.

| Proyecto | Carpeta | TFM | Responsabilidad |
|---|---|---|---|
| `KUtilitiesCore` | `KUtilitiesCore/` | net10.0 | Validación, conversión, extensiones, telemetría |
| `Encryption` | `KUtiitiesCore.Encryption/` (triple «i») | net10.0 | AES, Base64, DPAPI (Windows), hash |
| `Logger` | `KUtilities.Logger/` | netstandard2.0 | Logging a archivo, SQL Server, consola |
| `MVVM` / `MVVM.Messaging` | `KUtilitiesCore.MVVM*/` | net10.0 | Comandos, ViewModels, bus de mensajes |
| `Data` / `Data.Wizard` | `KUtilitiesCore.Data*/` | net10.0 | CSV/Excel (ClosedXML) y orquestación del asistente |
| `Data.Win` / `Data.WPF` | `KUtilitiesCore.Data.Win/`, `.Data.WPF/` | net10.0-windows | Asistente de importación en WinForms / WPF |
| `DataAccess` | `KUtilitiesCore.DataAccess/` | netstandard2.1 | Abstracciones: UoW, Specification, paginación |
| `Dal` / `DataAccess.EfCore` / `DataAccess.Http` | `KUtilitiesCore.Dal/`, `.DataAccess.*/` | net10.0 | SQL Server (ADO.NET) / EF Core 10 / REST con Polly |
| `GitHubUpdater` | `KUtilitiesCore.GitHubUpdater/` | net10.0 | Actualización desde releases de GitHub |

Pruebas: 9 proyectos `*Tests` en la raíz (MSTest 4.5.3; `MVVMTests.EventCommandBinder` usa xunit.v3). Sin base de datos en producción propia: `Dal`/`Logger` se conectan al SQL Server del consumidor.

## 2. Reglas Innegociables

1. **Idioma — solo inglés:** código, configuración, scripts, ramas y nombres/descripciones de pruebas. **Solo español:** comentarios y XML docs, mensajes de excepción y de log, documentación (`docs/`, README, ADR, artefactos de OpenSpec), commits y PR (asunto sin acentos). Textos de UI desde `.resx`.
2. **Estándares de Microsoft y tipado estricto:** sin `dynamic` ni `object` como contrato; respeta el `Nullable` de cada proyecto (`disable` en `DataAccess` y `DataAccess.Http`).
3. **Diseño:** SOLID, DRY, KISS, YAGNI, nombres claros; sin `InternalsVisibleTo`. A la tercera repetición de un patrón, resáltalo y propón la extracción como tarea aparte.
4. **Pasos pequeños e incrementales:** termina y verifica un paso antes de empezar el siguiente; nada de refactorizaciones oportunistas.
5. **TDD:** prueba que falla primero, para funcionalidades nuevas y para bugs (§6).
6. **Git:** ramas `feature/<change>` o `fix/<change>` desde `Dev-NET10`; nunca push forzado; nunca secretos ni artefactos generados.
7. **Commits semánticos:** `tipo(ámbito): descripcion en minusculas` (`feat`, `fix`, `build`, `docs`; ámbito = proyecto u `openspec`). Dos commits por change: `feat(<proyecto>)` y `docs(openspec): archivar cambio <nombre> y sincronizar specs`. PR con `gh` contra `Dev-NET10`.
8. **Spec Driven Development con OpenSpec** y **rebanada vertical** como unidad de entrega (`docs/base-standards.md` §6).
9. **Cuestiona las suposiciones:** marca lo inferido como **SUPUESTO**; ante huecos o contradicciones, detente y pregunta.
10. **Reutiliza antes de construir:** `docs/reuse-first.md`. Dependencias nuevas solo con aprobación.
11. Detalle y jerarquía de fuentes: `docs/base-standards.md`. Reglas exclusivas de Claude Code: `.claude/rules/`.

## 3. Comandos Operativos y Verificación

```powershell
dotnet build KUtilitiesCore.sln
dotnet test --solution KUtilitiesCore.sln
dotnet test --project KUtilitiesCore.DataAccessTests
dotnet test --project KUtilitiesCore.DataAccessTests --filter "FullyQualifiedName~WithResultDelegate_RecordStruct_MapsCorrectly"
.\tools\Sync-AgentSkills.ps1          # tras clonar o al cambiar IA-Specs/skills
```

- SDK fijado por `global.json` (10.0.401, `latestFeature`, runner Microsoft.Testing.Platform): usa `--solution`/`--project`.
- No hay linter, formateador ni analizadores: la puerta es **cero warnings en toda la solución**, en `Debug` y `Release` (compila con `--no-incremental` para verificarlo).
- Detalle, publicación y entorno: `docs/development_guide.md`.

## 4. Límites Arquitectónicos

| Capa | Puede depender de |
|---|---|
| `DataAccess` (abstracciones) | — (ninguno) |
| `Dal`, `DataAccess.EfCore`, `DataAccess.Http` | `DataAccess` (+ `Dal`: `KUtilitiesCore`, `Encryption`, `Logger`); nunca entre sí |
| `Data` → `Data.Wizard` | `KUtilitiesCore` / `Data`; sin WinForms ni WPF |
| `Data.Win`, `Data.WPF` | `Data`, `Data.Wizard` (+ `Data.WPF`: `MVVM`); `Data.WPF` sin Windows Forms |
| `KUtilitiesCore`, `MVVM`, `GitHubUpdater` | `Encryption` / `KUtilitiesCore` según `docs/adr/ARCHITECTURE.md` §3 |

- Contratos de comportamiento vigentes (Dal, UoW, hooks, importación): `docs/adr/ARCHITECTURE.md` §4. Un cambio en `DataAccess` afecta a tres implementaciones y a consumidores externos.
- **Archivos protegidos:** `global.json`, `*.csproj` (versiones de paquetes), `.github/workflows/`, `openspec/specs/` (solo vía archive/sync), `docs/adr/ARCHITECTURE.md` (ADR para proyectos, dependencias o límites nuevos; los contratos de §4, con aprobación del desarrollador registrada en `WORKLOG.md`).
- **Skills:** fuente única `IA-Specs/skills/<skill>/SKILL.md`; las carpetas `.opencode/skills/`, `.claude/skills/`, `.cursor/skills/` y `.agents/skills/` solo contienen enlaces generados (no se editan ni versionan). Subagentes: `IA-Specs/agents/` (Claude Code y Cursor), con sus pares `IA-Specs/agents-opencode/` e `IA-Specs/agents-codex/`: al editar uno se actualizan los otros. Cuando una petición coincide con un skill, carga su `SKILL.md` (y los archivos que cite) antes de continuar; al crear, renombrar o borrar un skill, ejecuta `tools/Sync-AgentSkills.ps1`.
- **Secretos:** nunca en el repositorio; tokens de pruebas en variables de entorno o `.env` local (ignorado). Configuración de los consumidores: fuera de este repositorio.

## 5. Reglas Estrictas para la Base de Datos

No aplica: el proyecto no tiene objetos de base de datos (sin `.sqlproj` ni scripts `.sql`). `Dal`, `Logger` y `DataAccess.EfCore` son **clientes** de SQL Server; su código cliente sigue los contratos de `docs/adr/ARCHITECTURE.md` §4 y el estándar `docs/sql-client-standards.md` (parámetros, conexión, transacciones, errores, carga masiva, asincronía y qué no se registra).

## 6. Estrategia de Testing

| Capa | Unitaria | Integración | E2E | Rendimiento / smoke |
|---|---|---|---|---|
| `KUtilitiesCore`, `Encryption`, `Logger`, `GitHubUpdater` | Existe (MSTest) | `GitHubUpdaterTests` corre sin red con un manejador HTTP falso; integración opcional contra un repo real con `KUTILS_IT_*` (`Inconclusive` si faltan); `SqlLogger` con integración opcional contra SQL Server real (`KUTILS_IT_SQL_CONNECTION`; `docs/development_guide.md` §4) | No aplica | No existe |
| `DataAccess`, `Dal` | Existe (MSTest + Moq; `DbDataReader` simulado) | Opcional contra SQL Server real solo para la carga masiva de `Dal` (`KUTILS_IT_SQL_CONNECTION`; `Inconclusive` si falta; `docs/development_guide.md` §4); el resto, propuesta en `docs/PLAN.md` | No aplica | No existe |
| `DataAccess.EfCore`, `DataAccess.Http` | **No existe** (ningún proyecto de pruebas los referencia; propuesta en `docs/PLAN.md`) | No existe | No aplica | No existe |
| `MVVM`, `MVVM.Messaging` | Existe (MSTest; `EventCommandBinder` con xunit.v3) | — | No aplica | No existe |
| `Data`, `Data.Wizard` | Existe (`DataTests`) | Archivos CSV/Excel de prueba | No aplica | No existe |
| `Data.Win`, `Data.WPF` | Existe (`Data.WinTests`, `Data.WPFTests`, Windows) | — | **Checklist manual** que redacta el agente y ejecuta el desarrollador | No existe |

- TDD obligatorio en todas las capas con infraestructura; el primer change que toque `DataAccess.EfCore` o `DataAccess.Http` crea antes su proyecto de pruebas MSTest (primera tarea). Marco: MSTest; dobles con Moq o manuales (ADR-002). Sin `InternalsVisibleTo`.
- Nunca se sustituye SQL Server por SQLite ni proveedores en memoria para probar comportamiento de `Dal`.
- Cubre casos límite: concurrencia, rutas de error, colecciones vacías y grandes volúmenes. Trampas de simulación: `docs/PITFALLS.md`.

## 7. Protocolo del Ecosistema `docs/`

- **Al iniciar sesión:** lee `docs/MEMORY.md`, `docs/PLAN.md` y `docs/PITFALLS.md`.
- **Al cerrar sesión:** agrega una entrada a `docs/WORKLOG.md` y actualiza `docs/PLAN.md`.

| Archivo | Cuándo leer | Cuándo actualizar |
|---|---|---|
| `docs/base-standards.md` | Siempre antes de codificar | Solo por decisión del desarrollador |
| `docs/adr/ARCHITECTURE.md` | Antes de tocar límites o contratos | Proyecto/dependencia nueva, contrato nuevo, ADR |
| `docs/development_guide.md` | Antes de compilar, probar o publicar | Cambia un comando o requisito |
| `docs/documentation-standards.md` | Antes de documentar | Cambia una convención de docs |
| `docs/reuse-first.md` | Antes de escribir código nuevo | Hallazgo de reutilización duradero |
| `docs/ia-harness-wpf.md` | Antes de tocar `Data.WPF` | Decisión del desarrollador |
| `docs/ia-harness-winforms.md` | Antes de tocar `Data.Win` | Decisión del desarrollador |
| `docs/sql-client-standards.md` | Antes de tocar código cliente de SQL Server | Decisión del desarrollador |
| `docs/openspec-tasks-mandatory-steps.md` | Al crear o editar `tasks.md` | Decisión del desarrollador |
| `openspec/config.yaml` | Al proponer o aplicar un change | Cambian reglas del flujo |
| `docs/README.md` + `docs/KUtilitiesCore.*.md` | Para entender un proyecto | API pública nueva o modificada |
| `docs/MEMORY.md` / `PLAN.md` / `PITFALLS.md` / `WORKLOG.md` | Al iniciar sesión | Decisiones, tareas, trampas, cierre |

## 8. Definición de Terminado (DoD)

- [ ] `dotnet build KUtilitiesCore.sln` sin errores ni warnings.
- [ ] Pruebas del módulo en verde (`dotnet test --project ...`) y suite completa sin regresiones.
- [ ] Contratos vivos actualizados: specs de OpenSpec, `docs/adr/ARCHITECTURE.md` §4 y wiki del proyecto.
- [ ] XML docs en español en todo miembro público nuevo o modificado.
- [ ] Checklist manual de UI registrado si el change toca `Data.Win` o `Data.WPF`.
- [ ] `docs/WORKLOG.md` y, si aplica, `docs/PITFALLS.md` actualizados.
- [ ] Si el cambio toca `IA-Specs/skills/`: `tools/Sync-AgentSkills.ps1` sin advertencias ni pendientes.
- [ ] Cambio limitado al paso actual, con commit semántico.
