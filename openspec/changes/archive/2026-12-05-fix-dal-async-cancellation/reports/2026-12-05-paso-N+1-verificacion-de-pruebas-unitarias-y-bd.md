# Paso N+1: verificación de pruebas unitarias y de base de datos

**Change:** `fix-dal-async-cancellation` · **Fecha:** 2026-12-05 · **Rama:** `fix/fix-dal-async-cancellation`

## Base usada

SQL Server local, base `tempdb`, autenticación integrada (sin credenciales):

```powershell
$env:KUTILS_IT_SQL_CONNECTION = "Server=localhost;Database=tempdb;Integrated Security=true;TrustServerCertificate=true"
```

## Línea base

| Comando | Resultado |
| :--- | :--- |
| `dotnet build KUtilitiesCore.sln --no-incremental` | 0 warnings, 0 errores |
| `dotnet test --project KUtilitiesCore.DataAccessTests` con la variable | 103: 103 correctas |
| Igual, sin la variable | 103: 84 correctas, 19 omitidas |

## S1: forma de la `SqlException` al cancelar

`WAITFOR DELAY` cancelado a los 200 ms produce dos `SqlError`, ambos con `Number=0` y `Class=11` («Se produjo un error grave en el comando actual…» y «Operación cancelada por el usuario.»). Se cumple el supuesto: ninguno es un error del servidor según design D2.

## Rojo y verde

- Rojo (`DaoContextCancellationTests`, 13 pruebas): 8 fallan (los cuatro métodos, la `DbException` de otro proveedor y las dos extensiones reciben `DataAccessException`; falta el registro `Debug`); 5 de regresión pasan.
- Verde tras la corrección: 13 de 13.
- En la primera ejecución de la solución en `Release` falló `SetSessionContextAsync_CanceledDuringExecution_EndsCanceled`: el temporizador de 50 ms podía cancelar antes de que empezara el comando. Las pruebas unitarias cancelan ahora cuando el proveedor simulado indica que empezó, y las de integración abren la conexión antes de armar el temporizador.

## Resultado final

| Comando | Resultado |
| :--- | :--- |
| `dotnet build KUtilitiesCore.sln --no-incremental` (`Debug` y `Release`) | 0 warnings, 0 errores |
| `dotnet test --solution KUtilitiesCore.sln` (`Debug` y `Release`) con la variable | 687: 682 correctas, 5 omitidas, 0 fallidas |
| `dotnet test --project KUtilitiesCore.DataAccessTests -c Release`, 5 veces | 125 de 125 en cada una |
| Igual en `Debug`, sin la variable | 125: 97 correctas, 28 omitidas |
| Solo `DaoCancellationIntegrationTests`, sin la variable | 9 de 9 `Inconclusive` |

- **S3:** confirmado; tras cancelar, `@@TRANCOUNT` es 1 y liberar sin `Commit` revierte la fila.
- **S4:** confirmado; el mismo contexto ejecuta `SELECT 1` después de cancelar.
- **Pruebas existentes:** no se modificó ningún archivo de pruebas previo y ninguno esperaba `DataAccessException` al cancelar.

## Qué no verifica la CI

La CI no define `KUTILS_IT_SQL_CONNECTION`: la señal de atención real, la forma de la `SqlException`, el error del servidor con el token cancelado, la transacción y el estado de la conexión quedan sin verificar allí. Tampoco se probó `XACT_ABORT ON` ni la cancelación durante la lectura de filas (fuera de alcance).
