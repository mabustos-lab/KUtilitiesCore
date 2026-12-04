# Informe del paso N+1: pruebas unitarias

- Fecha: 2026-12-03
- Cambio: import-wizard-validate-on-load
- Agente: Claude Code (Claude Sonnet 5.5)
- Rama: `feature/import-wizard-validate-on-load` (desde `b0043e4`)

## Comandos ejecutados
- `dotnet build KUtilitiesCore.sln --no-incremental -c Debug`
- `dotnet build KUtilitiesCore.sln --no-incremental -c Release`
- `dotnet test --project KUtilitiesCore.DataTests`
- `dotnet test --project KUtilitiesCore.Data.WPFTests`
- `dotnet test --project KUtilitiesCore.Data.WinTests`
- `dotnet test --solution KUtilitiesCore.sln`

## Compilación
- `Debug`: 0 advertencias, 0 errores.
- `Release`: 0 advertencias, 0 errores.

## Resultados de las pruebas unitarias
| Alcance | Total | Aprobadas | Fallidas | Omitidas |
|---|---|---|---|---|
| `DataTests` | 48 | 48 | 0 | 0 |
| `Data.WPFTests` | 70 | 70 | 0 | 0 |
| `Data.WinTests` | 38 | 38 | 0 | 0 |
| Solución completa | 552 | 536 | 0 | 16 |

Las omitidas están fuera de los tres proyectos que toca este change.

## Expectativas modificadas
- `BtnImport_PerformClick_InvalidData_ShouldNotCloseWithOk` y `BtnImport_ModalDialog_InvalidData_ShouldNotCloseWithOk`: el botón queda deshabilitado (requisito «Importación deshabilitada mientras haya errores»).
- `CodeTextsTests`: el aviso de errores indica cuántos hay (requisito del mensaje de estado).

## Notas
- La primera versión del número de fila en WinForms (`CellFormatting` del encabezado) pasaba su prueba pero no dibujaba nada. La prueba se cambió para comprobar los píxeles dibujados, falló, y pasó al dibujar en `RowPostPaint`.
- Capturas de ambos asistentes con una demo temporal revisadas por el agente; no sustituyen el checklist manual.

## Corrección posterior al checklist manual
El desarrollador detectó que en WPF el cambio de mapeo no llegaba al ViewModel. Prueba que falla, corrección en `ImportWizardWindow.xaml`, build `Debug`/`Release` sin advertencias y suite repetida (las cifras de arriba son las de esta repetición).

## Correcciones tras la revisión adversarial (2026-12-04)
Pruebas nuevas para la lista de errores, la disponibilidad, la recuperación y el campo opcional; cuatro fallaban antes de corregir el código. Las cifras de arriba son las posteriores.

## Resultado
- Estado del paso N+1: APROBADO
- Problemas de bloqueo: ninguno
