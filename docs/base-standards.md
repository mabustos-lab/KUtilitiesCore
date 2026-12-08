# base-standards.md — Constitución de KUtilitiesCore

> **Uso (agente):** léela al iniciar cualquier tarea de código o documentación; es la fuente única de las reglas transversales y prevalece sobre las guías de dominio. No incrustes aquí el detalle de una guía: enlázala.
> **Mantenimiento:** se actualiza solo por decisión del desarrollador (registrada en `docs/MEMORY.md` o en un ADR de `docs/adr/ARCHITECTURE.md`).

## 1. Propósito

KUtilitiesCore es una suite de librerías .NET reutilizables publicadas como paquetes NuGet. Toda regla de este documento persigue tres cosas: contratos públicos estables y documentados, cambios pequeños verificables y cero sorpresas para los consumidores de los paquetes.

## 2. Stack y versiones (verificado en los `.csproj` el 2026-11-30)

| Elemento | Versión / valor |
| :--- | :--- |
| SDK | .NET 10, fijado por `global.json` (`10.0.401`, `rollForward: latestFeature`, runner de pruebas `Microsoft.Testing.Platform`) |
| TFM | `net10.0`; `net10.0-windows` en `Data.Win` y `Data.WPF`; `netstandard2.1` en `DataAccess`; `netstandard2.0` en `Logger` |
| Lenguaje | C# con `Nullable enable`, salvo `DataAccess`, `DataAccess.Http` (y el proyecto de pruebas `KUtilitiesCoreTests`), que usan `Nullable disable` |
| Datos | `Microsoft.Data.SqlClient` 7.1.2, EF Core 10.0.12, ClosedXML 0.105.1 |
| HTTP | `Microsoft.Extensions.Http.Polly` 11.0.0 |
| Pruebas | MSTest 4.5.3, `Microsoft.NET.Test.Sdk` 18.12.0, Moq 4.21.0 (solo `DataAccessTests`), xunit.v3 4.0.3 (solo `MVVMTests.EventCommandBinder`) — ver ADR-002 |
| Paquetes | Cada `.csproj` fija sus versiones (no hay `Directory.Build.props` ni `Directory.Packages.props`); todos generan documentación XML |

## 3. Idioma

| Elemento | Idioma | Ejemplo |
| :--- | :--- | :--- |
| Identificadores (tipos, miembros, variables), configuración, scripts, ramas | Inglés | `DaoUnitOfWork.BeginTransaction`, `feature/dal-explicit-transactions` |
| Nombres y descripciones de pruebas | Inglés | `WithResultDelegate_RecordStruct_MapsCorrectly` |
| Comentarios y documentación XML (`///`) | Español | `/// <summary>Registra la transacción en el Unit of Work.</summary>` |
| Mensajes de excepción y de log | Español | `throw new DataAccessException("La transacción pertenece a otra conexión.")` |
| Documentación (`docs/`, README, ADR, artefactos de OpenSpec) | Español | `docs/adr/ARCHITECTURE.md` |
| Commits y PR | Español, **sin acentos en el asunto** | `feat(KUtilitiesCore.Dal): anadir transacciones explicitas` |
| Textos de UI (WPF/WinForms) | Desde recursos (`.resx`) | ver `docs/ia-harness-wpf.md` §2 |

## 4. Principios de diseño

- **SOLID primero:** las funcionalidades nuevas encajan en las capas existentes (interfaces de `DataAccess` → implementaciones `Dal`/`EfCore`/`Http`).
- **DRY, KISS y tipos pequeños:** preferir tipos enfocados y patrones existentes (estrategia `IMappingStrategy`, builder fluido `DataReaderConverter`).
- **Tipado estricto:** sin `dynamic` ni `object` como contrato público; respetar la configuración `Nullable` de cada proyecto.
- **Sin `InternalsVisibleTo`:** lo interno se prueba a través de la API pública.
- **Reutilizar antes de construir:** `docs/reuse-first.md`.

## 5. Principios de trabajo

| Principio | Regla |
| :--- | :--- |
| Pasos pequeños | Termina y verifica un paso antes de empezar el siguiente. |
| TDD | Prueba que falla primero, para funcionalidades nuevas y para bugs (MSTest; ver `AGENTS.md` §6). |
| Seguridad de tipos | Todo el código tipado; contratos explícitos. |
| Nombres claros | Estándares de Microsoft: prefijo `I` en interfaces, `PascalCase` en públicos, `_camelCase` en campos privados. |
| Cambios incrementales | Nada de refactorizaciones grandes oportunistas; solo lo que la tarea necesita. |
| Cuestionar suposiciones | Lo inferido se marca **SUPUESTO**; ante huecos o contradicciones, detente y pregunta. |
| Detección de patrones | A la tercera repetición, resáltala y propón la extracción como tarea aparte. |

## 6. Flujo de trabajo: OpenSpec + Git + TDD con rebanada vertical

1. **Especificar:** `openspec-propose` crea `proposal.md`, `design.md`, specs y `tasks.md` (reglas en `openspec/config.yaml` y `docs/openspec-tasks-mandatory-steps.md`). Contrato antes que implementación.
2. **Rama:** `feature/<change>` o `fix/<change>` desde la rama de integración `Dev-NET10` (paso 0 de `tasks.md`).
3. **Aplicar:** `openspec-apply-change`, una tarea a la vez, con TDD en las capas afectadas. La **rebanada vertical** es la unidad de entrega: el change cruza todas las capas que toca (abstracción → implementación → UI → pruebas → docs) y se prueba de punta a punta.
4. **Revisar:** `adversarial-review` en una sesión distinta a la que implementó.
5. **Archivar:** `openspec-archive-change` solo con la DoD de `AGENTS.md` §8 cumplida.
6. **Commits:** dos por change — `feat(<proyecto>)` con implementación, pruebas y docs, y luego `docs(openspec): archivar cambio <nombre> y sincronizar specs`. Nunca se mezclan.
7. **PR:** con `gh`, base `Dev-NET10`, título `tipo: descripcion (<change>)` y cuerpo en español con secciones Resumen, Contrato/comportamiento, Pruebas y Documentación.

**Regla post-apply:** una petición de cambio que llega entre `apply` y `archive` se trata primero como actualización de los artefactos de OpenSpec (specs, escenarios y `tasks.md`, dentro de la sección que corresponda, no como tarea «bugfix» suelta); después se implementa y se vuelve a verificar.

## 7. Reglas de calidad

- **Puerta de verificación:** compilación sin warnings (no hay linter ni analizadores configurados) y pruebas del módulo en verde.
- Documentación XML en todo miembro público, explicando el *porqué*; `<example>` cuando el uso no sea obvio (`docs/documentation-standards.md`).
- Nunca se versionan secretos, `.env` ni artefactos generados; nunca push forzado.

## 8. Jerarquía de fuentes

Ante un conflicto, prevalece en este orden:

1. Seguridad (secretos, datos de usuarios, cambios destructivos).
2. Diseño y specs aprobadas (`openspec/specs/`, changes aprobados, ADR).
3. `AGENTS.md` y esta constitución.
4. Guías de dominio (`docs/ia-harness-wpf.md`, `docs/ia-harness-winforms.md`, `docs/sql-client-standards.md`, `docs/reuse-first.md`, `docs/openspec-tasks-mandatory-steps.md`, `docs/development_guide.md`).
5. Contratos vivos (`docs/adr/ARCHITECTURE.md` §4, wiki `docs/KUtilitiesCore.*.md`).
