# Verificación de pruebas unitarias — `fix-dal-mapping-followups` (2026-12-08)

## Comandos y resultados

| Comando | Resultado |
| :--- | :--- |
| `dotnet test --project KUtilitiesCore.DataAccessTests` | 192 pruebas: 162 correctas, 30 omitidas, 0 con error |
| `dotnet build KUtilitiesCore.sln -c Debug --no-incremental` | 0 errores, 0 warnings |
| `dotnet build KUtilitiesCore.sln -c Release --no-incremental` | 0 errores, 0 warnings |
| `dotnet test --solution KUtilitiesCore.sln` | 800 pruebas: 733 correctas, 67 omitidas, 0 con error |

Las omitidas son de integración: faltan sus variables de entorno (`KUTILS_IT_*`). No se ejecutó nada contra un SQL Server real.

## Rojo previo a cada corrección

- Prefijos: 4 pruebas fallaban (el vacío anulaba a `Usr`; el `null` lanzaba `ArgumentNullException`).
- `P-15`: dos warnings `CS8625` al pasar `null` en `translate`.
- Cancelación: 4 pruebas fallaban por la falta de la entrada `Debug` con una `OperationCanceledException` del proveedor.

## Pruebas de caracterización y mutantes

Las pruebas de propiedades mapeables y las de `SqlException` sin error del servidor pasaron desde el principio (comportamiento existente). Se confirmó el supuesto de design D1: un `private set` declarado en la clase base no se asigna ni se exige.

| Mutante en `ColumnNameResolver.GetMappableProperties` | Pruebas que fallan |
| :--- | :--- |
| `p.CanWrite` → `p.SetMethod?.IsPublic == true` | 4 (las de `private set`, en las dos rutas) |
| `p.CanWrite` → `true` | 6 (solo lectura y `private set` heredado, en las dos rutas) |

Los dos mutantes se revirtieron.

## Pruebas existentes

Ninguna aserción se eliminó ni se cambió. El único ajuste es el tipo de `CancellationFakeProviderFactory.Error`, de `DbException` a `Exception`.
