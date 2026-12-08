# github-asset-download Specification

## Purpose

Define cómo `KUtilitiesCore.GitHubUpdater` descarga un asset de una release de GitHub, incluido un repositorio privado: endpoint de la API, redirección sin reenviar el token, verificación SHA-256 opcional, limpieza ante fallo, errores tipados e inyección del manejador HTTP para probar sin red.

## Requirements

### Requirement: Descarga de assets por la API de GitHub
`GitHubAssetDownloader.DownloadAssetAsync(GitHubAsset, string, CancellationToken)` DEBE (MUST) enviar `GET` a `GitHubAsset.Url` (URL de la API del asset) con `Accept: application/octet-stream`, `User-Agent` y, si el `IGitHubTokenProvider` devuelve un token, `Authorization: token <token>`, y guardar el contenido en la ruta de destino, sobrescribiéndola.

#### Scenario: Solicitud a la API
- **GIVEN** un asset con `Url = https://api.github.com/repos/o/r/releases/assets/42` y un proveedor que devuelve un token
- **WHEN** se llama a `DownloadAssetAsync`
- **THEN** la primera solicitud va a esa URL con `Accept: application/octet-stream` y `Authorization: token <token>`

#### Scenario: Respuesta directa sin redirección
- **WHEN** la API responde 200 con el contenido
- **THEN** el archivo de destino contiene exactamente ese contenido

#### Scenario: Asset sin URL de API
- **WHEN** `GitHubAsset.Url` es nula, vacía o no es una URL absoluta `https`
- **THEN** se lanza `ArgumentException` con un mensaje en español que indica que el asset no tiene la URL de la API, y no se envía ninguna solicitud

#### Scenario: Argumentos nulos
- **WHEN** `asset` es `null` o `destinationPath` es nula o vacía
- **THEN** se lanza `ArgumentNullException` o `ArgumentException` respectivamente

### Requirement: Redirección sin reenviar el token
La descarga DEBE (MUST) seguir las redirecciones `301`, `302`, `303`, `307` y `308` por sí misma, enviando `Authorization` solo en la primera solicitud; la URL de destino DEBE (MUST) ser `https`, y se siguen como máximo 5 redirecciones.

#### Scenario: URL prefirmada en otro host
- **GIVEN** la API responde 302 con `Location: https://objects.githubusercontent.com/...`
- **WHEN** se descarga el asset
- **THEN** la segunda solicitud va a esa URL sin encabezado `Authorization` y el archivo se guarda

#### Scenario: Redirección relativa
- **WHEN** `Location` es una ruta relativa
- **THEN** se resuelve contra la URL de la solicitud anterior y se sigue sin `Authorization`

#### Scenario: Redirección insegura
- **WHEN** `Location` usa `http`
- **THEN** se lanza `GitHubUpdateException` con `Reason = InvalidResponse` sin solicitar esa URL

#### Scenario: Demasiadas redirecciones
- **WHEN** la cadena supera 5 redirecciones
- **THEN** se lanza `GitHubUpdateException` con `Reason = InvalidResponse`

### Requirement: Errores tipados de la descarga
`DownloadAssetAsync` DEBE (MUST) lanzar `GitHubUpdateException` con el mismo criterio de `Reason` que la consulta de releases (401, 403, límite de tasa, 404, red, tiempo de espera, respuesta inesperada); los errores del sistema de archivos de destino DEBEN (MUST) propagarse sin envolver (`IOException`, `UnauthorizedAccessException`).

#### Scenario: Token sin permiso sobre el repositorio
- **WHEN** la API del asset responde 404
- **THEN** se lanza `GitHubUpdateException` con `Reason = NotFound`

#### Scenario: Corte de red a mitad de la descarga
- **WHEN** la lectura del contenido lanza `HttpRequestException` o `IOException`
- **THEN** se lanza `GitHubUpdateException` con `Reason = Network`

#### Scenario: Destino sin permisos
- **WHEN** no se puede crear el archivo de destino
- **THEN** se propaga la `UnauthorizedAccessException` o `IOException` original

### Requirement: Limpieza del archivo ante fallo
Si la descarga nueva falla o se cancela después de crear el archivo de destino, el archivo DEBE (MUST) borrarse antes de propagar el error.

#### Scenario: Falla después de escribir parte del contenido
- **WHEN** la conexión se corta tras escribir parte del archivo
- **THEN** el archivo de destino no existe al recibir la excepción

### Requirement: Progreso de la descarga
La descarga nueva DEBE (MUST) emitir `DownloadProgress` con `Wait` al iniciar, `Downloading` con porcentaje no decreciente cuando la respuesta trae `Content-Length`, `Downloaded` con 100 al terminar y `Failed` con la excepción antes de propagar un error o una cancelación.

#### Scenario: Archivo grande
- **GIVEN** un contenido de 50 MB con `Content-Length`
- **WHEN** se descarga
- **THEN** el archivo coincide byte a byte, los porcentajes de `Downloading` no decrecen y el último evento es `Downloaded`

#### Scenario: Falla notificada por evento
- **WHEN** la descarga falla con `Reason = Unauthorized`
- **THEN** se emite `Failed` con la `GitHubUpdateException` y después se lanza la misma excepción

### Requirement: Cancelación de la descarga
`DownloadAssetAsync` y `DownloadReleaseAssetAsync` DEBEN (MUST) respetar el `CancellationToken` del llamador y propagar `OperationCanceledException` sin envolver.

#### Scenario: Cancelación durante la lectura
- **WHEN** el llamador cancela mientras se lee el contenido
- **THEN** se emite `Failed`, el archivo parcial se borra y se lanza `OperationCanceledException`

### Requirement: Descargas concurrentes
Una instancia de `GitHubAssetDownloader` DEBE (MUST) admitir descargas simultáneas a rutas distintas sin compartir estado mutable entre ellas.

#### Scenario: Dos descargas en paralelo
- **WHEN** se descargan dos assets distintos en paralelo con la misma instancia
- **THEN** ambos archivos contienen su contenido correcto

### Requirement: Verificación de integridad SHA-256
Con `GitHubUpdateOptions.RequireChecksum = true`, `DownloadReleaseAssetAsync` DEBE (MUST) obtener el asset `SHA256SUMS.txt` de la misma release, localizar la línea del asset elegido y comparar su SHA-256 con el del archivo descargado sin distinguir mayúsculas.

#### Scenario: Suma correcta
- **GIVEN** `SHA256SUMS.txt` lista el hash correcto del asset
- **WHEN** se descarga el asset
- **THEN** el archivo queda en el destino y no se lanza excepción

#### Scenario: Suma incorrecta
- **GIVEN** `SHA256SUMS.txt` lista un hash distinto
- **WHEN** se descarga el asset
- **THEN** el archivo descargado se borra sin llegar al destino y se lanza `GitHubUpdateException` con `Reason = IntegrityFailure` y un mensaje en español con el nombre del asset y ambos hashes

#### Scenario: Falta SHA256SUMS.txt
- **GIVEN** la release no contiene `SHA256SUMS.txt`
- **WHEN** se descarga con verificación exigida
- **THEN** se lanza `GitHubUpdateException` con `Reason = IntegrityFailure` y un mensaje que indica que falta `SHA256SUMS.txt`, sin descargar el asset

#### Scenario: El archivo no está listado
- **GIVEN** `SHA256SUMS.txt` no tiene una línea para el asset elegido
- **WHEN** se descarga con verificación exigida
- **THEN** se lanza `GitHubUpdateException` con `Reason = IntegrityFailure` y un mensaje que indica que el asset no está listado, sin descargar el asset

#### Scenario: Verificación no exigida
- **GIVEN** `RequireChecksum = false` (valor por defecto)
- **WHEN** se descarga el asset
- **THEN** no se solicita `SHA256SUMS.txt`

### Requirement: Entrega solo de archivos verificados
Con `RequireChecksum = true`, `DownloadReleaseAssetAsync` DEBE (MUST) descargar a un archivo temporal de la misma carpeta, verificarlo y solo entonces moverlo a la ruta de destino y emitir `Downloaded`. Ante cualquier falla o cancelación entre los eventos `Wait` y `Downloaded` DEBE (MUST) borrar el temporal, emitir `Failed`, no emitir `Downloaded` y NO DEBE (MUST NOT) crear ni modificar el archivo de destino.

#### Scenario: Falla previa a la descarga del instalador
- **WHEN** falta `SHA256SUMS.txt`, el asset no está listado o no se pueden leer las sumas
- **THEN** se lanza la excepción sin emitir ningún evento y el destino no se toca

#### Scenario: Downloaded significa verificado
- **GIVEN** una suma correcta
- **WHEN** se recibe el evento `Downloaded`
- **THEN** el destino ya contiene el archivo verificado y no queda ningún temporal

#### Scenario: Nada sin verificar en el destino
- **WHEN** la descarga está en curso (`Downloading`)
- **THEN** la ruta de destino no contiene el archivo que se está descargando

#### Scenario: Suma incorrecta con un instalador previo en el destino
- **GIVEN** un archivo válido ya existente en la ruta de destino y una suma incorrecta
- **WHEN** se descarga
- **THEN** no se emite `Downloaded`, el último evento es `Failed`, el archivo previo se conserva sin cambios y no queda ningún temporal

### Requirement: Formato de SHA256SUMS.txt
`Sha256SumsFile.Parse` DEBE (MUST) aceptar líneas `<64 hex><espacio><espacio o *><nombre>` como las de `sha256sum`, ignorar líneas vacías o que no cumplan el formato y buscar nombres sin distinguir mayúsculas; un nombre repetido con hashes distintos DEBE (MUST) tratarse como no listado.

#### Scenario: Formatos de línea aceptados
- **WHEN** el archivo contiene `<hash>  Setup.msi`, `<HASH> *App.zip`, una línea vacía y una línea `basura`
- **THEN** `TryGetHash("setup.msi")` y `TryGetHash("App.zip")` devuelven sus hashes y la línea `basura` se ignora

#### Scenario: Nombre repetido con hashes distintos
- **WHEN** `Setup.msi` aparece dos veces con hashes distintos
- **THEN** `TryGetHash("Setup.msi")` devuelve `false`

#### Scenario: Archivo vacío
- **WHEN** el contenido está vacío
- **THEN** `TryGetHash` devuelve `false` para cualquier nombre

### Requirement: Inyección del manejador HTTP
`GitHubUpdateService(IAppUpdateInfo, IGitHubTokenProvider, HttpMessageHandler?)` y `GitHubAssetDownloader(IGitHubTokenProvider, HttpMessageHandler?)` DEBEN (MUST) enviar todas sus solicitudes, nuevas y heredadas, por el manejador recibido, sin liberarlo. Con `null` usan uno propio. Un `HttpClientHandler` o `SocketsHttpHandler` con `AllowAutoRedirect = true` DEBE (MUST) rechazarse.

#### Scenario: Pruebas sin red
- **GIVEN** un manejador falso que responde a cada solicitud
- **WHEN** se consulta y se descarga
- **THEN** ninguna solicitud sale a la red y el manejador sigue usable después

#### Scenario: Redirección automática activada
- **WHEN** se pasa un `HttpClientHandler` con `AllowAutoRedirect = true`
- **THEN** el constructor lanza `ArgumentException` con un mensaje en español que pide `AllowAutoRedirect = false`

#### Scenario: Sin manejador inyectado
- **WHEN** se pasa `null` como manejador o se usa `GitHubUpdateService(IAppUpdateInfo)`
- **THEN** la biblioteca crea su propio manejador, sin redirección automática en las APIs nuevas

#### Scenario: Proveedor nulo
- **WHEN** `tokenProvider` es `null` en cualquiera de los dos constructores
- **THEN** se lanza `ArgumentNullException`

#### Scenario: Redirección automática oculta en un manejador delegante
- **WHEN** se pasa un `DelegatingHandler` cuya cadena interna termina en un `HttpClientHandler` o `SocketsHttpHandler` con `AllowAutoRedirect = true`
- **THEN** el constructor lanza `ArgumentException`

### Requirement: Descarga orquestada desde la release
`GitHubUpdateManager.DownloadReleaseAssetAsync(GitHubRelease, string, CancellationToken)` DEBE (MUST) elegir el asset con `IAssetSelector` y `AssetPattern`, descargarlo por la API y aplicar la verificación de integridad configurada; si no hay asset que coincida, DEBE (MUST) lanzar `GitHubUpdateException` con `Reason = InvalidConfiguration`.

#### Scenario: Release sin asset que coincida
- **WHEN** ningún asset coincide con `AssetPattern`
- **THEN** se lanza `GitHubUpdateException` con `Reason = InvalidConfiguration` y un mensaje en español con el patrón

#### Scenario: SHA256SUMS.txt no se elige como instalador
- **GIVEN** `AssetPattern = "*"` y una release con `SHA256SUMS.txt` y `Setup.msi`
- **WHEN** se descarga con verificación exigida
- **THEN** el asset descargado es `Setup.msi`, porque `SHA256SUMS.txt` se excluye de la selección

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
