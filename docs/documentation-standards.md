# documentation-standards.md — Estándares de documentación

> **Uso (agente):** léelo antes de documentar código público o de actualizar `docs/`; el skill `update-docs` lo usa como referencia.
> **Mantenimiento:** se actualiza cuando cambia una convención de documentación (registra la decisión en `docs/MEMORY.md`).

## 1. Documentación XML (C#)

Todos los proyectos tienen `GenerateDocumentationFile=True`: un miembro público sin documentar produce un warning y rompe la puerta de verificación. Los comentarios van en **español** y explican el **propósito y el porqué**, no repiten el *qué*.

| Etiqueta | Cuándo |
| :--- | :--- |
| `<summary>` | Siempre, en todo tipo y miembro público o protegido. |
| `<param>` / `<typeparam>` | Por cada parámetro; indica restricciones (nulos, rangos). |
| `<returns>` | Si el método devuelve un valor; di qué significa un valor vacío o `null`. |
| `<exception>` | Por cada excepción que el llamador deba manejar. |
| `<remarks>` | Contratos de comportamiento (propiedad de recursos, hilos, orden de llamadas), decisiones y alternativas rechazadas. |
| `<example>` | En API públicas cuyo uso no sea obvio. |
| `<inheritdoc/>` | En implementaciones de interfaz o sobrescrituras que no cambian el contrato. |

```csharp
/// <summary>
/// Inicia una transacción explícita y la registra en el Unit of Work para que
/// <see cref="SaveChanges"/> y <see cref="Rollback"/> la gobiernen.
/// </summary>
/// <param name="isolationLevel">Nivel de aislamiento; por omisión <see cref="IsolationLevel.ReadCommitted"/>.</param>
/// <returns>La transacción registrada; libérala con <c>using</c> para revertir si no se confirma.</returns>
/// <exception cref="DataAccessException">Si la conexión no se pudo abrir.</exception>
/// <remarks>
/// El Unit of Work nunca abre transacciones implícitas: sin esta llamada, cada operación
/// se ejecuta en autocommit. Se rechazó un <c>CommitAsync</c> porque <c>ITransaction</c>
/// no expone confirmación asíncrona.
/// </remarks>
/// <example>
/// <code>
/// using var tx = unitOfWork.BeginTransaction();
/// context.ExecuteNonQuery("dbo.usp_Save", parameters, tx);
/// unitOfWork.SaveChanges();
/// </code>
/// </example>
public ITransaction BeginTransaction(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)
```

## 2. Objetos SQL

No aplica: el repositorio no contiene objetos T-SQL (solo clientes de SQL Server). Si un change agrega scripts `.sql`, se decide primero su estándar (pregunta abierta en `docs/MEMORY.md`).

## 3. Wiki por proyecto (`docs/KUtilitiesCore.<Proyecto>.md`)

La wiki técnica (`docs/README.md` es el índice) tiene un archivo por proyecto de producción con esta plantilla de cinco secciones; describe solo lo que existe en el código:

```markdown
# KUtilitiesCore.<Proyecto>

## Descripción
Qué problema resuelve y para quién (2-4 líneas). TFM y paquete NuGet.

## Inicio rápido
Ejemplo mínimo y compilable del caso de uso principal.

## API
Tabla de tipos públicos (tipo → responsabilidad) y contratos de comportamiento relevantes.

## Dependencias
Proyectos y paquetes referenciados (con versión) y por qué.

## Reglas
Restricciones de uso, trampas conocidas y decisiones (enlaza a ADR o changes archivados).
```

## 4. Diagramas

Siempre **Mermaid** dentro del Markdown (`flowchart`, `sequenceDiagram`, `classDiagram`, `erDiagram`); nunca imágenes binarias, que no se pueden revisar en un diff.

## 5. Qué documento actualizar según el cambio

| Cambio | Documento |
| :--- | :--- |
| API pública nueva o modificada | XML docs + `docs/KUtilitiesCore.<Proyecto>.md` (sección API) |
| Contrato de comportamiento nuevo (propiedad, hilos, transacciones) | `docs/adr/ARCHITECTURE.md` §4 + spec viva en `openspec/specs/` |
| Proyecto nuevo o dependencia nueva entre proyectos | `docs/adr/ARCHITECTURE.md` §2-3, `docs/README.md`, `AGENTS.md` §1 y §4 |
| Paquete NuGet nuevo o actualizado | `docs/base-standards.md` §2 (si es del stack) + wiki del proyecto (Dependencias) |
| Decisión de arquitectura | ADR en `docs/adr/ARCHITECTURE.md` §6 |
| Comando de build o prueba | `AGENTS.md` §3 + `docs/development_guide.md` |
| Trampa encontrada | `docs/PITFALLS.md` |
| Cierre de una sesión de trabajo | `docs/WORKLOG.md` y `docs/PLAN.md` |
| Skill nuevo, renombrado o borrado | `IA-Specs/skills/` + ejecutar `tools/Sync-AgentSkills.ps1` |
