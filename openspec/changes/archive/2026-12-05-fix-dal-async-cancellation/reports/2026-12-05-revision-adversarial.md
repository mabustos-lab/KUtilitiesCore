# Revisión adversarial — `fix-dal-async-cancellation` (2026-12-05)

- **Alcance:** change `fix-dal-async-cancellation` (`P-17`), rama `fix/fix-dal-async-cancellation`, PR 143 contra `Dev-NET10`.
- **Fuentes:** proposal, design, specs `dal-async-cancellation` y `dal-context-extensions`, tasks y reporte del paso N+1; diff completo contra `Dev-NET10`; `AGENTS.md`, `docs/PITFALLS.md`, `docs/adr/ARCHITECTURE.md`, `docs/sql-client-standards.md`; skill `mutation-testing`.
- **Veredicto:** aprobado con brechas. Sin bloqueantes ni hallazgos mayores. El desarrollador decidió archivar y dejar los menores como seguimiento.

## Verificación

- `dotnet build KUtilitiesCore.sln --no-incremental -c Release`: 0 warnings, 0 errores.
- `openspec validate fix-dal-async-cancellation --strict`: válido.
- `dotnet test --project KUtilitiesCore.DataAccessTests --filter "FullyQualifiedName~Cancellation"`: sin `KUTILS_IT_SQL_CONNECTION`, 13 correctas y 9 omitidas; con SQL Server local, 22 de 22 correctas.

## Alineación con la spec

- D1 y D3: el filtro `catch (DbException ex) when (IsExecutionCanceled(...))` va antes del envoltorio en los cuatro métodos; lanza `OperationCanceledException` con el mensaje, el token y la `InnerException`; el `finally` sigue devolviendo el comando al pool.
- D2: `IsExecutionCanceled` decide cancelación si el token está cancelado y ningún `SqlError` tiene `Number != 0 && Class >= 11`. Una excepción dentro del filtro se trata como `false` (falla cerrado).
- D4: la cancelación se registra con `LogDebug`, con el texto SQL y sin valores de parámetros.
- Sin firmas nuevas, sin paquetes nuevos, sin tocar `DataAccess`.

## Hallazgos (todos menores)

| # | Área | Hallazgo | Seguimiento |
|---|---|---|---|
| 1 | Pruebas | La CI no comprueba que un error del servidor no se oculte como cancelación: el mutante que quita la comprobación de `SqlException` solo lo detecta la integración opcional | `P-24` (a) |
| 2 | Pruebas | Límites del criterio sin prueba: `Number != 0` → `> 0`, `Class >= 11` → `> 11` y `Any` → `All` sobreviven incluso con SQL Server (tiempo de espera `-2`, lote mixto `PRINT` + `THROW`) | `P-24` (b) |
| 3 | Pruebas | El registro `Debug` frente a `Error` solo se prueba en `ScalarAsync` | `P-24` (c) |
| 4 | Pruebas | `GetPublishedServerNameAsync` sin prueba de cancelación durante la ejecución | `P-24` (d) |
| 5 | Código (previo) | `ExecuteReaderAsync` hace `await` sin `ConfigureAwait(false)` | `P-25` |
| 6 | Documentación | El nuevo contrato también obliga a quien implemente o decore `ISqlExecutorContext` o `IDaoContext` fuera de la librería | Notas de la versión (`PLAN.md`) |
| 7 | Documentación | `PITFALLS.md` no nombraba la excepción de la cancelación previa; la fila `P-17` de `PLAN.md` estaba desactualizada | Corregido al archivar |

## Preguntas

- `Q-13`: dependencia del contrato respecto de la versión de SqlClient.
- `Q-14`: §4.7 de `ARCHITECTURE.md` añadida sin ADR.

Riesgos revisados y descartados o ya documentados: comando devuelto al pool tras la señal de atención (S4 verificado contra SQL Server), fallo de transporte con `Number = 0` simultáneo a la cancelación (`<remarks>` y Risks), lectura síncrona dentro del filtro (D5, `P-20`), `XACT_ABORT ON` y `Debug.Fail` (`P-23`).
