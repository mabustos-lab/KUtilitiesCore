# Tasks: `fix-dal-strict-mapping`

## Encabezado

- **Change:** `fix-dal-strict-mapping` (mapeo estricto y resolución de columnas de `DataReaderConverter.WithResult<T>()`).
- **Rama:** `fix/fix-dal-strict-mapping`, desde `Dev-NET10`.
- **Paquetes:** ninguno nuevo. Sin cambios de firma; cambio de comportamiento observable documentado en la proposal (Compatibilidad).

## Visión general (SOLID)

- **Responsabilidad única:** `ColumnNameResolver` es el único punto que decide qué columna corresponde a una propiedad (design D2).
- **DRY:** `Translator<T>` y `ReaderResultSet` dejan de tener reglas propias.

## Contexto de arquitectura

| Capa | Proyecto | Qué cambia |
| :-- | :-- | :-- |
| Abstracción | `DataAccess` | Nada |
| Implementación | `Dal` | `ReaderResultSet`, `Translator<T>`, `ColumnNameResolver` (nuevo, interno) |
| Pruebas | `DataAccessTests` | `DataReaderConverterTests` |
| UI | — | No se toca (sin checklist manual) |

## Modelo de errores

- `DataException` («Ocurrió un error al traducir los datos del IDataReader.») con `InvalidOperationException` interna («Mapeo estricto fallido: las propiedades {lista} de {Tipo} no tienen columna en el resultado.»): mapeo estricto con propiedades requeridas sin columna.
- `Translator<T>`: sin cambios («Property '{Nombre}' not found in the data reader.»).

## 0. Configuración: crear la rama (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Crear `fix/fix-dal-strict-mapping` desde `Dev-NET10`

## 1. Mapeo estricto y atributos: pruebas que fallan primero

- [x] 1.1 `DataReaderConverterTests`: propiedad requerida sin columna con mapeo estricto lanza; verificar el **rojo** (no se lanzaba)
- [x] 1.2 Propiedad opcional sin columna, propiedades ignoradas (con y sin columna) y propiedad sin columna sin mapeo estricto; verificar el rojo de la ignorada con columna (se asignaba)

## 2. Mapeo estricto: corrección

- [x] 2.1 `ReaderResultSet.GetProperties`: validar sobre todas las candidatas, respetar los dos atributos (design D1, D3). Verificar que pasa 1.x

## 3. Resolución de columnas: pruebas que fallan primero y corrección

- [x] 3.1 Pruebas de columnas en minúsculas, en snake_case y con prefijo de la propiedad; verificar el rojo (las tres lanzaban con mapeo estricto)
- [x] 3.2 Extraer `ColumnNameResolver` de `Translator<T>` y usarlo en `ReaderResultSet` (`GetMappings` con posiciones de columna) (design D2). Verificar que pasan 3.1 y 1.x

## 4. Revisar y actualizar las pruebas unitarias existentes (OBLIGATORIO)

- [x] 4.1 Revisar `DataReaderConverterTests` y `DaoContextTests` (`ExecuteReader_WithResult_Test` usa mapeo estricto contra SQL Server y queda `Inconclusive` sin base); ninguna aserción existente se eliminó ni se debilitó

## 5. Ejecutar las pruebas (OBLIGATORIO)

- [x] 5.1 `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` (0 errores, 0 warnings) y `dotnet test --solution KUtilitiesCore.sln` sin regresiones
- [x] 5.2 Reporte en `reports/2026-12-06-paso-N+1-verificacion-de-pruebas-unitarias.md`

## 6. Documentación (OBLIGATORIO)

- [x] 6.1 Wiki `docs/KUtilitiesCore.Dal.md`: reglas de resolución de columnas y del mapeo estricto
- [x] 6.2 `docs/adr/ARCHITECTURE.md` §4.1 (archivo protegido; aprobado por el desarrollador el 2026-12-06)
- [x] 6.3 `docs/PITFALLS.md`, `docs/PLAN.md` y entrada en `docs/WORKLOG.md`

## Workflow follow-up

- Commits `fix(Dal): ...` y `docs(openspec): archivar cambio fix-dal-strict-mapping y sincronizar specs`; PR contra `Dev-NET10` con la sección de cambios de comportamiento.
- Sin `adversarial-review` antes de archivar: el desarrollador pidió cerrar y abrir el PR en esta sesión; se puede pedir sobre el PR.
- Al publicar la versión: actualizar en `IA-Harness` `docs/ai-harness-dotnet10-api.md` y su anexo PostgreSQL.
