# Tasks: `eliminate-test-warnings`

## Encabezado

- **Change:** `eliminate-test-warnings` (backlog `P-03`, decisión `Q-05`).
- **Rama:** `feature/eliminate-test-warnings`, desde `Dev-NET10`.
- **Paquetes:** ninguno; solo pruebas y documentación. No requiere versión.

## Visión general (SOLID)

No se agregan tipos ni responsabilidades. Cada corrección expresa en la prueba la nulabilidad que ya existe en la ejecución, sin tocar los contratos de las librerías.

## Contexto de arquitectura

| Capa | Proyecto | Qué cambia |
| :-- | :-- | :-- |
| Librerías | los 14 proyectos | Nada |
| Pruebas | `DataTests`, `DataAccessTests`, `GitHubUpdaterTests`, `LoggerTests`, `MVVMTests.EventCommandBinder` | Correcciones de 30 warnings |
| UI | — | No se toca (sin checklist manual) |

**TDD:** no hay código de producción. El «rojo» es el recuento actual de warnings (30) y el «verde», cero con las mismas pruebas y resultados.

## Pasos de implementación

## 0. Configuración: crear la rama de la característica (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Crear `feature/eliminate-test-warnings` desde `Dev-NET10` actualizado y verificar con `git branch --show-current`
- [x] 0.2 Registrar la línea base: `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y en `Release` (se esperan 30 warnings en cada una), `dotnet test --solution KUtilitiesCore.sln` (475 pruebas, 470 correctas, 5 omitidas) y guardar fuera del repositorio la salida de `dotnet test --solution KUtilitiesCore.sln --no-build --list-tests`

## 1. `KUtilitiesCore.DataTests` (13 warnings)

- [x] 1.1 `ImportManagerTests`: quitar el argumento de texto de los ocho `[TestMethod("…")]` (D7). Verificar con `--list-tests` que los nombres no cambian y que no queda `MSTEST0056`
- [x] 1.2 `ImportManagerTests` y `CsvSourceReaderTests`: recibir `TestContext` por constructor, eliminar `testContextInstance` y comprobar `TestRunDirectory` con `Assert.IsNotNull` (D2). `CsvSourceReaderDatagenerator.RootPath = string.Empty` (D4). Verificar que `dotnet build KUtilitiesCore.DataTests --no-incremental` termina con 0 warnings y que `dotnet test --project KUtilitiesCore.DataTests` pasa con el mismo número de pruebas

## 2. `KUtilitiesCore.DataAccessTests` (12 warnings, requiere SQL Server local)

- [x] 2.1 `DaoContextTests`, `DaoUOWTests` y `SecureConnectionBuilderTests`: asignar `builder`, `_uow` e `idCode` en el constructor o al declararlos, con el registro de la fábrica antes de crear `DaoContext` (D1). Verificar que desaparecen `CS8604`, `CS8602` y el `CS8618` de `idCode`
- [x] 2.2 Declarar `string?` en `ActiveTypeModel.Context`, `ActiveTypeModel.Description` y las dos propiedades `Name` de los modelos mapeados (D3). Pasar `DataReaderConverter.GetDefault()` en `ExecuteReader` (D5). Verificar que `dotnet build KUtilitiesCore.DataAccessTests --no-incremental` termina con 0 warnings
- [x] 2.3 Ejecutar `dotnet test --project KUtilitiesCore.DataAccessTests` **en local con SQL Server** y comprobar el mismo número de correctas y omitidas que en 0.2 (la CI omite estas pruebas). Si no hay SQL Server disponible, detenerse y avisar

## 3. `GitHubUpdaterTests`, `LoggerTests` y `MVVMTests.EventCommandBinder` (5 warnings)

- [x] 3.1 `WildcardAssetSelectorTests` y `SqlLoggerTests`: asignar los campos al declararlos o en el constructor (D1). Verificar ambos proyectos con 0 warnings y sus pruebas en verde
- [x] 3.2 `Models/TestViewModel.ExecuteWithParam(string? param)` (D6). Verificar `dotnet test --project KUtilitiesCore.MVVMTests.EventCommandBinder` en verde y 0 warnings

## 4. Documentación de la nueva puerta

- [x] 4.1 `AGENTS.md` §3 y §8: la puerta pasa a «cero warnings en toda la solución»; quitar la mención a los 30 preexistentes. Ajustar la frase equivalente en `docs/development_guide.md` §5 y en la regla de `tasks` de `openspec/config.yaml`. Verificar con una búsqueda que no queda ninguna mención a warnings preexistentes fuera de `docs/WORKLOG.md` y `openspec/changes/archive/`
- [x] 4.2 `docs/PITFALLS.md`: marcar «Warnings en proyectos de pruebas» como resuelta y agregar la trampa de `[TestMethod("texto")]` en MSTest 4. `docs/MEMORY.md`: actualizar el hallazgo de los 30 warnings

## 5. Revisar y actualizar las pruebas unitarias existentes (OBLIGATORIO)

- [x] 5.1 Comprobar en el diff que no hay `NoWarn`, `#pragma warning disable`, operador `!` ni `= null!` nuevos, que ningún `.csproj` cambia y que ninguna aserción se modificó o eliminó
- [x] 5.2 Comparar la salida de `--list-tests` con la de 0.2: mismas pruebas y mismos nombres

## 6. Ejecutar las pruebas unitarias (OBLIGATORIO)

- [x] 6.1 Ejecutar las pruebas de los cinco proyectos modificados
- [x] 6.2 `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release`: 0 errores y 0 warnings. `dotnet test --solution KUtilitiesCore.sln` en ambas configuraciones, sin regresiones respecto de 0.2
- [x] 6.3 Crear el reporte `openspec/changes/eliminate-test-warnings/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias.md` con comandos, recuentos antes y después, pruebas omitidas y qué no verifica la CI
- [x] 6.4 Marcar el paso como completado solo cuando las pruebas pasen y el reporte exista

## 7. Actualizar la documentación técnica y cerrar (OBLIGATORIO)

- [x] 7.1 Ejecutar el skill `update-docs`; agregar la entrada de `docs/WORKLOG.md` y actualizar `docs/PLAN.md`: cerrar `P-03` y registrar el hallazgo (`ExecuteReader` declara no anulable un `translate` cuyo `null` acepta)
- [x] 7.2 Ejecutar `openspec validate eliminate-test-warnings --strict`

## Orden de implementación

0 → 1 → 2 → 3 → 4 → 5 → 6 → 7. Los grupos 1, 2 y 3 son independientes, pero se ejecutan en serie.

## Lista de comprobación de pruebas

- **Rutas de error:** las pruebas que esperan excepciones siguen esperándolas.
- **Colecciones vacías:** sin cambios en las pruebas de datos vacíos.
- **Concurrencia y grandes volúmenes:** no aplica; no se toca código de producción.
- **Entorno:** las pruebas de `DataAccessTests` se verifican en local con SQL Server.

## Modelo de excepciones y errores

Sin cambios. Solo `Assert.IsNotNull` sobre `TestRunDirectory`, que fallaría la prueba con un mensaje claro si el marco no lo entregara.

## Dependencias

- Sin paquetes nuevos ni cambios de versión.
- SQL Server local para el grupo 2.

## Pasos de verificación

1. Cero warnings en `Debug` y `Release`.
2. Misma lista de pruebas y mismos resultados que la línea base.
3. CI del PR en verde.
4. `openspec validate eliminate-test-warnings --strict`.

## Workflow follow-up

- Commit `build(tests): eliminar los 30 warnings de los proyectos de pruebas`; PR con `gh` contra `Dev-NET10`.
- Antes de archivar: sugerir `adversarial-review` en otra sesión.
- Al archivar: sincronizar el delta y editar a mano el `Purpose` de `openspec/specs/build-hygiene/spec.md`, que habla solo de las librerías (un delta no puede cambiarlo); commit `docs(openspec): archivar cambio eliminate-test-warnings y sincronizar specs`.
