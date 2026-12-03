# Design: `eliminate-test-warnings`

## Context

Ver `proposal.md` (Why y tabla de warnings). Restricciones que condicionan las correcciones:

- Los proyectos afectados declaran `Nullable enable` y usan MSTest 4.5.3, salvo `MVVMTests.EventCommandBinder` (xunit.v3).
- MSTest crea una instancia de la clase por cada prueba, así que inicializar en el constructor equivale a hacerlo en `[TestInitialize]`.
- Las pruebas de `DataAccessTests` que tocan SQL Server (`DaoContextTests`, `DaoUOWTests`, `SecureConnectionBuilderTests`) se omiten en GitHub Actions: **la CI no verifica su comportamiento**; hay que ejecutarlas en local con SQL Server.

No hay contratos públicos nuevos: no cambia código de producción, ni propiedad de recursos, ni hilos.

## Goals / Non-Goals

**Goals:**

- Cero warnings en toda la solución, en `Debug` y `Release`.
- Correcciones mínimas, que expresen la nulabilidad real y no alteren lo que cada prueba verifica.

**Non-Goals:**

- Mejorar, reorganizar o traducir las pruebas.
- Cambiar firmas de las librerías, aunque un warning las señale.

## Decisions

### D1. Campos asignados en `[TestInitialize]`: pasar a constructor o inicializador

Se asignan al declararlos o en el constructor y quedan no anulables (`builder`, `_uow`, `idCode`, `_assets`, `_selector`, `_options`, `_provider`). En `DaoUOWTests` el registro de la fábrica del proveedor pasa también al constructor, antes de crear `DaoContext`, para conservar el orden.

**Alternativas rechazadas:** declararlos anulables y agregar `Assert.IsNotNull` en cada uso (ruido repetido); `= null!` (prohibido por la spec).

### D2. `TestContext`: inyección por constructor

MSTest permite recibir `TestContext` en el constructor, lo que elimina el campo `testContextInstance` y su propiedad. Para `TestRunDirectory`, que es anulable, se usa `Assert.IsNotNull` antes de asignarlo.

**Alternativas rechazadas:** propiedad `TestContext { get; set; } = null!`; `TestContext.TestRunDirectory!` (existe en `MultiSourceImportManagerTests`, pero la spec prohíbe agregar `!`).

### D3. Modelos mapeados desde la base de datos: `string?`

`Context`, `Description` y `Name` se declaran `string?`. El mapeo solo asigna cuando el valor no es `DBNull`, así que el valor por defecto sigue siendo `null`, como hoy.

**Alternativa rechazada:** `= string.Empty`, que cambiaría lo observable cuando la columna es `NULL`.

### D4. `CsvSourceReaderDatagenerator.RootPath`: `= string.Empty`

Es una ruta que todas las pruebas asignan en su inicialización. Sigue el precedente de `MultiSourceImportTestData.RootPath`.

### D5. `ExecuteReader(sql, null, …)`: pasar `DataReaderConverter.GetDefault()`

La implementación ya sustituye `null` por ese mismo convertidor (`DaoContext.ExecuteReaderCore`), así que el resultado es idéntico.

**Alternativa rechazada:** cambiar la firma pública a `IDataReaderConverter?`: es un cambio de contrato de `Dal` fuera de alcance. La incoherencia (parámetro no anulable cuyo `null` se acepta) se registra en `docs/PLAN.md` para decidirla aparte.

### D6. `ExecuteWithParam` del ViewModel de prueba: `string?`

El contrato del binder es `Action<TViewModel, TParam?>`, de modo que el método de prueba debe aceptar `null`. `LastParam` ya es `string?`.

### D7. `MSTEST0056`: quitar el argumento de `[TestMethod]`

En MSTest 4.5.3 el constructor de `TestMethodAttribute` recibe la ruta y la línea del archivo de origen, por lo que `[TestMethod("ImportManager Basic Load Test")]` no asigna ningún nombre: `dotnet test --list-tests` muestra `ImportManagerBasicLoadTest` y los demás nombres de método (comprobado el 2026-12-03). Dejar `[TestMethod]` mantiene los nombres visibles y de paso restablece la ubicación de origen correcta.

**Alternativa rechazada:** `[TestMethod(DisplayName = "…")]`, que cambiaría los ocho nombres visibles; si se quisiera usar esos textos, sería una decisión aparte.

## Reutilización

| Componente | Opción (`docs/reuse-first.md`) | Motivo |
| :-- | :-- | :-- |
| Convertidor por defecto | **A.** `DataReaderConverter.GetDefault()` de `Dal` | Es lo que la implementación usa hoy. |
| Contexto de prueba | **B.** Inyección por constructor de MSTest | Función del marco, sin código propio. |
| Resto | No se crea ningún componente | Correcciones puntuales en las pruebas. |

## Risks / Trade-offs

- [Las pruebas de SQL Server no corren en la CI: un error al mover la inicialización no se vería allí] → Ejecutarlas en local antes y después, y comparar el recuento de pruebas y omisiones.
- [Un constructor que lanza reporta el fallo distinto que un `[TestInitialize]`] → Los constructores solo crean objetos sin abrir conexiones, como el código actual.
- [Sin `TreatWarningsAsErrors`, un warning nuevo puede volver a colarse] → Con cero como línea base se detecta de inmediato; obligarlo se valora en `P-04`.
- [Una actualización del SDK o de MSTest puede introducir warnings nuevos] → Se tratan en el change que actualice la dependencia.
