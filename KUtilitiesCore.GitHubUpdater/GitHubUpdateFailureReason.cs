namespace KUtilitiesCore.GitHubUpdater
{
    /// <summary>
    /// Causa de una falla al consultar o descargar releases de GitHub.
    /// </summary>
    public enum GitHubUpdateFailureReason
    {
        /// <summary>Causa no identificada (valor por omisión).</summary>
        Unknown = 0,

        /// <summary>GitHub rechazó las credenciales (401).</summary>
        Unauthorized,

        /// <summary>GitHub denegó el acceso (403): el token no tiene permiso de lectura sobre el repositorio.</summary>
        Forbidden,

        /// <summary>El recurso no existe o el token no ve el repositorio privado (404).</summary>
        NotFound,

        /// <summary>Se alcanzó el límite de solicitudes de la API (403 o 429 con límite agotado).</summary>
        RateLimited,

        /// <summary>Error de red al comunicarse con GitHub.</summary>
        Network,

        /// <summary>La solicitud excedió el tiempo de espera del cliente HTTP.</summary>
        Timeout,

        /// <summary>El llamador canceló la operación.</summary>
        Canceled,

        /// <summary>La verificación SHA-256 falló o no fue posible.</summary>
        IntegrityFailure,

        /// <summary>GitHub devolvió una respuesta inesperada, o la redirección no es segura.</summary>
        InvalidResponse,

        /// <summary>La configuración no permite la operación (versión actual no SemVer, ningún asset coincide).</summary>
        InvalidConfiguration,

        /// <summary>El <c>IGitHubTokenProvider</c> falló al entregar el token; no se envió ninguna solicitud.</summary>
        TokenUnavailable
    }
}
