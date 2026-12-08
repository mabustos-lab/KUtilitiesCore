# Verificación de pruebas unitarias — `fix-wizard-revalidation-followups` (2026-12-07)

## Comandos y resultados

| Comando | Resultado |
| :--- | :--- |
| `dotnet build KUtilitiesCore.sln --no-incremental -c Debug` | 0 advertencias, 0 errores (35 s) |
| `dotnet build KUtilitiesCore.sln --no-incremental -c Release` | 0 advertencias, 0 errores (28 s) |
| `dotnet test --project KUtilitiesCore.DataTests` | 56 pruebas |
| `dotnet test --project KUtilitiesCore.Data.WPFTests` | 120 de 120 |
| `dotnet test --project KUtilitiesCore.Data.WinTests` | 55 de 55 |
| `dotnet test --solution KUtilitiesCore.sln` | 733 pruebas: 666 correctas, 67 omitidas, 0 fallidas (40 s) |
| `openspec validate fix-wizard-revalidation-followups --strict` | Válido |

Las omitidas son las de integración opcional (sin `KUTILS_IT_*`); este change no toca esas capas.

## Pruebas existentes cambiadas (tarea 4.1)

Solo el texto esperado del aviso en segundo plano (ahora menciona Ctrl+D):

- `BackgroundFailure` en `ImportWizardValidationViewModelTests`.
- `BackgroundFailureNotice` en `ImportWizardFormTests`.

Ninguna otra prueba existente fijaba el comportamiento anterior.

## Mutaciones (tarea 4.2)

Aplicadas de forma temporal y revertidas; todas detectadas.

| Mutación | Pruebas que fallan |
| :--- | :--- |
| Quitar `ClearErrors()` en `ImportManager.ReadData` | 2 |
| Quitar `ClearErrors()` al borrar en el orquestador | 3 |
| Disparar `ErrorsChanged` dentro del `try` | 9 |
| Quitar el atajo Ctrl+D de WinForms | 1 |

## Notas

- `NarrowForm_KeepsTheNoticeInTheStatusBar` es una guarda del comportamiento existente: pasaba antes del cambio (ver D5 de `design.md`).
- No se verificó con una pulsación real de Ctrl+D en WPF: la prueba comprueba el `KeyBinding` y su comando. Lo cubre el checklist manual.
