# github-release-discovery Specification

## Purpose

Define cómo `KUtilitiesCore.GitHubUpdater` descubre la release candidata a actualización en un repositorio de GitHub, público o privado: interpretación SemVer de los tags, canales estable y de prelanzamientos, elección por mayor versión y errores distinguibles de la consulta.

## Requirements

### Requirement: Versión semántica con prelanzamiento
`SemanticVersion` DEBE (MUST) interpretar `[v|V]MAJOR.MINOR.PATCH[-prerelease][+build]` según SemVer 2.0.0 y compararse con su precedencia: una versión con prelanzamiento es menor que la misma sin él, los identificadores numéricos se comparan como números y los alfanuméricos en orden ordinal; los metadatos `+build` no intervienen.

#### Scenario: Matriz de precedencia
- **WHEN** se comparan `1.2.3-rc.1` con `1.2.3`, `1.2.3-rc.2` con `1.2.3-rc.1`, `1.2.4` con `1.2.3` y `1.2.3-rc.10` con `1.2.3-rc.2`
- **THEN** resultan `1.2.3-rc.1 < 1.2.3`, `1.2.3-rc.2 > 1.2.3-rc.1`, `1.2.4 > 1.2.3` y `1.2.3-rc.10 > 1.2.3-rc.2`

#### Scenario: Prefijo y metadatos de compilación
- **WHEN** se interpretan `v1.2.3`, `V1.2.3`, `1.2.3` y `1.2.3+build.7`
- **THEN** las cuatro versiones son iguales en precedencia

#### Scenario: Texto que no es SemVer
- **WHEN** se intenta interpretar `1.2`, `1.2.3.4`, `01.2.3`, `1.2.3-`, `release-1.2.3`, una cadena vacía o `null`
- **THEN** `TryParse` devuelve `false` sin lanzar, y `Parse` lanza `FormatException` con un mensaje en español que incluye el texto recibido

### Requirement: Compatibilidad del analizador de versiones existente
`IVersionParser`, `DefaultVersionParser` y su resultado `System.Version` DEBEN (MUST) conservar su firma y su comportamiento actuales; la comparación SemVer es aditiva y solo la usan las APIs nuevas.

#### Scenario: DefaultVersionParser sin cambios
- **WHEN** `DefaultVersionParser.Parse("v1.2.3-qa")` y `GetChannel("v1.2.3-qa")` se ejecutan después del change
- **THEN** devuelven `new Version(1, 2, 3)` y `"qa"`, como antes

### Requirement: Tags inválidos ignorados
Durante la búsqueda de actualizaciones, toda release cuyo tag no sea SemVer válido DEBE (MUST) excluirse de la elección y registrarse como advertencia en `System.Diagnostics.Trace` con el tag afectado; NO DEBE (MUST NOT) tratarse como versión `0.0.0` ni provocar un error.

#### Scenario: Release con tag no SemVer
- **GIVEN** las releases publicadas `v1.0.0` y `nightly-2026-11-30`
- **WHEN** se busca una actualización desde `0.9.0`
- **THEN** la candidata es `v1.0.0` y se registra una advertencia que menciona `nightly-2026-11-30`

#### Scenario: Ninguna release con tag válido
- **GIVEN** solo releases con tags no SemVer
- **WHEN** se busca una actualización
- **THEN** no hay candidata y el resultado es "sin actualización", no un error

### Requirement: Canal estable
Con `ReleaseChannel.Stable` (valor por defecto de `GitHubUpdateOptions`), la búsqueda DEBE (MUST) considerar solo releases con `Prerelease = false`, `Draft = false` y una versión SemVer sin identificador de prelanzamiento.

#### Scenario: Estable ignora prelanzamientos y borradores
- **GIVEN** las releases `v1.2.3` (estable), `v1.3.0-rc.1` (`Prerelease = true`) y `v1.4.0` (`Draft = true`)
- **WHEN** se busca una actualización desde `1.0.0` en el canal estable
- **THEN** la candidata es `v1.2.3`

#### Scenario: Tag con prelanzamiento marcado como estable
- **GIVEN** la release `v2.0.0-rc.1` con `Prerelease = false`
- **WHEN** se busca en el canal estable
- **THEN** la release se excluye

### Requirement: Canal de prelanzamientos
Con `ReleaseChannel.PreRelease`, la búsqueda DEBE (MUST) considerar las releases estables y las de prelanzamiento publicadas; NUNCA DEBE (MUST NOT) considerar releases con `Draft = true`.

#### Scenario: Prelanzamiento más reciente
- **GIVEN** las releases `v1.2.3` (estable) y `v1.3.0-rc.1` (`Prerelease = true`)
- **WHEN** se busca desde `1.2.3` en el canal de prelanzamientos
- **THEN** la candidata es `v1.3.0-rc.1`

#### Scenario: De candidata a versión final
- **GIVEN** las releases `v1.3.0-rc.2` (`Prerelease = true`) y `v1.3.0` (estable)
- **WHEN** se busca desde `1.3.0-rc.2` en el canal de prelanzamientos
- **THEN** la candidata es `v1.3.0`

#### Scenario: Borrador nunca ofrecido
- **GIVEN** la release `v9.0.0` con `Draft = true` y ninguna otra superior a la actual
- **WHEN** se busca en el canal de prelanzamientos
- **THEN** no hay candidata

### Requirement: Filtro de canal por texto heredado
Si `IAppUpdateInfo.UpdateChannel` no está vacío, la búsqueda nueva DEBE (MUST) aplicar además el filtro heredado: conservar solo las releases cuyo tag contiene ese texto sin distinguir mayúsculas.

#### Scenario: Texto de canal combinado con el canal estable
- **GIVEN** `UpdateChannel = "prod"` y las releases estables `v1.1.0+prod` y `v1.2.0+qa`
- **WHEN** se busca desde `1.0.0` en el canal estable
- **THEN** la candidata es `v1.1.0+prod`

#### Scenario: Sufijo de canal heredado en el canal estable
- **GIVEN** `UpdateChannel = "qa"` y la release `v1.1.0-qa` con `Prerelease = false`
- **WHEN** se busca en el canal estable
- **THEN** la release se excluye, porque `-qa` es un identificador de prelanzamiento en SemVer; el consumidor que use sufijos debe elegir `ReleaseChannel.PreRelease`

#### Scenario: Texto de canal en blanco
- **GIVEN** `UpdateChannel` formado solo por espacios
- **WHEN** se busca una actualización
- **THEN** no se aplica el filtro de texto

### Requirement: Elección por mayor versión
Entre las releases elegibles, la candidata DEBE (MUST) ser la de mayor `SemanticVersion`, sin importar la fecha de creación o publicación; DEBE (MUST) ofrecerse solo si es estrictamente mayor que `IAppUpdateInfo.AppVersion`.

#### Scenario: Parche de una línea anterior publicado después
- **GIVEN** `v2.0.0` publicada el 2026-11-01 y `v1.9.5` publicada el 2026-11-20, ambas estables
- **WHEN** se busca desde `1.9.0`
- **THEN** la candidata es `v2.0.0`

#### Scenario: Ya actualizado
- **GIVEN** la mayor release elegible es `v1.2.3`
- **WHEN** se busca desde `1.2.3` o desde `1.3.0`
- **THEN** no hay candidata

#### Scenario: Repositorio sin releases
- **GIVEN** la API devuelve una lista vacía
- **WHEN** se busca una actualización
- **THEN** no hay candidata y no se produce error

#### Scenario: Muchas releases
- **GIVEN** la API devuelve 100 releases con versiones en orden aleatorio
- **WHEN** se busca una actualización
- **THEN** la candidata es la de mayor versión entre las elegibles

### Requirement: Versión actual inválida
Si `IAppUpdateInfo.AppVersion` no es SemVer válido, `FindUpdateAsync` DEBE (MUST) lanzar `GitHubUpdateException` con `Reason = InvalidConfiguration` y un mensaje en español que incluya el valor recibido, sin consultar GitHub.

#### Scenario: Versión de cuatro partes
- **GIVEN** `AppVersion = "1.2.3.0"`
- **WHEN** se llama a `FindUpdateAsync`
- **THEN** se lanza `GitHubUpdateException` con `Reason = InvalidConfiguration` y no se envía ninguna solicitud HTTP

### Requirement: Errores tipados de la consulta
`FindUpdateAsync` y `GitHubUpdateService.GetReleasesAsync` DEBEN (MUST) lanzar `GitHubUpdateException` con un `Reason` que identifique la causa, `StatusCode` cuando hubo respuesta, la excepción original como `InnerException` y un mensaje en español sin el token.

#### Scenario: Credenciales rechazadas
- **WHEN** GitHub responde 401
- **THEN** se lanza `GitHubUpdateException` con `Reason = Unauthorized` y `StatusCode = 401`

#### Scenario: Acceso denegado
- **WHEN** GitHub responde 403 sin encabezado `x-ratelimit-remaining: 0` ni `retry-after`
- **THEN** se lanza `GitHubUpdateException` con `Reason = Forbidden`

#### Scenario: Límite de tasa
- **WHEN** GitHub responde 403 o 429 con `x-ratelimit-remaining: 0` o con `retry-after`
- **THEN** se lanza `GitHubUpdateException` con `Reason = RateLimited`

#### Scenario: Repositorio inexistente o sin acceso
- **WHEN** GitHub responde 404
- **THEN** se lanza `GitHubUpdateException` con `Reason = NotFound`

#### Scenario: Falla de red
- **WHEN** el envío lanza `HttpRequestException`
- **THEN** se lanza `GitHubUpdateException` con `Reason = Network` y la excepción original como `InnerException`

#### Scenario: Tiempo de espera agotado
- **WHEN** la solicitud se cancela por el tiempo de espera del cliente HTTP y no por el `CancellationToken` del llamador
- **THEN** se lanza `GitHubUpdateException` con `Reason = Timeout`

#### Scenario: Respuesta inesperada
- **WHEN** GitHub responde 500 o un cuerpo que no es una lista JSON de releases
- **THEN** se lanza `GitHubUpdateException` con `Reason = InvalidResponse`

#### Scenario: Proveedor de token sin token disponible
- **WHEN** el `IGitHubTokenProvider` lanza al pedirle el token
- **THEN** se lanza `GitHubUpdateException` con `Reason = TokenUnavailable` sin consultar GitHub

### Requirement: URL de la API segura
Las APIs nuevas de consulta DEBEN (MUST) exigir que `API_URL` sea una URL absoluta `https`; en otro caso, y también si faltan propietario o repositorio, DEBEN (MUST) lanzar `GitHubUpdateException` con `Reason = InvalidConfiguration` sin consultar al proveedor ni enviar solicitudes.

#### Scenario: API_URL sin cifrado
- **GIVEN** `API_URL = "http://ghe.example.com/api/v3"`
- **WHEN** se llama a `GetReleasesAsync`
- **THEN** se lanza `GitHubUpdateException` con `Reason = InvalidConfiguration` y no se envía ninguna solicitud

### Requirement: Cancelación en las APIs que lanzan
Las APIs nuevas que lanzan DEBEN (MUST) aceptar `CancellationToken` y, si el llamador lo cancela, propagar `OperationCanceledException` sin envolverla en `GitHubUpdateException`.

#### Scenario: Cancelación del llamador
- **WHEN** el token del llamador se cancela durante `FindUpdateAsync`
- **THEN** se lanza `OperationCanceledException`

### Requirement: Comprobación sin excepciones
`TryCheckForUpdatesAsync(CancellationToken)` DEBE (MUST) devolver siempre un `UpdateCheckResult` y NUNCA lanzar: `UpdateAvailable` con la release candidata, `UpToDate` si no la hay, o `Failed` con el `Reason`, `StatusCode` y la excepción de la falla; la cancelación del llamador produce `Failed` con `Reason = Canceled`.

#### Scenario: Estados distinguibles
- **WHEN** la consulta termina con 401, 403, 404, límite de tasa, tiempo de espera, cancelación del llamador y falla del proveedor de token
- **THEN** el resultado es `Failed` con `Reason` `Unauthorized`, `Forbidden`, `NotFound`, `RateLimited`, `Timeout`, `Canceled` y `TokenUnavailable` respectivamente, y ninguno es `UpToDate`

#### Scenario: Actualización disponible
- **GIVEN** una release elegible mayor que la versión actual
- **WHEN** se llama a `TryCheckForUpdatesAsync`
- **THEN** el resultado es `UpdateAvailable` y `Release` contiene esa release

#### Scenario: Llamadas concurrentes
- **WHEN** se invoca `TryCheckForUpdatesAsync` diez veces en paralelo sobre la misma instancia
- **THEN** las diez llamadas devuelven el mismo estado sin excepciones

### Requirement: API de consulta heredada sin cambios
`GitHubUpdateService.GetLatestReleaseAsync()` y `GitHubUpdateManager.CheckForUpdatesAsync()` DEBEN (MUST) conservar su comportamiento: filtro por texto, orden por fecha, `null` ante cualquier error y comparación con `IVersionParser`.

#### Scenario: Error en la ruta heredada
- **WHEN** GitHub responde 401 a `GetLatestReleaseAsync()`
- **THEN** el método devuelve `null` sin lanzar
