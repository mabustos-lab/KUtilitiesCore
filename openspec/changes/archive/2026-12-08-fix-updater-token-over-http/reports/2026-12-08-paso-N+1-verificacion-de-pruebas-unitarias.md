# Verificación de pruebas unitarias — `fix-updater-token-over-http` (2026-12-08)

## Rojo antes de la corrección

`dotnet test --project KUtilitiesCore.GitHubUpdaterTests` con `TokenTransportTests` nueva: 269 pruebas, 6 con error (las cinco de `http`, una con dos casos): llegaba `token tok`.

## Después de la corrección

| Comando | Resultado |
| :--- | :--- |
| `dotnet test --project KUtilitiesCore.GitHubUpdaterTests` | 269 pruebas, 266 correctas, 3 omitidas, 0 con error |
| `dotnet build KUtilitiesCore.sln --no-incremental` (`Debug` y `Release`) | 0 errores, 0 warnings |
| `dotnet test --solution KUtilitiesCore.sln` | 822 pruebas, 755 correctas, 67 omitidas, 0 con error |
| `openspec validate fix-updater-token-over-http --strict` | válido |

## Mutantes sobre la regla (revertidos)

| Mutante | Resultado |
| :--- | :--- |
| Sin comprobar el esquema | Muere: 6 con error |
| `uri.Scheme.StartsWith("http")` | Muere: 6 con error |
| `!= Uri.UriSchemeHttps` | Muere: 15 con error |

## Pruebas existentes

No se eliminó ni se debilitó ninguna aserción. A `CreateIssueAsync_SendsProviderTokenInAuthorization` se le añadió la comprobación del esquema `https`.

## No ejecutado

Pruebas contra un GitHub real (`KUTILS_IT_*` sin definir).

## Tras la revisión adversarial

- Pruebas reforzadas con casos `ws://` (mueren los mutantes M1, M8 y M10 del informe) y con el resultado de la descarga redirigida.
- Solución: 825 pruebas, 758 correctas, 67 omitidas, 0 con errores; 0 warnings en `Debug` y `Release`.
