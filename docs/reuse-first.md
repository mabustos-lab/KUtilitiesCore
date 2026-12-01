# reuse-first.md — Reutilizar antes de construir

> **Uso:** léelo antes de escribir código nuevo en cualquier proyecto de la solución (un helper, una extensión, un comando, un servicio de acceso a datos, de logging, de cifrado o de importación). El objetivo es no duplicar lo que ya existe en KUtilitiesCore ni reinventar lo que ofrece .NET: primero se busca código ya probado y, solo si no existe o no encaja, se construye.
> **Adaptación para KUtilitiesCore (2026-11-30):** el estándar del repositorio base IA-Harness está escrito para *consumidores* de KUtilitiesCore. Aquí KUtilitiesCore es el propio repositorio, así que el paso 1 busca dentro de la solución y la opción C puede ser «agregarlo a KUtilitiesCore» en el proyecto adecuado.
> **Alcance:** no aplica a código trivial de pocas líneas. Si un estándar protegido (`docs/ia-harness-wpf.md`, `docs/base-standards.md`) ya fija la solución, **prevalece el estándar**; si se contradice con esta guía, repórtalo (`AGENTS.md` §2) y no lo edites.

## Proceso (tres pasos, en este orden)

### 1. Busca en la propia solución

1. Abre `docs/README.md` (índice de la wiki), ubica el proyecto por su columna *Propósito* y lee `docs/KUtilitiesCore.<Proyecto>.md`. La wiki declara que **el código prevalece**: confirma el detalle en el código.
2. Busca tipos y miembros existentes por estructura (CodeGraph o Graphify si están disponibles: `codegraph_search`, `codegraph_context`) antes de usar búsqueda de texto.
3. Respeta las particularidades documentadas: los nombres de API con errores ortográficos se usan tal cual (`GetHashServise`, `DPAPIEncryptServise`, `ValidationAtrributesStrings`) y no se «corrigen» sin un change que lo decida (son API pública publicada); `KUtilitiesCore.Dal` mapea por reflexión, así que no es compatible con Native AOT.

**Índice por necesidad** (según la wiki; para el detalle abre su archivo):

| Necesidad | Proyecto | Nota |
| :--- | :--- | :--- |
| Acceso a datos con SP, Unit of Work, mapeo de readers, carga masiva | `Dal` (sobre las abstracciones de `DataAccess`) | Contratos en `docs/adr/ARCHITECTURE.md` §4.1-4.3 |
| Abstracciones: Unit of Work, repositorios, Specification, paginación | `DataAccess` | netstandard2.1, `Nullable disable`; cambiarlo afecta a tres implementaciones (ADR-001) |
| Acceso a datos con EF Core / con una API REST | `DataAccess.EfCore` / `DataAccess.Http` | |
| ViewModels, comandos (`RelayCommand`), enlace de eventos a comandos, contrato de mensajes | `MVVM` | No tiene comando asíncrono (`docs/ia-harness-wpf.md` §3.3) |
| Bus de mensajes en memoria entre ViewModels | `MVVM.Messaging` | |
| Validación, conversión, extensiones, telemetría `IMetrics` | `KUtilitiesCore` | |
| Importar y exportar CSV y Excel | `Data` (+ `Data.Wizard` para la orquestación del asistente) | Contratos en `docs/adr/ARCHITECTURE.md` §4.4 |
| Asistente de importación en WPF / WinForms | `Data.WPF` / `Data.Win` | |
| Cifrado AES/Base64, DPAPI, hash de contraseñas | `Encryption` | DPAPI solo en Windows |
| Logging a archivo, SQL Server o consola | `Logger` | netstandard2.0 |
| Actualización desde releases de GitHub y reporte de issues | `GitHubUpdater` | |

### 2. Revisa alternativas existentes

Si la solución no cubre la necesidad o no encaja, busca en este orden:

1. **Microsoft:** la BCL y `Microsoft.Extensions.*` (Options, Logging, Http.Resilience, Caching, DependencyInjection). Consulta la documentación oficial de .NET 10 (o de netstandard2.x si el proyecto destino es `DataAccess` o `Logger`).
2. **Código abierto:** solo si cumple todo lo siguiente: licencia permisiva (MIT, Apache 2.0 o equivalente), mantenimiento activo, compatible con el TFM del proyecto destino, sin vulnerabilidades conocidas (`dotnet list package --vulnerable`) y pocas dependencias transitivas (cada dependencia nueva la heredan todos los consumidores del paquete NuGet).
3. Un paquete NuGet **nuevo** en cualquier `.csproj` requiere aprobación del desarrollador y su registro (`docs/PLAN.md` y, si es duradero, un ADR).

### 3. Presenta las opciones y deja que el desarrollador elija

No decidas en silencio. Antes de escribir el código, presenta de forma breve:

| Opción | Qué ofrece | Costo o brecha |
| :--- | :--- | :--- |
| A. Código existente en la solución | Proyecto y qué parte cubre (con el archivo de la wiki) | Lo que le falta y si hay que extender su API pública |
| B. Microsoft o código abierto | Paquete, versión, licencia y estado de mantenimiento | Paquete nuevo = requiere aprobación; dependencias que hereda el consumidor |
| C. Crear desde cero | En qué proyecto vive y por qué no sirven A ni B | Código y API pública que se mantienen; lo cubren pruebas propias (TDD) |

- Marca una opción como **recomendada** y di por qué. Si hay una herramienta de preguntas (`AskUserQuestion`), úsala con A, B y C.
- Sin el desarrollador presente: usa A cuando cubre la necesidad; si no, la solución de Microsoft que no agregue paquetes; nunca agregues un paquete nuevo ni crees una API pública nueva sin decirlo, y deja la decisión marcada como **SUPUESTO**.
- Si eliges C y el componente es genérico, colócalo en el proyecto de menor nivel que lo pueda alojar sin dependencias nuevas (p. ej. `KUtilitiesCore` antes que `Dal`), respetando las reglas de dependencia de `docs/adr/ARCHITECTURE.md` §3.

## Dónde se registra la decisión

- En un change de OpenSpec: una sección **Reutilización** en `design.md`, una línea por componente (opción elegida y motivo).
- Si agrega un paquete o un proyecto: un ADR en `docs/adr/ARCHITECTURE.md`.
- En una tarea sin change: en el commit y en `docs/WORKLOG.md`.
- Un hallazgo duradero (por ejemplo, «`MVVM` ya cubre X») va a `docs/MEMORY.md`.
