# Notas de la versión 3.0.2

> Publicada en nuget.org el 2026-12-24. Cubre los cambios desde `v3.0.1`. GitHub genera la lista de PR; lo que sigue se añade a mano (`docs/development_guide.md` §7). Todos los paquetes `KUtilitiesCore.*` se publican con la versión `3.0.2`. Solo cambian versiones de dependencias: no cambian el código, la API pública ni los frameworks de destino.

## Corrección de seguridad (KUtilitiesCore.Logger y KUtilitiesCore.Dal)

Ambos paquetes arrastraban `System.Text.Json` 11.0.0 como dependencia transitiva, con dos vulnerabilidades de severidad alta (`GHSA-jhxf-6qff-p2jg` y `GHSA-mr7c-36pq-2g89`). Con la `3.0.2` resuelven la `11.0.1`.

**Qué hacer:** actualiza a la `3.0.2`.

## Dependencias actualizadas

| Paquete | Dependencia | Antes | Ahora |
| :--- | :--- | :--- | :--- |
| `Encryption` | `System.Security.Cryptography.ProtectedData` | `11.0.0` | `11.0.1` |
| `Logger` | `Microsoft.Extensions.Logging`, `.Logging.Console` y `.DependencyInjection` | `11.0.0` | `11.0.1` |
| `Logger`, `Dal` | `System.Security.Cryptography.Pkcs` | `11.0.0` | `11.0.1` |
| `DataAccess.EfCore` | `Microsoft.EntityFrameworkCore` | `10.0.12` | `10.0.16` |
| `DataAccess.EfCore` | `Microsoft.Extensions.DependencyInjection.Abstractions` | `11.0.0` | `11.0.1` |
| `DataAccess.Http` | `Microsoft.Extensions.Http` y `.Http.Polly` | `11.0.0` | `11.0.1` |
| `DataAccess.Http` | `Microsoft.AspNetCore.WebUtilities` | `10.0.15` | `10.0.16` |
