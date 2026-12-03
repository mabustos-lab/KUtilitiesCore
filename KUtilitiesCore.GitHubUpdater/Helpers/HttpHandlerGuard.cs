using System;
using System.Net.Http;

namespace KUtilitiesCore.GitHubUpdater.Helpers
{
    /// <summary>
    /// Valida el <see cref="HttpMessageHandler"/> que el consumidor inyecta en los servicios de la biblioteca.
    /// </summary>
    internal static class HttpHandlerGuard
    {
        /// <summary>
        /// Rechaza un manejador con redirección automática: la biblioteca sigue las redirecciones por sí misma
        /// para no reenviar el token al host de destino. Recorre la cadena de <see cref="DelegatingHandler"/> hasta el
        /// manejador final, que es el que decide si redirige.
        /// </summary>
        /// <param name="handler">Manejador recibido; <c>null</c> es válido (la biblioteca crea el suyo).</param>
        /// <param name="parameterName">Nombre del parámetro, para el mensaje de error.</param>
        /// <exception cref="ArgumentException">El manejador tiene <c>AllowAutoRedirect = true</c>.</exception>
        public static void EnsureNoAutoRedirect(HttpMessageHandler? handler, string parameterName)
        {
            while (handler is DelegatingHandler delegating)
            {
                handler = delegating.InnerHandler;
            }

            bool autoRedirect = handler switch
            {
                HttpClientHandler h => h.AllowAutoRedirect,
                SocketsHttpHandler s => s.AllowAutoRedirect,
                _ => false
            };

            if (autoRedirect)
            {
                throw new ArgumentException(
                    "El manejador HTTP debe tener AllowAutoRedirect = false: la biblioteca sigue las redirecciones " +
                    "por sí misma para no reenviar el token de GitHub al host de destino.",
                    parameterName);
            }
        }
    }
}
