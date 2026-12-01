# development_guide.md — Guía de desarrollo

> **Uso (agente):** léela antes de compilar, probar, publicar o preparar el entorno; los comandos exactos resumidos están en `AGENTS.md` §3.
> **Mantenimiento:** actualízala cuando cambie un comando, un requisito o el flujo de publicación; las trampas van a `docs/PITFALLS.md`.

## 1. Requisitos

| Herramienta | Versión | Para qué |
| :--- | :--- | :--- |
| .NET SDK | 10.0.401 o superior de la banda 10.0.4xx (`global.json`, `rollForward: latestFeature`) | Compilar y probar |
| Windows | 10/11 | `Data.Win`, `Data.WPF` y sus pruebas (`net10.0-windows`); DPAPI de `Encryption` |
| PowerShell | 7.x (o Windows PowerShell 5.1) | `tools/Sync-AgentSkills.ps1` |
| Node.js | La que exija el CLI de OpenSpec (verificado con Node 26.13.1) | CLI de OpenSpec |
| OpenSpec CLI | 2.2.0 (`npm install -g @fission-ai/openspec`) | Flujo de specs |
| GitHub CLI (`gh`) | Vigente | PR contra `Dev-NET10` |
| SQL Server local | Opcional | Solo para probar manualmente `Dal`/`Logger` contra una instancia real |

## 2. Estructura

```text
KUtilitiesCore.sln              Solución (14 proyectos de producción + 9 de pruebas)
KUtilitiesCore*/                Un proyecto por carpeta (Encryption en KUtiitiesCore.Encryption/, Logger en KUtilities.Logger/)
KUtilitiesCore*Tests/           Proyectos de pruebas, uno por área
docs/                           Constitución, guías, wiki por proyecto, ADR y ecosistema vivo (MEMORY, PLAN, PITFALLS, WORKLOG)
openspec/                       Specs vivas (specs/) y changes (changes/, changes/archive/)
IA-Specs/skills/                Fuente única de los skills de agentes
IA-Specs/agents*/               Fuente de los subagentes (Claude/Cursor, OpenCode, Codex)
tools/Sync-AgentSkills.ps1      Genera los enlaces de skills y subagentes por agente
.github/workflows/              CI (dotnet.yml) y publicación NuGet (NuGet.yml)
```

## 3. Setup de skills para agentes

Los skills viven solo en `IA-Specs/skills/`; cada agente los lee desde su carpeta mediante enlaces que **no se versionan** (ADR-003). Tras clonar el repositorio:

```powershell
.\tools\Sync-AgentSkills.ps1 -WhatIf   # revisa lo que hará
.\tools\Sync-AgentSkills.ps1           # crea .opencode/skills, .claude/skills, .cursor/skills, .agents/skills y las carpetas agents
```

- Vuelve a ejecutarlo al crear, renombrar o borrar un skill o al actualizar OpenSpec. Es idempotente: una segunda ejecución reporta «sin cambios».
- `-Agents claude, cursor` limita la sincronización a algunos agentes.
- Comprobación: `Get-ChildItem .claude\skills | Select-Object Name, LinkType, Target` debe mostrar un `Junction` por skill hacia `IA-Specs\skills\`.
- En una sesión abierta, recarga los skills (Claude Code: `/reload-skills`; Codex: reinicia la sesión). Codex solo carga `.codex/` si marcas el proyecto como de confianza.

## 4. Configuración local y secretos

- No hay cadenas de conexión ni secretos en el repositorio. Las pruebas de `Dal` usan `localhost` con `IntegratedSecurity=true` sin conectarse realmente (pasan un `DbDataReader` simulado).
- `KUtilitiesCore.GitHubUpdaterTests` lee `GITHUB_TOKEN` del entorno o de un `.env` local (DotNetEnv); el `.env` está ignorado por Git.
- Los archivos locales usan el patrón `*.local.*` / `*.Local.*` (ignorados); las plantillas versionables usan `*.local.example.*`.

## 5. Compilación

```powershell
dotnet build KUtilitiesCore.sln
dotnet build KUtilitiesCore.Dal/KUtilitiesCore.Dal.csproj   # un proyecto
```

La puerta de verificación es **cero warnings** (no hay linter ni analizadores).

## 6. Pruebas

```powershell
dotnet test --solution KUtilitiesCore.sln
dotnet test --project KUtilitiesCore.DataAccessTests
dotnet test --project KUtilitiesCore.DataAccessTests --filter "FullyQualifiedName~WithResultDelegate_RecordStruct_MapsCorrectly"
```

- El SDK 10 con `"test": { "runner": "Microsoft.Testing.Platform" }` exige la sintaxis `--solution`/`--project` (aka.ms/dotnet-test-mtp-error).
- Marco: MSTest 4.5.3 (ADR-002); Moq solo en `DataAccessTests`; `MVVMTests.EventCommandBinder` usa xunit.v3.
- Matriz de pruebas por capa: `AGENTS.md` §6. Trampas de simulación de `DbDataReader`: `docs/PITFALLS.md`.
- `GitHubUpdaterTests.GitHubUpdateServiceTest` llama a la API real de GitHub: falla con 401 sin `GITHUB_TOKEN` válido (preexistente, no es regresión).

## 7. Publicación

- `.github/workflows/NuGet.yml` empaqueta y publica los paquetes `KUtilitiesCore.<Proyecto>` en NuGet.
- **Atención:** los workflows instalan .NET 8 aunque el proyecto ya es net10 (ver `docs/PITFALLS.md`).
- Versionado y notas de versión: por definir (pregunta abierta en `docs/MEMORY.md`).

## 8. Problemas frecuentes

Ver `docs/PITFALLS.md`.
