# Proposal: `eliminate-test-warnings`

> Origen: decisión `Q-05` de `docs/MEMORY.md` y backlog `P-03` de `docs/PLAN.md` (2026-12-03).
> Change único y pequeño; no es una épica. Parte del change archivado `eliminate-build-warnings`, que dejó los proyectos de pruebas fuera de alcance.

## Why

Las librerías compilan sin warnings, pero los proyectos de pruebas arrastran **30** (verificados el 2026-12-03 con `dotnet build KUtilitiesCore.sln --no-incremental`). Por eso la puerta de calidad obliga a comparar totales a mano para detectar un warning nuevo, y ya se coló uno durante `github-updater-private-releases`.

| Proyecto | CS8618 | CS8604 | CS8601 | CS8602 | CS8625 | MSTEST0056 | Total |
|---|---|---|---|---|---|---|---|
| `KUtilitiesCore.DataTests` | 3 | — | 2 | — | — | 8 | 13 |
| `KUtilitiesCore.DataAccessTests` | 5 | 4 | — | 2 | 1 | — | 12 |
| `KUtilitiesCore.GitHubUpdaterTests` | 2 | — | — | — | — | — | 2 |
| `KUtilitiesCore.LoggerTests` | 2 | — | — | — | — | — | 2 |
| `KUtilitiesCore.MVVMTests.EventCommandBinder` | — | 1 | — | — | — | — | 1 |
| **Total** | 12 | 5 | 2 | 2 | 1 | 8 | **30** |

## What Changes

- Se corrigen los 30 warnings **solo en código de pruebas**, resolviendo el flujo real de valores `null` (22) y quitando el argumento de texto de ocho `[TestMethod("…")]` (8). Sin `NoWarn`, `#pragma warning disable`, operador `!` ni inicializadores `= null!`.
- El comportamiento de las pruebas no cambia: mismas pruebas, mismos nombres visibles y mismos resultados. En MSTest 4 ese texto se interpreta como ruta del archivo de origen, no como nombre, así que hoy las ocho pruebas ya se muestran con el nombre de su método.
- La puerta de verificación pasa de «cero warnings en las librerías y no agregar en pruebas» a **cero warnings en toda la solución** (`Debug` y `Release`).
- Se actualiza la documentación que describe la puerta anterior (`AGENTS.md` §3 y §8, `docs/development_guide.md`, `docs/PITFALLS.md`, `docs/MEMORY.md`, `openspec/config.yaml`).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `build-hygiene`: el requisito de compilación sin warnings deja de excluir los proyectos de pruebas, y se agrega el requisito de cómo se alcanzan los cero warnings en ellos.

## Impact

### Proyectos afectados

`KUtilitiesCore.DataTests`, `KUtilitiesCore.DataAccessTests`, `KUtilitiesCore.GitHubUpdaterTests`, `KUtilitiesCore.LoggerTests` y `KUtilitiesCore.MVVMTests.EventCommandBinder`.

### Capas que no se tocan

- **Librerías (14 proyectos):** ya compilan sin warnings; este change no modifica código de producción.
- **`KUtilitiesCore.Data.WinTests`, `Data.WPFTests`, `MVVMTests`:** no emiten warnings.
- **`KUtilitiesCore.Tests`:** declara `Nullable disable` y no emite warnings; no se cambia su configuración.
- **UI (`Data.Win`, `Data.WPF`):** sin cambios, por lo que no hay checklist manual.
- **CI:** no se obliga por compilación (`TreatWarningsAsErrors` queda en `P-04`).

### API pública e incompatibilidades

Ninguna API pública cambia. No afecta a consumidores de los paquetes NuGet ni a implementadores de `DataAccess`. No requiere publicar versión.

### Dependencias

Sin paquetes nuevos ni cambios de versión.

## Fuera de alcance

- Cambiar firmas de las librerías. En particular, `ExecuteReader` declara `IDataReaderConverter translate` como no anulable aunque su implementación acepta `null` y usa el convertidor por defecto; el warning se corrige en la prueba y la incoherencia queda registrada para decidir aparte.
- Habilitar `Nullable` en `KUtilitiesCoreTests`.
- `TreatWarningsAsErrors`, `.editorconfig` o `Directory.Build.props` (`P-04`).
- Refactorizar las pruebas más allá de lo que exige cada warning.
