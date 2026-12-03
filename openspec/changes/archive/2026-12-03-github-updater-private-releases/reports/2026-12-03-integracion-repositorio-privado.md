# Evidencia: integración contra un repositorio privado real (tarea 11.3)

- Fecha: 2026-12-03
- Cambio: `github-updater-private-releases`
- Ejecutada por: el desarrollador, en Windows con PowerShell 7.7.0. El agente redactó este reporte con la salida que le entregó y consultó los datos del release con `gh`.
- Código probado: rama `feature/github-updater-private-releases`, árbol de trabajo **sin commit** sobre `230ada0`.

## Repositorio y release

- Repositorio: `mabustos-lab/TestPrivateRelease` (visibilidad `PRIVATE`).
- Release: [`v1.0.0`](https://github.com/mabustos-lab/TestPrivateRelease/releases/tag/v1.0.0), publicado el 2026-12-03T05:56:09Z por el workflow `release.yml`; no es borrador ni prelanzamiento. Era el único release del repositorio.

| Asset | Tamaño (bytes) | SHA-256 según GitHub |
|---|---|---|
| `TestPrivateRelease-1.0.0-win-x64.zip` | 85364 | `d73fe4fcb3037640a05e018c6f5f4f97a84f1c30ba2f762cb8858513736bcbb2` |
| `SHA256SUMS.txt` | 103 | `96d6a7f3b56253862a036b8fb9a5cc5ab6b9d07488bff2ecb9d18ba54ed477bb` |

`SHA256SUMS.txt` lista para el zip el mismo hash que informa GitHub (comprobado aparte con `sha256sum -c`: `OK`).

## Configuración

Variables en un `.env` local en la raíz del repositorio (ignorado por Git; el agente no lo leyó): `KUTILS_IT_GITHUB_TOKEN` (token del desarrollador, valor no registrado), `KUTILS_IT_OWNER=mabustos-lab`, `KUTILS_IT_REPO=TestPrivateRelease`, `KUTILS_IT_ASSET_PATTERN=*.zip`. Se indicó crear un token *fine-grained* con acceso solo a ese repositorio y `Contents: read`; los permisos reales del token no se verificaron.

## Comando y salida

```powershell
dotnet test --project KUtilitiesCore.GitHubUpdaterTests --filter "FullyQualifiedName~PrivateRepositoryIntegrationTests" --output Detailed
```

```text
Ejecutando pruebas desde KUtilitiesCore.GitHubUpdaterTests\bin\Debug\net10.0\KUtilitiesCore.GitHubUpdaterTests.dll (net10.0|x64)
correcto PrivateRepository_CheckAndDownloadWithChecksum (3s 316ms)

Resumen de la serie de pruebas: Correcta!
  total: 1
  error: 0
  correcto: 1
  omitido: 0
  duración: 5s 821ms
```

La compilación previa mostró solo las dos advertencias `CS8618` preexistentes de `WildcardAssetSelectorTests.cs`.

## Qué demuestra

La prueba usa `AppVersion = 0.0.0`, canal `PreRelease` y `RequireChecksum = true`, con red real y el manejador HTTP propio de la biblioteca. Al pasar (`omitido: 0`):

- `TryCheckForUpdatesAsync` devolvió `UpdateAvailable` sobre el repositorio privado con el token del proveedor.
- `DownloadReleaseAssetAsync` leyó `SHA256SUMS.txt` y descargó por la API un asset que coincide con `*.zip`; la verificación SHA-256 no falló (una discrepancia habría lanzado `IntegrityFailure`).
- El archivo descargado existe y no está vacío.

La prueba no imprime el tag, el nombre del asset ni el hash obtenido: se deducen de que `v1.0.0` y su zip eran los únicos candidatos. Tampoco ejercita en vivo las rutas de error (401, 403, 404, límite de tasa); esas se cubren con el manejador falso.

## Limpieza posterior

El 2026-12-03 el desarrollador informó que eliminó el token de la prueba y el `.env`, y que eliminará `mabustos-lab/TestPrivateRelease`. Después de eso el enlace al release deja de funcionar: este reporte queda como registro.

## Resultado

**APROBADO.** Falta adjuntar este reporte al PR contra `Dev-NET10` cuando se cree.
