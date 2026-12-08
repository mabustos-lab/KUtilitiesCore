# Spec Delta: github-updater-credentials

## RENAMED Requirements

- FROM: `### Requirement: El token nunca viaja sin cifrar hacia la API`
- TO: `### Requirement: El token nunca viaja sin cifrar`

## MODIFIED Requirements

### Requirement: El token nunca viaja sin cifrar
La biblioteca NO DEBE (MUST NOT) enviar `Authorization` en una solicitud cuyo URI no sea absoluto `https`, en ninguna ruta: consulta de releases, descarga nueva o heredada y creación de issues. Con un token y un destino que no es `https`, las rutas heredadas (`GetLatestReleaseAsync`, `DownloadAsync`, `DownloadUpdateAsync`) envían la solicitud de forma anónima y conservan su contrato; las APIs nuevas rechazan antes la `API_URL` o el asset que no es `https`.

#### Scenario: Ruta heredada con API_URL http
- **GIVEN** `API_URL` con `http` y un proveedor que devuelve un token
- **WHEN** se llama a `GetLatestReleaseAsync()`
- **THEN** la solicitud no lleva `Authorization`

#### Scenario: Descarga por URL http con token
- **GIVEN** un proveedor que devuelve un token
- **WHEN** se llama a `DownloadAsync("http://github.example.com/o/r/releases/download/v1/Setup.msi", destino)`
- **THEN** la solicitud a esa URL no lleva `Authorization`

#### Scenario: Esquema https escrito en mayúsculas
- **GIVEN** un proveedor que devuelve un token
- **WHEN** se llama a `DownloadAsync("HTTPS://github.com/o/r/releases/download/v1/Setup.msi", destino)`
- **THEN** la primera solicitud lleva `Authorization: token <token>`, porque el esquema se compara normalizado

#### Scenario: Descarga heredada desde el manager con respaldo http
- **GIVEN** un proveedor que devuelve un token y un asset con `Url` nula o `http` y `BrowserDownloadUrl` `http`
- **WHEN** se llama a `DownloadUpdateAsync`
- **THEN** la única solicitud va a `BrowserDownloadUrl` sin `Authorization`, y ninguna va a `Url`

#### Scenario: Cadena heredada contra un servidor http
- **GIVEN** `API_URL` con `http`, un proveedor que devuelve un token y un servidor que devuelve una release cuyos assets tienen `url` y `browser_download_url` `http`
- **WHEN** se llama a `CheckForUpdatesAsync()` y después a `DownloadUpdateAsync` con la release obtenida
- **THEN** ninguna de las solicitudes lleva `Authorization`

#### Scenario: Redirección de http a https
- **GIVEN** un proveedor que devuelve un token
- **WHEN** `DownloadAsync` recibe una URL `http` que responde 302 a una URL `https`
- **THEN** ninguna de las dos solicitudes lleva `Authorization`

### Requirement: Token obtenido del proveedor en cada operación
Toda operación HTTP de la biblioteca (consulta de releases, descarga de assets, creación de issues) DEBE (MUST) llamar a `IGitHubTokenProvider.GetTokenAsync` justo antes de enviarse y usar el valor devuelto, salvo cuando «El token nunca viaja sin cifrar» lo impida; la biblioteca NO DEBE (MUST NOT) guardarlo en caché entre operaciones.

#### Scenario: Token rotado sin recrear objetos
- **GIVEN** un proveedor que devuelve `token-a` y luego `token-b`
- **WHEN** se ejecutan dos consultas seguidas con la misma instancia del servicio
- **THEN** la primera solicitud lleva `Authorization: token token-a` y la segunda `Authorization: token token-b`

#### Scenario: Una llamada al proveedor por operación
- **WHEN** se ejecuta una descarga que sigue una redirección
- **THEN** el proveedor se consulta una sola vez para esa descarga

#### Scenario: Destino sin cifrar
- **GIVEN** un proveedor que lanza al pedir el token
- **WHEN** se llama a `DownloadAsync` con una URL `http`
- **THEN** el proveedor se consulta igualmente, no se envía ninguna solicitud y se emite `Failed` con `Reason = TokenUnavailable`
