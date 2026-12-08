# Design

## Context

Motivación en `proposal.md` (Why). Estado del código revisado el 2026-12-08 sobre `Dev-NET10` (`ce4df3f`):

- `ColumnNameResolver` (interno de `Dal`) es el único punto que decide qué propiedades se mapean (`GetMappableProperties`) y qué columna les corresponde (`TryFindColumnIndex`). Lo usan `Translator<T>` (`Translate<T>()`) y `ReaderResultSet.GetMappings` (`WithResult<T>()`).
- `GetMappableProperties` filtra `Public | Instance`, `CanWrite`, sin índice y sin `IgnoreMappingAttribute`. `CanWrite` es verdadero para `private set` e `init`. Las dos rutas asignan con `PropertyInfo.SetValue`, que usa también descriptores no públicos.
- `RemovePrefixes` recorre los prefijos y quita el primero que coincide con `StartsWith(prefix, OrdinalIgnoreCase)`. Con un prefijo `""` coincide siempre y devuelve el nombre sin cambios, así que los prefijos siguientes no se prueban. Con `null`, `StartsWith` lanza `ArgumentNullException`. Ya tolera una lista `null`.
- `DaoContext.ExecuteReaderCore` y `ExecuteReaderAsyncCore` ya sustituyen `translate == null` por `DataReaderConverter.GetDefault()`. Solo la firma dice lo contrario.
- Los cuatro métodos asíncronos capturan solo `DbException`: `IsExecutionCanceled` decide si es cancelación (`OperationCanceledException` propia) o error (`DataAccessException`). Una `OperationCanceledException` del proveedor atraviesa los `catch` sin registro.
- `CancellationFakeProviderFactory` (pruebas) lanza `Error`, de tipo `DbException`.

## Goals / Non-Goals

**Goals:**

- Que la spec, la XML doc y `ARCHITECTURE.md` §4.1 digan exactamente qué propiedades se mapean, con pruebas en las dos rutas que lo fijen.
- Que un prefijo `null` o vacío no rompa ni anule a los demás.
- Que la firma de `ExecuteReader*` diga la verdad sobre `null`.
- Que el contrato de cancelación no dependa de cómo informe SqlClient la cancelación, con las dos formas cubiertas sin red.

**Non-Goals:**

- Cambiar qué propiedades se mapean (la heredada con `set` privado en la base sigue sin mapearse).
- Validar o recortar prefijos con espacios.
- Tocar `DataAccess`, `IDataReaderConverter` (firmas) o `TranslateOptions` (firmas).

## Decisions

### D1. Propiedades mapeables: se documenta lo que ya hace el código

Decisión del desarrollador (2026-12-08): las propiedades con `private set` o `init` se mapean. No cambia `GetMappableProperties`; cambian su XML doc (enumera los cinco criterios: pública, de instancia, sin índice, con `set` de cualquier visibilidad, sin `IgnoreMappingAttribute`), la spec y §4.1.

Las pruebas son de caracterización (verdes desde el principio). Se acepta porque el comportamiento ya existe y lo que falta es fijarlo. Para que no sean pruebas vacías, se comprueban con mutantes: si se cambia `p.CanWrite` por `p.SetMethod?.IsPublic == true`, deben fallar las pruebas de `private set`; el mutante M2 de la segunda revisión (quitar `p.CanWrite`) debe morir con la prueba de solo lectura y mapeo estricto.

- *Alternativa rechazada:* mapear solo `set` públicos. Rompería modelos que hoy funcionan y contradice la decisión.
- **SUPUESTO (se verifica en la tarea 1.3):** una propiedad heredada cuyo `private set` está declarado en la clase base aparece con `CanWrite == false` al reflejarla desde el tipo derivado, así que no se mapea ni se exige. Si la prueba muestra otro comportamiento, se detiene la aplicación y se pregunta antes de seguir (regla de `apply` en `openspec/config.yaml`).

### D2. Prefijos `null` o vacíos: se ignoran en `RemovePrefixes`

`RemovePrefixes` salta los prefijos con `string.IsNullOrEmpty(prefix)` antes de comparar. Ese es el único sitio que usa la lista, así que cubre `SetColumnPrefixesToRemove`, `TranslateOptions.ColumnPrefixesToRemove` y las dos rutas.

- Las firmas no cambian (`params string[] args`, `string[] ColumnPrefixesToRemove`): marcar los elementos como `string?` cambiaría la interfaz pública `IDataReaderConverter` y daría `CS8767` a sus implementadores por un caso que es entrada incorrecta, no una función. La XML doc de los dos miembros dice que los prefijos `null` o vacíos se ignoran.
- *Alternativa rechazada:* lanzar `ArgumentException` en `SetColumnPrefixesToRemove`. Contradice la decisión y dejaría sin cubrir `TranslateOptions`, que es un objeto mutable.
- *Alternativa rechazada:* filtrar al asignar en `SetColumnPrefixesToRemove`. No cubre a quien asigna `TranslateOptions.ColumnPrefixesToRemove` directamente para `Translate<T>(options)`.

### D3. `P-15`: `IDataReaderConverter?` en las seis firmas

`IDaoContext.ExecuteReader`, `IDaoContext.ExecuteReaderAsync`, y en `DaoContext`: `ExecuteReader`, `ExecuteReaderCore`, `ExecuteReaderAsync`, `ExecuteReaderAsyncCore`. El parámetro sigue en segunda posición y sin valor por omisión: darle `= null` obligaría a reordenar los parámetros y rompería llamadas posicionales. XML doc de `translate` en las seis: «Convertidor de los conjuntos de resultados. Si es <see langword="null"/>, se usa <see cref="DataReaderConverter.GetDefault"/> y cada conjunto se devuelve como <see cref="DataTable"/>.»

El rojo de TDD es el warning: una prueba que llama a `ExecuteReaderCore(sql, null, dbDataReader: …)` produce `CS8625` con la firma actual, y la puerta de la solución es cero warnings. Con la firma nueva compila limpia y la prueba comprueba que el resultado son `DataTable`.

- *Alternativa rechazada:* lanzar `ArgumentNullException` con `null`. Rompería llamadas que hoy funcionan.

### D4. `Q-13`: la `OperationCanceledException` del proveedor se registra y se propaga tal cual

En los cuatro métodos asíncronos se añade, antes de los `catch (DbException)`:

```csharp
catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
{
    stopwatch.Stop();
    _logger?.LogDebug("Ejecución cancelada en {Metodo}: {Sql}", nameof(...), sql);
    throw;
}
```

- `throw;` conserva la instancia, la pila y el token que puso el proveedor. Es lo que pide la spec relajada («la excepción del proveedor, si la hay»): cuando el proveedor ya lanzó una `OperationCanceledException`, no hay `DbException` que envolver.
- El filtro por `IsCancellationRequested` deja pasar sin registro una `OperationCanceledException` que no viene del token recibido. No se envuelve en ningún caso, como hoy.
- El token ya cancelado al empezar también pasa por este `catch` si el proveedor lanza ahí: queda registrado en `Debug`, lo que cumple el requisito de no registrar la cancelación como `Error`.
- *Alternativa rechazada:* envolverla en una `OperationCanceledException` propia (mensaje uniforme). Duplica la excepción, cambia la instancia que el llamador observa y hace inútil el «si la hay» decidido.
- *Alternativa rechazada:* fijar el contrato a SqlClient 7.x. Fue la otra opción de `Q-13`, descartada por el desarrollador.

### D5. Pruebas de cancelación sin red con las dos formas

- `CancellationFakeProviderFactory.Error` pasa de `DbException` a `Exception`, para poder lanzar `OperationCanceledException`. Las pruebas existentes no cambian de aserción.
- Para la `SqlException` sin error del servidor, un helper de pruebas crea una `SqlException` con un `SqlError` de número 0 y severidad 11 («Operation cancelled by user.»). Microsoft.Data.SqlClient 7.1.2 no expone constructores públicos para esos tipos, así que el helper usa reflexión sobre miembros internos del paquete (p. ej. el constructor de `SqlError`, `SqlErrorCollection.Add` y `SqlException.CreateException`; los nombres exactos se confirman al implementarlo). Es reflexión sobre un paquete de terceros, no `InternalsVisibleTo`. Si cambian esos miembros, el helper falla con un mensaje claro, sin `Inconclusive`: al actualizar SqlClient conviene enterarse.
- Las pruebas parametrizan los cuatro métodos con el patrón ya usado en `DaoContextCancellationTests` (un delegado por método).
- *Alternativa rechazada:* depender solo de la integración contra SQL Server real (`DaoCancellationIntegrationTests`). Queda `Inconclusive` sin `KUTILS_IT_SQL_CONNECTION` y la CI no la ejecuta.

## Reutilización (`docs/reuse-first.md`)

| Componente | Opción | Motivo |
| :--- | :--- | :--- |
| Selección de propiedades y prefijos | Reutilizar `ColumnNameResolver` | Ya es el único punto compartido por las dos rutas; el arreglo queda en un sitio |
| Convertidor por omisión | Reutilizar `DataReaderConverter.GetDefault()` | Ya lo usan `ExecuteReaderCore` y `ExecuteReaderAsyncCore`; solo cambia la firma |
| Registro de la cancelación | Reutilizar el mensaje y el nivel de los `catch` existentes | Mantiene una sola forma de registro de la cancelación |
| Proveedor simulado | Extender `CancellationFakeProviderFactory` | Ya cubre los cuatro métodos sin red; solo se amplía el tipo de `Error` |
| `SqlException` de prueba | Helper nuevo en el proyecto de pruebas | No hay fábrica pública en SqlClient ni helper en el repositorio |
| Lectores simulados de mapeo | Reutilizar los `DbDataReader` simulados de `DataReaderConverterTests` y `DataReaderTranslateTests` | Las pruebas nuevas siguen el patrón de las existentes |

## Risks / Trade-offs

- [La reflexión sobre internos de SqlClient se rompe al actualizar el paquete] → El helper falla con un mensaje que nombra el miembro que falta; la actualización de SqlClient es un cambio protegido (`*.csproj`) que ya exige revisión.
- [Un implementador externo de `IDaoContext` recibe `CS8767` tras `P-15`] → Solo es un warning; va en las notas de la `3.0.0` junto con el resto de cambios del contrato.
- [Las pruebas de caracterización de D1 no fallan antes de implementar] → Se comprueba cada una con un mutante y se deja constancia en el reporte del paso N+1.
- [El supuesto sobre la propiedad heredada con `set` privado resulta falso] → La tarea 1.3 lo comprueba antes de documentarlo; si falla, se pregunta.
- [Un consumidor dependía de la `ArgumentNullException` de un prefijo `null`] → Improbable (era un error sin mensaje propio); va en las notas de la `3.0.0`.

## Migration Plan

Sin migración de datos. Se publica con la `3.0.0` de `KUtilitiesCore.Dal`. Para revertir basta con revertir el commit `fix(Dal)` del change: no hay estado persistido.
