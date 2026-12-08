# Spec Delta: github-asset-download

## MODIFIED Requirements

### Requirement: Descarga heredada desde el manager
`GitHubUpdateManager.DownloadUpdateAsync` DEBE (MUST) descargar por la API si el proveedor devuelve un token y el asset trae `Url` `https`, y por `BrowserDownloadUrl` en otro caso, conservando su contrato: no lanza por fallos de descarga (los informa con `Failed`) y no verifica integridad. `DownloadUpdateAsync` y `DownloadAsync` solo envían `Authorization` en la primera solicitud y solo si su URL es `https`; nunca envían `Authorization` vacío.

#### Scenario: Repositorio privado con la API heredada
- **GIVEN** un proveedor que devuelve un token y un asset con `Url`
- **WHEN** se llama a `DownloadUpdateAsync` y la API responde 302 a una URL prefirmada
- **THEN** el archivo se descarga sin reenviar `Authorization` al host de la redirección

#### Scenario: Falla en la API heredada
- **WHEN** la descarga falla con 401 en `DownloadUpdateAsync`
- **THEN** se emite `Failed` y el método termina sin lanzar

#### Scenario: Repositorio público sin token
- **GIVEN** un proveedor que devuelve `null`
- **WHEN** se llama a `DownloadUpdateAsync`
- **THEN** se descarga desde `BrowserDownloadUrl` sin encabezado `Authorization`

#### Scenario: Respaldo a BrowserDownloadUrl https con token
- **GIVEN** un proveedor que devuelve un token y un asset sin `Url` cuya `BrowserDownloadUrl` es `https`
- **WHEN** se llama a `DownloadUpdateAsync`
- **THEN** la única solicitud va a `BrowserDownloadUrl` con `Authorization: token <token>`, como antes

#### Scenario: Respaldo a BrowserDownloadUrl http con token
- **GIVEN** un proveedor que devuelve un token y un asset sin `Url` `https` cuya `BrowserDownloadUrl` es `http`
- **WHEN** se llama a `DownloadUpdateAsync` y el servidor responde 200
- **THEN** la solicitud va sin `Authorization`, el archivo se guarda y el último evento es `Downloaded`

#### Scenario: Repositorio privado servido por http
- **GIVEN** un proveedor que devuelve un token y una URL `http` que responde 404 sin token
- **WHEN** se llama a `DownloadAsync` con esa URL
- **THEN** la solicitud va sin `Authorization`, se emite `Failed` con una `GitHubUpdateException` con `Reason = NotFound` y el método termina sin lanzar

#### Scenario: Descarga por URL https con token
- **GIVEN** un proveedor que devuelve un token
- **WHEN** se llama a `DownloadAsync` con una URL `https` que responde 302 a otra URL `https`
- **THEN** la primera solicitud lleva `Authorization: token <token>` y la segunda no
