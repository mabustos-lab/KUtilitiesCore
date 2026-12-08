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
- `KUtilitiesCore.GitHubUpdaterTests` usa un manejador HTTP falso y no necesita secretos. Solo las pruebas de integración **opcionales** contra un repositorio real leen estas variables del entorno o de un `.env` local (DotNetEnv; el `.env` está ignorado por Git). Si falta alguna, la prueba termina como `Inconclusive`:

  | Variable | Uso |
  |---|---|
  | `KUTILS_IT_GITHUB_TOKEN` | Token *fine-grained* de solo lectura (Contents: read) del repositorio |
  | `KUTILS_IT_OWNER` | Propietario del repositorio |
  | `KUTILS_IT_REPO` | Nombre del repositorio |
  | `KUTILS_IT_ASSET_PATTERN` | Patrón del asset a descargar (por ejemplo, `*.msi`); la release debe publicar `SHA256SUMS.txt` |
  | `UpdateChannel` | Opcional: filtro de texto de canal para `GitHubUpdateServiceTests` |

  Plantilla: copia `KUtilitiesCore.GitHubUpdaterTests/.env.example` a `.env` y completa el token en la copia; **nunca** en el archivo versionado.
- Las pruebas de integración **opcionales** de la carga masiva de `Dal` (`BulkOperationsServiceIntegrationTests`) leen `KUTILS_IT_SQL_CONNECTION` solo del entorno (no de `.env`): una cadena de conexión completa a una base de pruebas con permiso para crear tablas. Cada prueba crea y borra su tabla `dbo.BulkIt_<guid>`. Sin la variable quedan `Inconclusive`, también en la CI. Ejemplo con el SQL Server local:

  ```powershell
  $env:KUTILS_IT_SQL_CONNECTION = "Server=localhost;Database=tempdb;Integrated Security=true;TrustServerCertificate=true"
  dotnet test --project KUtilitiesCore.DataAccessTests --filter "FullyQualifiedName~BulkOperationsServiceIntegrationTests"
  ```
- La misma variable activa las pruebas de integración de `SqlLogger` (`SqlLoggerIntegrationTests`, en `KUtilitiesCore.LoggerTests`). Cada prueba crea y borra sus tablas; una de ellas crea y borra además una base `LogItDb_<guid>` y queda `Inconclusive` si el usuario no puede crear bases. `Log_WithUnreachableServer_DoesNotThrow` se ejecuta sin la variable.
- Los archivos locales usan el patrón `*.local.*` / `*.Local.*` (ignorados); las plantillas versionables usan `*.local.example.*`.

## 5. Compilación

```powershell
dotnet build KUtilitiesCore.sln
dotnet build KUtilitiesCore.Dal/KUtilitiesCore.Dal.csproj   # un proyecto
```

La puerta de verificación es **cero warnings en toda la solución**, librerías y pruebas, en `Debug` y `Release` (no hay linter ni analizadores). Verifícalo con `--no-incremental`: un build incremental puede ocultar warnings.

## 6. Pruebas

```powershell
dotnet test --solution KUtilitiesCore.sln
dotnet test --project KUtilitiesCore.DataAccessTests
dotnet test --project KUtilitiesCore.DataAccessTests --filter "FullyQualifiedName~WithResultDelegate_RecordStruct_MapsCorrectly"
```

- El SDK 10 con `"test": { "runner": "Microsoft.Testing.Platform" }` exige la sintaxis `--solution`/`--project` (aka.ms/dotnet-test-mtp-error).
- Marco: MSTest 4.5.3 (ADR-002); Moq solo en `DataAccessTests`; `MVVMTests.EventCommandBinder` usa xunit.v3.
- Matriz de pruebas por capa: `AGENTS.md` §6. Trampas de simulación de `DbDataReader`: `docs/PITFALLS.md`.
- `GitHubUpdaterTests` corre sin red (manejador HTTP falso). `GitHubUpdateServiceTests` y `PrivateRepositoryIntegrationTests` son de integración opcional (`KUTILS_IT_*`, ver §4) y quedan `Inconclusive` sin esas variables. Para ejecutarlas contra un repositorio privado real:

  ```powershell
  $env:KUTILS_IT_GITHUB_TOKEN = "<token de solo lectura>"
  $env:KUTILS_IT_OWNER = "<propietario>"; $env:KUTILS_IT_REPO = "<repositorio>"; $env:KUTILS_IT_ASSET_PATTERN = "*.msi"
  dotnet test --project KUtilitiesCore.GitHubUpdaterTests --filter "FullyQualifiedName~PrivateRepositoryIntegrationTests"
  ```
- Las pruebas de DPAPI (`DpapiEncryptionServiceTests`, `EncryptedFileTokenProviderTests`) usan `[OSCondition]`: solo corren en Windows.

## 7. Publicación

- `.github/workflows/NuGet.yml` empaqueta y publica los paquetes `KUtilitiesCore.<Proyecto>` en NuGet.
- Los workflows instalan el SDK de `global.json` (.NET 10). `dotnet.yml` compila y prueba la solución en `push` y PR contra `master` y `Dev-NET10`.
- `v3.0.0` (change `github-updater-private-releases`): `NuGet.yml` publica toda la suite con la versión del tag. `KUtilitiesCore.GitHubUpdater` depende de `KUtilitiesCore.Encryption >= 3.0.0.0`, así que **Encryption y GitHubUpdater se publican juntos**.
- Camino normal: etiquetar `v3.0.0` después de fusionar en `master`. Camino manual alternativo (solo el desarrollador): `dotnet pack` de `KUtiitiesCore.Encryption` y `KUtilitiesCore.GitHubUpdater` con `-c Release /p:Version=3.0.0 -o ./nupkgs` y `dotnet nuget push` a nuget.org (`Q-12`, resuelta).
- **Versionado (`Q-06`):** SemVer de tres partes, `vMAYOR.MENOR.PARCHE`; prelanzamientos como `v3.1.0-rc.1`. Una sola versión para toda la suite. MAYOR para cambios incompatibles, MENOR para funcionalidad compatible, PARCHE para correcciones.
- **Notas de versión:** las genera GitHub a partir de los PR; en cada versión mayor se añade a mano una sección «Cambios incompatibles y migración».

## 8. Problemas frecuentes

Ver `docs/PITFALLS.md`.
