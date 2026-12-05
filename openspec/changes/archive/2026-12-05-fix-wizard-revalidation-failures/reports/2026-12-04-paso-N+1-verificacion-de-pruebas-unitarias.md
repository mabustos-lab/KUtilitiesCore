# Informe del paso N+1: pruebas unitarias

- Fecha: 2026-12-04
- Cambio: fix-wizard-revalidation-failures
- Agente: Claude Code (Claude Sonnet 5.5)
- Rama: `fix/fix-wizard-revalidation-failures` (desde `ce99f33` de `Dev-NET10`), sin commit

## Comandos ejecutados
- `dotnet test --solution KUtilitiesCore.sln` (línea base, antes de los cambios)
- `dotnet test --project KUtilitiesCore.DataTests`
- `dotnet test --project KUtilitiesCore.Data.WPFTests`
- `dotnet test --project KUtilitiesCore.Data.WinTests`
- `dotnet build KUtilitiesCore.sln --no-incremental -c Debug`
- `dotnet build KUtilitiesCore.sln --no-incremental -c Release`
- `dotnet test --solution KUtilitiesCore.sln`

## Compilación
- `Debug`: 0 advertencias, 0 errores.
- `Release`: 0 advertencias, 0 errores.

## Resultados de las pruebas unitarias
| Alcance | Total | Aprobadas | Fallidas | Omitidas |
|---|---|---|---|---|
| Línea base (solución) | 552 | 536 | 0 | 16 |
| `DataTests` | 54 | 54 | 0 | 0 |
| `Data.WPFTests` | 93 | 93 | 0 | 0 |
| `Data.WinTests` | 43 | 43 | 0 | 0 |
| Solución completa | 586 | 570 | 0 | 16 |

## Rojo antes de implementar
- `ImportManagerTests`: 5 fallos con `DeletedRowInaccessibleException`. El caso de la fila retirada (CSV) ya pasaba.
- Orquestador: las pruebas no compilaban por faltar `ActiveRowCount` y, después, `IsBackground`.
- Vistas: 2 fallos en WPF y 2 en WinForms (diálogo en el fallo en segundo plano y aviso «sin filas» con filas borradas pendientes). Los casos CSV de borrado ya pasaban gracias al orquestador.

## Notas
- Las pruebas de desuscripción (`RowDeleted_AfterReset...`, `...OnPreviousTable...`, `...AfterDispose...`) son guardas: pasan también sin suscripción alguna.
- Prueba añadida fuera de `tasks.md`: `DeleteCommand_RemovesTheInvalidRowAndRevalidates` borra con el comando de la grilla en la ventana WPF mostrada, con y sin filtro de errores. Se escribió después del código.
- La tecla Supr real y el aspecto de ambos asistentes quedan para el checklist manual.

## Repetición tras D6: detalle al pulsar el aviso (2026-12-05)
Mismos comandos de compilación y de pruebas.

| Alcance | Total | Aprobadas | Fallidas | Omitidas |
|---|---|---|---|---|
| `Data.WPFTests` | 100 | 100 | 0 | 0 |
| `Data.WinTests` | 49 | 49 | 0 | 0 |
| Solución completa | 599 | 583 | 0 | 16 |

- Compilación `Debug` y `Release`: 0 advertencias, 0 errores.
- Rojo antes de implementar: `Data.WPFTests` no compilaba (faltaban `HasErrorDetail` y `ShowErrorDetailCommand`); en `Data.WinTests`, 7 fallos porque el aviso no era un enlace.
- Ajuste de una aserción tras implementar: al quitar el archivo en WinForms la etiqueta queda oculta pero conserva su texto; la prueba comprueba lo que se ve.
- El aspecto del enlace en ambos asistentes no se revisó visualmente: queda para el checklist manual.

## Repetición tras la revisión adversarial (2026-12-05)
La revisión (veredicto: rechazado para archivar, por H1 y H2) no halló defectos de código en los criterios revisados. Se corrigieron H1 a H5.

| Alcance | Total | Aprobadas | Fallidas | Omitidas |
|---|---|---|---|---|
| `Data.WPFTests` (`Debug` y `Release`) | 103 | 103 | 0 | 0 |
| `Data.WinTests` | 49 | 49 | 0 | 0 |
| Solución completa | 602 | 586 | 0 | 16 |

- Compilación `Debug` y `Release`: 0 advertencias, 0 errores.
- H1 y H4: `MODIFIED` en las specs `import-wizard` e `import-wizard-core`.
- H2 y H3: tres pruebas nuevas. Cada una falló al quitar temporalmente su protección (desuscripción en `Reset`, desuscripción en `Dispose` y guarda por filas vigentes); el código se restauró.
- H5: rojo con `FailedImmediateRevalidation_OffersTheDetailOnClick` (aviso sin detalle) y verde tras el cambio. Sustituye el caso que esperaba perder el enlace en esa ruta.

## Resultado
- Estado del paso N+1: APROBADO
- Problemas de bloqueo: ninguno
- Checklist manual: el desarrollador repitió el bloque «Regla que lanza» y lo informó correcto (2026-12-05).
