---
name: show-spec-working
description: Úsala cuando el usuario pida "muéstrame X", "demo de X", "show me X", "demo X", "walk me through X", "cómo funciona X" o una demostración ejecutable de una spec, change o funcionalidad de las librerías KUtilitiesCore.
author: LIDR.co (adaptado para KUtilitiesCore)
version: 1.1.0
---

# show-spec-working Skill

Demuestra una spec de forma **ejecutable**. KUtilitiesCore es un conjunto de librerías (sin API HTTP ni web), así que la demostración se hace con **pruebas reales**, un **fragmento de uso ejecutable** y, si toca UI de librería (`Data.WPF`/`Data.Win`), un **checklist manual** que ejecuta el desarrollador.

Si el usuario no da contexto explícito, usa la spec o el change en el que se está trabajando en esta sesión. Termina siempre informando el resultado en el chat.

## Frases que lo activan (alta prioridad)

`muéstrame X`, `demo de X`, `show me X`, `demo X`, `walk me through X`, `show X working`, `cómo funciona X`, `demuestra que X funciona`. Ejecuta la demostración directamente; no te quedes en un resumen.

## Entradas

- Contexto opcional: nombre del change (`openspec/changes/<id>/`), capability (`openspec/specs/<capability>/`), proyecto o tipo público (p. ej. `DaoUnitOfWork.BeginTransaction`).
- Si falta, infiérelo del change activo o de la rama actual.

## Flujo

### Paso 1 — Resuelve la spec y sus escenarios

1. Lee la spec o el change y lista los escenarios (GIVEN/WHEN/THEN) que vas a demostrar.
2. Ubica el proyecto y la wiki (`docs/KUtilitiesCore.<Proyecto>.md`) y el proyecto de pruebas que lo cubre (`AGENTS.md` §6).
3. Determina la modalidad: `library` (solo API de librería), `ui` (toca `Data.WPF`/`Data.Win`) o `mixed`.

### Paso 2 — Demostración con pruebas (siempre)

1. Mapea cada escenario a una o más pruebas existentes (busca por nombre de método o tipo). Si un escenario no tiene prueba, dilo: es un hueco, no lo cubras con una demostración inventada.
2. Ejecútalas con filtro, por ejemplo:
   ```powershell
   dotnet test --project KUtilitiesCore.DataAccessTests --filter "FullyQualifiedName~BeginTransaction"
   ```
3. Muestra, por escenario, la prueba, su resultado y la aserción clave que demuestra el comportamiento.

### Paso 3 — Fragmento de uso (cuando ayude a entender la API)

1. Muestra un ejemplo mínimo de consumo tomado del `<example>` de la XML doc o de la wiki del proyecto.
2. Si quieres ejecutarlo, hazlo **fuera del repositorio** (carpeta temporal o scratchpad, p. ej. `dotnet new console` con `ProjectReference` al proyecto) y bórralo al terminar; nunca agregues proyectos de demostración a la solución.
3. Si necesita SQL Server, un token o red (`Dal`, `Logger`, `GitHubUpdater`), no lo ejecutes sin confirmación: muéstralo y explica qué haría.

### Paso 4 — Checklist manual de UI (modalidad `ui` o `mixed`)

1. Redacta un checklist numerado para el desarrollador: cómo abrir la ventana (aplicación consumidora o prueba que la instancia), acciones paso a paso y resultado esperado por escenario, incluidos los casos de error.
2. Pide al desarrollador que lo ejecute y reporte cada paso; no lo marques como aprobado sin su confirmación.

## Contrato de cierre

Mensaje final en el chat:

```markdown
Demo de la spec: <spec/change>

Pruebas ejecutadas:
- <escenario> → <prueba> : APROBADA / FALLIDA (<aserción clave>)

Fragmento de uso:
- <mostrado / ejecutado en carpeta temporal / no aplica>

Checklist manual de UI:
- <entregado al desarrollador / resultados reportados / no aplica>

Huecos:
- <escenarios sin prueba o pendientes>
```
