# Tasks: `fix-sqllogger-sql-client`

## Encabezado

- **Change:** `fix-sqllogger-sql-client` (tercera parte de la propuesta `P-16`; brecha de `SqlLogger` en `docs/sql-client-standards.md` §9). Es independiente del change hermano `fix-dal-sql-parameters`: pueden aplicarse en cualquier orden. Si se aplican en paralelo, `docs/sql-client-standards.md` §9, `docs/PLAN.md` y `docs/WORKLOG.md` se tocan en los dos: resolver el conflicto al fusionar.
- **Rama:** `fix/fix-sqllogger-sql-client`, desde `Dev-NET10`.
- **Paquetes:** ninguno nuevo. Sin cambios de API pública ni de esquema.

## Visión general (SOLID)

- **Responsabilidad única:** `SqlLogger` escribe; el registro interno de destinos (design D3) solo recuerda qué tablas ya se validaron.
- **DRY:** los tamaños de columna y el nombre delimitado se definen una vez y los usan el `CREATE TABLE` y el `INSERT` (D1-D2).
- **Abierto/cerrado:** el contrato público (`ISqlLoggerService<T>`, `SqlLoggerOptions`, `SqlLoggerServiceProvider`) no cambia.

## Contexto de arquitectura

| Capa | Proyecto | Qué cambia |
| :-- | :-- | :-- |
| Abstracción | — | Nada (`ISqlLoggerService<T>` igual) |
| Implementación | `Logger` | `SqlLogger.cs` y un tipo interno nuevo (`SqlLogTableRegistry`) |
| Pruebas | `LoggerTests` | Ayudante `SqlLoggerIntegrationEnvironment` y `SqlLoggerIntegrationTests` (opcionales) |
| UI | — | No se toca (sin checklist manual) |

## Modelo de errores

- Ninguna excepción sale de `WriteLog` ni de `EnsureDatabaseCreated` (como hoy): los errores van a `Debug.WriteLine` en español, sin la cadena de conexión.
- `ArgumentNullException` / `ArgumentException` de `SqlLoggerServiceProvider` (opciones nulas o cadena vacía): sin cambios.

## 0. Configuración: crear la rama (OBLIGATORIO - PRIMER PASO)

- [x] 0.1 Crear `fix/fix-sqllogger-sql-client` desde `Dev-NET10` y verificar con `git branch --show-current`
- [x] 0.2 Línea base: `dotnet build KUtilitiesCore.sln --no-incremental` (0 warnings) y `dotnet test --project KUtilitiesCore.LoggerTests` (anotar correctas, omitidas y fallidas)

## 1. Pruebas que fallan primero (`KUtilitiesCore.LoggerTests`)

- [x] 1.1 `SqlLoggerIntegrationEnvironment` (design D4): lee `KUTILS_IT_SQL_CONNECTION` y, si falta, llama a `Assert.Inconclusive` con mensaje en español; desactiva el pool, crea opciones con nombres `LogIt_<guid>`, lee filas con `SqlCommand` parametrizado y borra en `Dispose` cada tabla creada (nombre escapado). Verificar que sin la variable las pruebas quedan `Inconclusive`
- [x] 1.2 `SqlLoggerIntegrationTests`, requisito «Valores escritos con el tipo de su columna»: precisión de `Timestamp` (tres entradas, ventana antes/después y al menos una que no sea un valor redondeado a `datetime`), mensaje de 10 000 caracteres y excepción. Verificar el **rojo** de la precisión
- [x] 1.3 Requisitos «Los valores nulos se guardan como NULL» y «Textos más largos que su columna se recortan»: usuario nulo, sin excepción, `ApplicationName` de 150 y usuario de 300 caracteres. Verificar el rojo de usuario nulo y de los textos largos
- [x] 1.4 Requisito «Nombres de esquema y tabla seguros»: tabla `Log]It'<guid>`, intento de inyección con tabla centinela y nombres simples (regresión). Verificar el rojo de los dos primeros
- [x] 1.5 Requisito «La tabla se valida una vez por destino»: misma categoría con otra tabla (rojo), otra categoría con el mismo destino, destino que falla y luego responde (base inexistente que la prueba crea después, o `Inconclusive` si el usuario de la variable no puede crear bases) y `AutoCreateTable = false`
- [x] 1.6 Requisito «Los errores de escritura no se propagan»: prueba **sin** la variable con `Server=127.0.0.1,1;Connect Timeout=1`; registrar no lanza (debe pasar ya hoy: regresión)

## 2. Corrección (`KUtilitiesCore.Logger`)

- [x] 2.1 Constantes de tamaño de columna compartidas por el `CREATE TABLE` y el `INSERT`; `WriteLog` con parámetros tipados y `DBNull.Value` para los nulos (design D1). Verificar que pasan 1.2 y 1.3
- [x] 2.2 `QuoteIdentifier` y nombre calificado calculado en el constructor; `OBJECT_ID(@objectName, N'U')` parametrizado en `EnsureDatabaseCreated` (D2). Verificar 1.4
- [x] 2.3 `SqlLogTableRegistry` interno (clave por cadena de conexión, esquema y tabla; `HashSet` con `lock`; un fallo no se registra) y retirar `_tableValidated`/`_lock` de `SqlLogger<T>` (D3). Verificar 1.5
- [x] 2.4 Mensajes de `Debug` en español y sin la cadena de conexión; XML docs en español (`<remarks>` de `SqlLogger<T>` y de `EnsureDatabaseCreated`). Verificar `dotnet build KUtilitiesCore.Logger --no-incremental` con 0 warnings (`netstandard2.0`)

## 3. Revisar y actualizar las pruebas unitarias existentes (OBLIGATORIO)

- [x] 3.1 Revisar `SqlLoggerTests` (`Provider_Name_IsCorrect`, `Provider_Throws_If_ConnectionString_Empty` y la ignorada `CreateLogger_And_LogMessage_ToSql`) y las demás pruebas de `LoggerTests`: ninguna aserción se elimina ni se debilita y siguen en verde

## 4. Ejecutar las pruebas (OBLIGATORIO)

- [x] 4.1 `dotnet test --project KUtilitiesCore.LoggerTests` con y sin `KUTILS_IT_SQL_CONNECTION`: con ella, todas las nuevas en verde; sin ella, `Inconclusive` salvo 1.6
- [x] 4.2 `dotnet build KUtilitiesCore.sln --no-incremental` en `Debug` y `Release` (0 errores, 0 warnings) y `dotnet test --solution KUtilitiesCore.sln` sin regresiones respecto de 0.2
- [x] 4.3 Reporte `openspec/changes/fix-sqllogger-sql-client/reports/AAAA-MM-DD-paso-N+1-verificacion-de-pruebas-unitarias-y-bd.md`: comandos, rojo y verde, base usada (sin credenciales), tablas creadas y borradas, y qué no verifica la CI

## 5. Documentación (OBLIGATORIO)

- [x] 5.1 `docs/sql-client-standards.md`: quitar de §9 la fila de `SqlLogger` y, en §2, que `SqlLogger` valida la tabla una vez por destino
- [x] 5.2 Wiki `docs/KUtilitiesCore.Logger.md`: comportamiento de `SqlLogger` (tipos, recorte, nulos, validación por destino) y quitar de «Qué NO hacer» la advertencia de que `SchemaName`/`TableName` se interpolan (siguen sin poder venir de la entrada del usuario, pero ya no permiten inyección)
- [x] 5.3 `AGENTS.md` §6 y `docs/development_guide.md` §4: `KUTILS_IT_SQL_CONNECTION` también activa las pruebas de integración de `LoggerTests`
- [x] 5.4 `docs/PLAN.md` (`P-16`: `SqlLogger` hecho; cerrar `P-16` si `fix-dal-sql-parameters` ya está aplicado) y entrada en `docs/WORKLOG.md`

## 6. Hallazgos de la revisión adversarial (2026-12-05)

- [x] 6.1 (H1-H3) Pruebas de otra cadena de conexión, fracción bajo 1 ms, `EventId` y columnas de la tabla creada; verificar que cada una falla con su mutante
- [x] 6.2 (H7) Prueba de la limpieza del entorno (rojo) y `Dispose` que intenta todos los borrados
- [x] 6.3 (H4-H6) Spec, `proposal.md`, `design.md`, XML docs y wiki
- [x] 6.4 Compilación `Debug` y `Release` sin warnings, suite completa, reporte y bitácora

## Workflow follow-up

- Commit `fix(KUtilitiesCore.Logger): escribir el registro sql con parametros tipados y nombres seguros` y PR contra `Dev-NET10`, con el recorte de textos largos en la descripción.
- `adversarial-review` en otra sesión antes de archivar.
- Archivar con `openspec-archive-change` y commit `docs(openspec): archivar cambio fix-sqllogger-sql-client y sincronizar specs`.
