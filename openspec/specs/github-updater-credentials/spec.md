# github-updater-credentials Specification

## Purpose

Define cómo `KUtilitiesCore.GitHubUpdater` obtiene el token de GitHub: lo pide a un proveedor en cada operación (en memoria, en un archivo cifrado o en un servicio del consumidor, siempre con la misma firma). Ni la configuración de actualización ni la biblioteca persisten el token por su cuenta, y el token no aparece en ninguna salida.

## Requirements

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

### Requirement: Acceso anónimo
Si el proveedor devuelve `null`, una cadena vacía o solo espacios, la solicitud DEBE (MUST) enviarse sin encabezado `Authorization`.

#### Scenario: Repositorio público
- **GIVEN** `new InMemoryTokenProvider(null)`
- **WHEN** se consultan las releases
- **THEN** la solicitud no lleva `Authorization`

#### Scenario: Servicio sin proveedor
- **WHEN** se usa el constructor `GitHubUpdateService(IAppUpdateInfo)`
- **THEN** las solicitudes se envían de forma anónima

### Requirement: Falla del proveedor
Si `GetTokenAsync` lanza una excepción que no es la cancelación del llamador, la operación DEBE (MUST) fallar con `GitHubUpdateException` (`Reason = TokenUnavailable`, la excepción original como `InnerException` y un mensaje en español) sin enviar ninguna solicitud. La cancelación del llamador se propaga como `OperationCanceledException`.

#### Scenario: Servicio de tokens caído
- **GIVEN** un proveedor que lanza `HttpRequestException`
- **WHEN** se llama a `FindUpdateAsync`
- **THEN** se lanza `GitHubUpdateException` con `Reason = TokenUnavailable` y ninguna solicitud llega a GitHub

#### Scenario: Comprobación sin excepciones
- **GIVEN** un proveedor que lanza `InvalidOperationException`
- **WHEN** se llama a `TryCheckForUpdatesAsync`
- **THEN** el resultado es `Failed` con `FailureReason = TokenUnavailable`

#### Scenario: Ruta heredada
- **GIVEN** un proveedor que lanza
- **WHEN** se llama a `GetLatestReleaseAsync()`
- **THEN** devuelve `null` sin lanzar, como ante cualquier otro error de esa ruta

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

### Requirement: Proveedor en memoria
`InMemoryTokenProvider(string? token)` DEBE (MUST) devolver el valor recibido en cada llamada, sin escribir nada en disco.

#### Scenario: Valor constante
- **WHEN** se llama varias veces a `GetTokenAsync` sobre `new InMemoryTokenProvider("abc")`
- **THEN** cada llamada devuelve `abc`

### Requirement: Proveedor de archivo cifrado
`EncryptedFileTokenProvider(IEncryptionService encryptionService, string filePath)` DEBE (MUST) guardar el token cifrado en su propio archivo con `SetToken(string)`, borrarlo con `ClearToken()` y descifrarlo en cada `GetTokenAsync`. Si el archivo no existe, DEBE (MUST) devolver `null`.

#### Scenario: Guardar y leer
- **GIVEN** un servicio de cifrado de prueba y una ruta en una carpeta que no existe
- **WHEN** se llama a `SetToken("abc")` y después a `GetTokenAsync` desde otra instancia con la misma ruta y el mismo servicio
- **THEN** se crea la carpeta, el archivo contiene solo el texto cifrado y se obtiene `abc`

#### Scenario: Sin token aprovisionado
- **WHEN** se llama a `GetTokenAsync` y el archivo no existe
- **THEN** devuelve `null`

#### Scenario: Borrar el token
- **WHEN** se llama a `ClearToken()` dos veces seguidas
- **THEN** el archivo deja de existir y ninguna llamada lanza

#### Scenario: Argumentos inválidos
- **WHEN** `encryptionService` es `null`, `filePath` es nula o vacía, o `SetToken` recibe `null`, vacío o solo espacios
- **THEN** se lanza `ArgumentNullException` o `ArgumentException` según corresponda

### Requirement: Token almacenado que no se puede descifrar
Si el contenido del archivo no se puede descifrar, `GetTokenAsync` DEBE (MUST) lanzar `InvalidOperationException` con un mensaje en español que indique volver a aprovisionar el token, sin incluir el texto cifrado ni el token.

#### Scenario: Archivo cifrado por otro usuario
- **GIVEN** un archivo cuyo contenido el servicio no puede descifrar
- **WHEN** se llama a `GetTokenAsync`
- **THEN** se lanza `InvalidOperationException` y, dentro de una operación de la biblioteca, el error llega como `GitHubUpdateException` con `Reason = TokenUnavailable`

### Requirement: Escritura atómica del archivo de token
`SetToken` DEBE (MUST) reemplazar el archivo de forma atómica, de modo que un `GetTokenAsync` concurrente obtenga el token anterior o el nuevo, nunca un contenido parcial.

#### Scenario: Lecturas durante la rotación
- **WHEN** se ejecutan 100 `GetTokenAsync` en paralelo mientras se llama a `SetToken("nuevo")`
- **THEN** cada lectura devuelve el token anterior o `nuevo`, sin excepciones

### Requirement: Proveedor de archivo con DPAPI
`EncryptedFileTokenProvider.CreateWithDpapi(string filePath, DataProtectionScope scope = CurrentUser)` DEBE (MUST) crear el proveedor con el servicio DPAPI de `KUtilitiesCore.Encryption`, declararse solo para Windows y, fuera de Windows, lanzar `PlatformNotSupportedException`.

#### Scenario: Ida y vuelta con DPAPI
- **GIVEN** Windows
- **WHEN** se guarda un token con `CreateWithDpapi(ruta)` y se lee con otra instancia creada igual
- **THEN** se recupera el token y el archivo no lo contiene en claro

#### Scenario: Alcance de equipo
- **GIVEN** Windows y `DataProtectionScope.LocalMachine`
- **WHEN** se guarda y se lee el token
- **THEN** se recupera el valor original

#### Scenario: Plataforma no Windows
- **WHEN** se llama a `CreateWithDpapi` fuera de Windows
- **THEN** se lanza `PlatformNotSupportedException`

### Requirement: Configuración sin token
`IAppUpdateInfo` e `IGitHubRepositoryInfo` NO DEBEN (MUST NOT) exponer el token. `AppUpdateInfo.SaveChanges` NO DEBE (MUST NOT) escribirlo, y `LoadJson` DEBE (MUST) ignorar un `encryptedToken` heredado y restaurar `API_URL` junto con los demás campos.

#### Scenario: JSON guardado
- **WHEN** se guarda una configuración con `SaveChanges`
- **THEN** el archivo no contiene ninguna propiedad de token

El JSON que escribía la versión 2.x nombra la URL `apI_URL`; `LoadJson` acepta ese nombre y `apiUrl`.

#### Scenario: JSON heredado con token
- **WHEN** `LoadJson` recibe un JSON de la versión 2.x que incluye `encryptedToken` y un `apiUrl` propio
- **THEN** la carga no lanza, `GitHub.API_URL` toma el valor del JSON y el token se ignora

### Requirement: Reporte de issues con proveedor
`GitHubIssueReporter` DEBE (MUST) construirse con `(IAppUpdateInfo, IGitHubTokenProvider)`, obtener el token del proveedor al crear cada issue y conservar el resto de su comportamiento.

#### Scenario: Argumentos nulos
- **WHEN** `info` o `tokenProvider` son `null`
- **THEN** el constructor lanza `ArgumentNullException`

#### Scenario: Proveedor que falla al crear un issue
- **GIVEN** un proveedor que lanza
- **WHEN** se llama a `CreateIssueAsync`
- **THEN** se lanza `GitHubUpdateException` con `Reason = TokenUnavailable` y no se envía ninguna solicitud

El constructor admite además un `HttpMessageHandler?` opcional, con las mismas reglas que el servicio y el descargador.

### Requirement: El token no aparece en ninguna salida
Ni el token ni su texto cifrado DEBEN (MUST NOT) aparecer en mensajes de excepción, en `Exception.ToString()`, en `UpdateCheckResult`, en los eventos `DownloadProgress` ni en lo que la biblioteca escribe a `Debug` o `Trace`.

#### Scenario: Fallas con un token centinela
- **GIVEN** el token `ghp_SENTINEL_0123456789` y un escucha de `Trace` que captura toda la salida
- **WHEN** se ejecutan consultas y descargas que terminan en 401, 403, 404, límite de tasa, error de red, falla de integridad y falla del proveedor
- **THEN** el centinela no aparece en la salida capturada, en ningún `Exception.ToString()` ni en ningún `UpdateCheckResult`
