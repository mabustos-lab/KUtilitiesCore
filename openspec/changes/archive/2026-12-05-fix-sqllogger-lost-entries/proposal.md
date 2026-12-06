# Proposal

## Why

La revisión adversarial de `fix-sqllogger-sql-client` (archivado en `openspec/changes/archive/2026-12-05-fix-sqllogger-sql-client`) dejó dos comportamientos previos de `SqlLogger` que pierden entradas sin que el consumidor lo note (backlog `P-18` y `P-19` de `docs/PLAN.md`):

- **`P-18`:** si el delegado `SqlLoggerOptions.ResolveUser` lanza, la excepción sale de `GetSafeResolveduser()` (que, pese al nombre, no la captura), llega al `catch` general de `WriteLog` y se pierde la entrada completa; solo queda una línea en `Debug`.
- **`P-19`:** `SqlLogTableRegistry` recuerda un destino validado para todo el proceso y la tabla solo se comprueba al construir el logger. Si después se borra la tabla (o no existía y el servidor estaba caído al construir el logger), cada `INSERT` falla con el error 208 y las entradas se pierden hasta reiniciar el proceso.

Un destino de logging debe perder lo menos posible: ambos casos tienen una recuperación barata que no cambia la API.

## What Changes

- **`P-18` (decisión del desarrollador, 2026-12-05):** un fallo al resolver el usuario (el delegado `ResolveUser` o, sin delegado, `Environment.UserName`) no pierde la entrada: se registra con `UserName` `NULL` y el fallo se escribe en `Debug`, en español, con el tipo de la excepción y sin su mensaje.
- **`P-19` (decisión del desarrollador, 2026-12-05):** con `AutoCreateTable = true`, si un `INSERT` falla porque la tabla no existe (algún `SqlError` con número 208), el logger olvida el destino en el registro, vuelve a comprobar y crear la tabla, y reintenta ese `INSERT` **una sola vez**. Las escrituras normales no hacen consultas de esquema nuevas.
- Si varios procesos comparten la tabla y la crean a la vez, el que pierde la carrera (error 2714) comprueba que la tabla existe y continúa, sin perder su entrada (revisión adversarial, hallazgo 1).
- Con `AutoCreateTable = false`, o ante cualquier otro error (conexión, base inexistente, permisos, columnas distintas), el comportamiento no cambia: la entrada se pierde y el fallo va a `Debug`.
- Ningún error se propaga al llamador (contrato vigente).
- **Cambio de comportamiento observable, sin cambio de API:** una tabla de registro borrada mientras el proceso escribe vuelve a aparecer en la siguiente escritura. Quien borre la tabla para «apagar» el registro debe usar `AutoCreateTable = false` o dejar de crear loggers SQL. Va a las notas de la versión.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `sql-logger`: el requisito «La tabla se valida una vez por destino» pasa a admitir una nueva comprobación cuando una escritura informa que la tabla no existe; se añade el requisito «Un fallo al resolver el usuario no pierde la entrada».

## Impact

| Proyecto / capa | ¿Cambia? | Detalle |
| :--- | :--- | :--- |
| `KUtilitiesCore.Logger` (`netstandard2.0`) | Sí | `SqlLogger.cs` (resolución del usuario, detección del error 208 y reintento) y `SqlLogTableRegistry.cs` (operación interna para volver a validar un destino) |
| `KUtilitiesCore.LoggerTests` | Sí | Pruebas de integración opcionales nuevas (`KUTILS_IT_SQL_CONNECTION`) y, si hace falta, soporte de esquemas en `SqlLoggerIntegrationEnvironment` |
| `DataAccess`, `Dal`, `EfCore`, `Http` | No | `Logger` no depende de ellos y nada de su contrato cambia |
| `Data*`, `MVVM*`, UI (`Data.Win`, `Data.WPF`) | No | Sin relación con el registro SQL; no hay checklist manual de UI |
| `docs/adr/ARCHITECTURE.md` | No | §4 no tiene contrato de `SqlLogger` (vive en la spec `sql-logger` y en `docs/sql-client-standards.md` §2); no se toca el archivo protegido y no aplica `Q-14` |
| `docs/sql-client-standards.md` §2 | Sí, con aprobación | La frase «valida su tabla una vez por destino; un fallo no se recuerda» se amplía con la nueva comprobación (el archivo se cambia solo por decisión del desarrollador) |

- **API pública:** sin cambios (`SqlLoggerOptions`, `ISqlLoggerService<T>`, `SqlLoggerServiceProvider` y `SqlLogger<T>` conservan sus miembros). Compatible a nivel binario y de código para los consumidores de NuGet; el cambio es de comportamiento (ver arriba).
- **Dependencias:** ninguna nueva. **Esquema:** sin cambios.

## Fuera de alcance

- Revalidar el esquema de la tabla (columnas o tipos distintos, error 207) o crear el esquema SQL si falta: la recreación falla, la entrada se pierde y el fallo va a `Debug`, como hoy.
- Reintentos por errores transitorios de conexión, colas o escritura asíncrona.
- Comprobar periódicamente la existencia de la tabla (coste por escritura, rechazado).
- Hacer visibles los fallos fuera de `Debug`. **Hallazgo:** `System.Diagnostics.Debug.WriteLine` es condicional a `DEBUG`, así que en el paquete publicado (compilado en `Release`) esos mensajes no existen y los fallos son totalmente silenciosos. Se propone como entrada nueva del backlog, no se corrige aquí.
- Cambiar el contrato de `ResolveUser` (tipo, nulabilidad o momento en que se invoca).
