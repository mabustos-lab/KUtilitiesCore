# Informe del paso N+1: pruebas unitarias

- Fecha: 2026-12-03
- Cambio: data-wpf-localize-ui-texts
- Agente: Claude Code (Sonnet 5.5)

## Comandos ejecutados

- `dotnet test --project KUtilitiesCore.Data.WPFTests`
- `dotnet build KUtilitiesCore.sln --no-incremental -c Debug` y `-c Release`
- `dotnet test --solution KUtilitiesCore.sln`

## Resultados

- Pruebas específicas (`Data.WPFTests`): 34 aprobadas, 0 fallidas, 0 omitidas.
- Compilación `Debug` y `Release`: 0 errores, 0 warnings.
- Suite completa: 498 en total, 482 aprobadas, 0 fallidas, 16 omitidas (no se revisó una a una el motivo de las omitidas; este change solo toca `Data.WPF` y sus pruebas).

## Ciclo TDD

- Recurso: la prueba no compiló antes de crear `Strings` (`CS0234`).
- XAML: la prueba de literales falló con 27 literales antes de migrar.
- `titleDialog`: la prueba falló porque el valor por omisión era el literal.
- Etiquetas de las vistas, aviso con número de errores, separadores y filtro de apertura son pruebas de caracterización: pasaban antes de migrar el código y siguen pasando.

## Búsqueda de literales (tarea 3.5)

El único texto de interfaz que queda como literal es `FieldMappingItem.IgnoreSourceColumn` («(Ignorar)»). Lo demás son extensiones y patrones de archivo, nombres de comandos y de propiedades, y un mensaje de `Debug.WriteLine` (log, fuera de alcance).

## Sin cubrir por pruebas automáticas

Los diálogos de `Exporter` (`MessageBox` y guardado): se verifican con el checklist manual.

## Resultado

- Estado del paso N+1: APROBADO
- Problemas de bloqueo: ninguno
