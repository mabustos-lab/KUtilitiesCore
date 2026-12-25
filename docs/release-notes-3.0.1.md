# Notas de la versión 3.0.1

> Publicada en nuget.org el 2026-12-08. Cubre los cambios desde `v3.0.0`. GitHub genera la lista de PR; lo que sigue se añade a mano (`docs/development_guide.md` §7). Todos los paquetes `KUtilitiesCore.*` se publican con la versión `3.0.1`, pero **solo cambia `KUtilitiesCore.GitHubUpdater`**. No cambian la API pública, los frameworks de destino ni las dependencias.

## Corrección de seguridad (KUtilitiesCore.GitHubUpdater)

El actualizador podía enviar el token de GitHub **sin cifrar** a una URL `http`. Desde la `3.0.1` el token solo viaja a URL `https`; con otro esquema la solicitud es anónima.

| Versión | Cuándo enviaba el token en claro |
| :--- | :--- |
| `3.0.0` | En `DownloadAsync` y `DownloadUpdateAsync` con una URL de descarga `http` |
| `2.0.1.1` | En esas descargas y en la consulta de releases con una `API_URL` `http` |

**Qué hacer:**

1. Actualiza a la `3.0.1`.
2. Si usaste el actualizador con alguna URL `http` (por ejemplo, un GitHub Enterprise sin TLS o detrás de un proxy que reescribe las URL), **revoca ese token** y genera otro. Actualizar no protege un token que ya viajó en claro.

## Cambio de comportamiento

- Un repositorio **privado** servido por `http` deja de descargar: la solicitud va sin token. Usa `https`.
- En ese caso, el error 401 o 404 habla de los permisos del token aunque no se haya enviado ninguno.
- Las descargas anónimas por `http` y todo el uso por `https` se comportan como antes.
