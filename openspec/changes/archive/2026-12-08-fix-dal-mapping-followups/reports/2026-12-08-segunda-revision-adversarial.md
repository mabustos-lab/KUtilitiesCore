# Segunda revisión adversarial — `fix-dal-mapping-followups` (2026-12-08)

- **Alcance:** correcciones sin commit sobre `cee3972` del checkout principal (rama `fix/fix-dal-mapping-followups`), obtenidas con `git diff HEAD` (14 archivos) y aplicadas en el worktree de revisión. En el checkout principal no se escribió nada.
- **Base:** informe anterior `reports/2026-12-08-revision-adversarial.md` (veredicto RECHAZADO por un Mayor de texto).
- **Método:** lectura del diff, búsqueda de promesas sobre el token en todo el repositorio (sin `archive/`), compilación y pruebas propias, y 8 mutantes reales revertidos.

## Verificación propia

| Comando | Resultado |
| :--- | :--- |
| `dotnet build KUtilitiesCore.sln --no-incremental -c Debug` | 0 warnings, 0 errores |
| `dotnet build KUtilitiesCore.sln --no-incremental -c Release` | 0 warnings, 0 errores |
| `dotnet test --solution KUtilitiesCore.sln` | 811 pruebas: 744 correctas, 67 omitidas, 0 con error |

Hay 11 casos nuevos: 3 por parametrizar «cancelación ajena al token» en los cuatro métodos, 4 de «token ya cancelado al empezar» y 4 de mapeo (`override` solo con `get` y `protected set` heredado, por las dos rutas). Coincide con lo que dice el reporte del change.

## 1. Hallazgo Mayor: cerrado

| Texto | Estado |
| :--- | :--- |
| Spec delta, requisito ADDED «Excepción de cancelación según el proveedor» | Dice que el mensaje y el `CancellationToken` son los del proveedor y pueden no coincidir. Correcto |
| Spec delta, escenarios MODIFIED (`Comando sin resultados`, `Consulta escalar`, `Lector`, `Llenado de DataSet`) | `CancellationToken == token` solo «si el proveedor informó con una `DbException`». Correcto. El requisito MODIFIED no menciona el token |
| XML doc: `IDaoContext` (×2), `ISqlExecutorContext` (×2), `DaoContext.ExecuteReaderAsyncCore` | El token y la interna solo con una excepción de base de datos; con OCE del proveedor, «su token es el del proveedor y puede no ser el recibido». Los métodos restantes usan `<inheritdoc/>`. Correcto |
| `ARCHITECTURE.md` §4.7 | «con su propio token». Correcto |
| Wiki `KUtilitiesCore.Dal.md` | «con su mensaje y su token». Correcto |
| `PITFALLS.md` | Recomienda `token.IsCancellationRequested` y no comparar `CancellationToken`. Correcto |
| Spec viva `dal-async-cancellation` | Sigue con la promesa incondicional, como se espera: el archivo la reemplaza con el requisito MODIFIED |

Ningún texto del change promete ya el token del llamador ni el mensaje propio cuando la excepción es del proveedor. Fuera del change queda una promesa parecida (ver hallazgo 1).

## 2. Menores del primer informe

| Menor del primer informe | Estado | Evidencia |
| :--- | :--- | :--- |
| El filtro `when` solo estaba probado en `ScalarAsync` (M1, M3, M4 sobrevivían) | **Cerrado** | `AsyncMethod_ProviderOperationCanceledWithoutTokenCancellation_IsNotLogged` en cuatro `DataRow`. M1–M4 mueren |
| Registro `Debug` con el token ya cancelado | **Cerrado** (aceptado y documentado) | Escenario «Registro con el token ya cancelado al empezar», wiki y `AsyncMethod_AlreadyCanceledToken_LogsDebugWithoutError` (×4) |
| `override` solo con `get` y `new` fuera de la spec | **Cerrado** | La spec usa ahora `PropertyInfo.CanWrite` y tiene el escenario «Override que solo declara get». El caso `new` está en la wiki, en `PITFALLS.md` y en `P-30` |
| `protected set` heredado sin prueba | **Cerrado** | Escenario «Set protegido declarado en la clase base» y dos pruebas. El mutante N2 muere |
| `ExecuteReader(sql, null)` sin probar | No aplicado a propósito (era opcional) | — |
| Nombre `IDAOContext` en la spec | **Retiro el hallazgo:** fue un error del primer informe | `IDAOContext.cs` declara `public interface IDaoContext : ISqlExecutorContext`; solo el archivo lleva `DAO` |
| `WORKLOG.md` y `PLAN.md` sin el commit | **Cerrado** | `PLAN.md` cita `cee3972` y la revisión; `WORKLOG.md` añade dos líneas |
| Pregunta: primer prefijo que coincide | **Cerrado** | El requisito de prefijos y la wiki dicen ahora «se quita solo el primero que coincide» |
| Preguntas sobre preexistentes (hooks con token cancelado, `DbException` durante la lectura, `new`) | **Recogidas** | `P-28`, `P-29` y `P-30` en `docs/PLAN.md`, bien descritas y marcadas como comportamiento previo |
| Pregunta: `ce4df3f` en el PR | Sin respuesta | No bloquea; se decide al abrir el PR |

## 3. Escenarios nuevos frente al código

- **«Override que solo declara get»:** el `PropertyInfo` derivado tiene `CanWrite == false`, así que no se asigna ni se exige. Lo confirman las pruebas y el mutante N3, que incluye el `set` de la base y muere en 6 pruebas.
- **«Set protegido declarado en la clase base»:** se mapea. Las pruebas pasan y N2 muere.
- **«Registro con el token ya cancelado al empezar»** y **«Cancelación ajena al token recibido»:** coinciden con los `catch ... when (cancellationToken.IsCancellationRequested)` y con las sondas del primer informe.
- **Requisito de prefijos:** coincide con `ColumnNameResolver.RemovePrefixes`, que devuelve al primer prefijo que coincide.

## Análisis de mutación (segunda ronda)

| Id | Mutante | Resultado |
| :--- | :--- | :--- |
| M1 | Quitar `when` en `ExecuteNonQueryAsync` | Muere (antes sobrevivía) |
| M2 | Quitar `when` en `ScalarAsync` | Muere |
| M3 | Quitar `when` en `ExecuteReaderAsyncCore` | Muere (antes sobrevivía) |
| M4 | Quitar `when` en `FillDataSetAsync` | Muere (antes sobrevivía) |
| M11 | `nameof(ExecuteReaderAsync)` → `nameof(ExecuteReaderAsyncCore)` | Sobrevive (casi equivalente: la prueba busca la subcadena) |
| N1 | `cancellationToken.ThrowIfCancellationRequested()` antes del `try` de `ScalarAsync` (el arreglo que sugiere `P-28`) | Muere: falla «token ya cancelado» (ver hallazgo 2) |
| N2 | `CanWrite` → `set` público o privado (excluye `protected`) | Muere |
| N3 | `CanWrite` → `CanWrite` o `set` en la definición base | Muere |

Nota de método: el script revierte cada mutante con `git checkout`, y eso devolvió `DaoContext.cs` a `cee3972`, sin la corrección de su XML doc. Por eso M2–M4, M11 y N1 se ejecutaron sobre una versión que solo difiere en comentarios: el comportamiento es idéntico y los resultados valen. Después volví a aplicar la corrección de `DaoContext.cs` y comprobé que el diff coincide con el del checkout principal.

## 4. ¿Introducen las correcciones problemas nuevos?

No hay regresiones funcionales: las correcciones solo tocan comentarios, documentación y pruebas, la compilación está limpia y la suite pasa.

## Hallazgos

| # | Severidad | Área | Hallazgo | Evidencia | Arreglo sugerido |
| :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | Menor | Coherencia entre specs | La spec viva `dal-context-extensions`, escenario «Cancelación durante la ejecución», sigue prometiendo sin condición «`OperationCanceledException` cuyo `CancellationToken` es el token recibido». Las tres extensiones delegan en `ScalarAsync` y `ExecuteNonQueryAsync`, que ahora documentan que una OCE del proveedor llega con su propio token. Las extensiones son solo para SQL Server, y SqlClient informa con `SqlException`, así que el riesgo práctico es bajo | `openspec/specs/dal-context-extensions/spec.md` (escenario «Cancelación durante la ejecución»); `DaoContextExt.cs` (`GetPublishedServerNameAsync`, `GetServerDateTimeAsync`, `SetSessionContextAsync`) | Añadir al change una spec delta MODIFIED de `dal-context-extensions` con la misma condición, o anotarlo como seguimiento |
| 2 | Menor | Seguimiento `P-28` | El escenario «Registro con el token ya cancelado al empezar» y sus pruebas fijan que el método llega al proveedor con el token cancelado. El arreglo que propone `P-28` (`ThrowIfCancellationRequested()` antes de crear el comando) rompe esas cuatro pruebas (N1 muere), así que quien lo implemente tendrá que cambiar el escenario. El escenario ya acota el caso («el proveedor lanza … sin enviar el comando») y no es una contradicción, pero `P-28` no lo menciona | `docs/PLAN.md` `P-28`; `AsyncMethod_AlreadyCanceledToken_LogsDebugWithoutError` | Añadir a `P-28` que su arreglo modifica ese escenario y debe decidir si se sigue registrando en `Debug` |
| 3 | Menor | Docs | `ARCHITECTURE.md` §4.1 no recibió las aclaraciones de la wiki y de la spec. Sigue diciendo «con `set` visible desde el modelo», que el caso `override` contradice, y no menciona el primer prefijo que coincide ni el caso `new` | `docs/adr/ARCHITECTURE.md` §4.1 frente a `docs/KUtilitiesCore.Dal.md` y la spec delta `dal-result-mapping` | Alinear §4.1 con la spec («`PropertyInfo.CanWrite`; un `override` solo con `get` no es escribible») |
| 4 | Nota | Pruebas | La regla «se quita solo el primer prefijo que coincide, aunque la columna resultante no exista» está ahora en el requisito, pero ningún escenario ni prueba la fija. Un cambio a «probar prefijos hasta encontrar columna» no haría fallar ninguna prueba | Requisito «Prefijos nulos o vacíos» | Opcional: un escenario con `("U", "Usr")` y una prueba por ruta |

## Veredicto

**APROBADO con observaciones menores.** El hallazgo Mayor está cerrado: ningún texto del change promete el token del llamador ni el mensaje propio cuando la excepción es del proveedor. Los menores del primer informe están corregidos o justificados. Retiro el de `IDAOContext`, que era un error mío: la interfaz es `IDaoContext`. Las 11 pruebas nuevas matan los tres mutantes que antes sobrevivían, y los escenarios nuevos dicen lo que hace el código. Los preexistentes están en `P-28` a `P-30`.

Antes de archivar conviene resolver el hallazgo 1 (o anotarlo) y el 3. Ninguno de los dos cambia código.
