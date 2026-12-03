# Informe del paso N+1: pruebas unitarias

- Fecha: 2026-12-03
- Cambio: eliminate-test-warnings
- Agente: Claude Code (Sonnet 5.5)
- Rama: `feature/eliminate-test-warnings`, desde `Dev-NET10` (`7463987`); cambios sin commit.
- Entorno: Windows 11, SDK 10.0.404, SQL Server local (`MSSQLSERVER`) en ejecución.

## Comandos ejecutados

Antes y después de las correcciones:

- `dotnet build KUtilitiesCore.sln --no-incremental -c Debug`
- `dotnet build KUtilitiesCore.sln --no-incremental -c Release`
- `dotnet test --solution KUtilitiesCore.sln`
- `dotnet test --solution KUtilitiesCore.sln --no-build --output Detailed`
- `dotnet test --solution KUtilitiesCore.sln --no-build --list-tests`
- `dotnet test --project KUtilitiesCore.DataAccessTests`

Solo después:

- `dotnet test --solution KUtilitiesCore.sln -c Release --no-build --output Detailed`
- `dotnet test --project <proyecto> --no-build` en los cinco proyectos modificados.

## Warnings de compilación

| Configuración | Antes | Después |
| :--- | :--- | :--- |
| `Debug` | 30 warnings, 0 errores | 0 warnings, 0 errores |
| `Release` | 30 warnings, 0 errores | 0 warnings, 0 errores |

## Resultados de las pruebas unitarias

| Ejecución | Total | Correctas | Fallidas | Omitidas |
| :--- | :--- | :--- | :--- | :--- |
| Antes (`Debug`) | 475 | 470 | 0 | 5 |
| Después (`Debug`) | 475 | 470 | 0 | 5 |
| Después (`Release`) | 475 | 470 | 0 | 5 |

En `Release` no se registró el resultado de las pruebas antes de las correcciones; la comparación de `Release` es contra la línea base de `Debug`.

Proyectos modificados (después):

| Proyecto | Total | Correctas | Omitidas |
| :--- | :--- | :--- | :--- |
| `KUtilitiesCore.DataTests` | 42 | 42 | 0 |
| `KUtilitiesCore.DataAccessTests` | 48 | 48 | 0 |
| `KUtilitiesCore.GitHubUpdaterTests` | 260 | 257 | 3 |
| `KUtilitiesCore.LoggerTests` | 12 | 11 | 1 |
| `KUtilitiesCore.MVVMTests.EventCommandBinder` | 13 | 13 | 0 |

Comparación automática entre antes y después, por ensamblado y nombre:

- Lista de `--list-tests`: 475 entradas, idénticas.
- Resultado de cada prueba: 475 entradas, idénticas en `Debug` y en `Release`.

## Pruebas omitidas (las mismas antes y después)

| Prueba | Motivo |
| :--- | :--- |
| `CreateLogger_And_LogMessage_ToSql` | `[Ignore]`: requiere SQL Server local configurado. |
| `GitHubUpdateServiceTest` | Integración opcional: falta `KUTILS_IT_GITHUB_TOKEN`. |
| `PrivateRepository_CheckAndDownloadWithChecksum` | Integración opcional: falta `KUTILS_IT_GITHUB_TOKEN`. |
| `CreateWithDpapi_OnNonWindows_ThrowsPlatformNotSupported` | Solo fuera de Windows. |
| `GetDPAPIEncryptionService_OnNonWindows_ThrowsPlatformNotSupported` | Solo fuera de Windows. |

## Qué no verifica la CI

Las pruebas de `DataAccessTests` que se omiten en GitHub Actions (`GITHUB_ACTIONS=true`), entre ellas las de `DaoContextTests`, `DaoUOWTests` y `SecureConnectionBuilderTests` que usan SQL Server, solo se verificaron en local: 48 de 48 correctas y ninguna omitida, antes y después. La CI no detectaría un error en la inicialización que se movió al constructor.

## Revisión de las correcciones

- Sin `NoWarn`, `#pragma`, operador `!` ni `= null!` nuevos; ningún `.csproj` cambia.
- Ninguna aserción modificada o eliminada. Se agregan dos `Assert.IsNotNull` sobre `TestRunDirectory` (D2).
- En `DaoUOWTests.Cleanup` se quitó `_uow = null`, porque el campo ya no es anulable.
- En `DaoContextTests` se quitó un comentario que justificaba un builder local por la nulabilidad del campo.

## Base de datos

El change no modifica código que acceda a datos y no se pidió una prueba manual contra SQL Server, por lo que no se compara el estado de la base de datos.

## Resultado

- Estado del paso N+1: APROBADO
- Problemas de bloqueo: ninguno
