using System;
using System.Collections.Generic;

namespace KUtilitiesCore.Logger
{
    /// <summary>
    /// Recuerda, para todo el proceso, las tablas de registro ya validadas. Cada destino se identifica por
    /// su cadena de conexión y su nombre calificado, sin importar la categoría del logger.
    /// </summary>
    internal static class SqlLogTableRegistry
    {
        // La clave contiene la cadena de conexión: solo vive en memoria y nunca se registra.
        private static readonly HashSet<string> ValidatedTargets = new HashSet<string>(StringComparer.Ordinal);

        private static readonly object ValidationLock = new object();

        /// <summary>
        /// Ejecuta la validación de un destino si todavía no se completó con éxito.
        /// </summary>
        /// <param name="connectionString">Cadena de conexión del destino.</param>
        /// <param name="qualifiedTableName">Nombre calificado y delimitado de la tabla.</param>
        /// <param name="validate">Validación a ejecutar; si lanza, el destino no se recuerda.</param>
        public static void EnsureValidated(string connectionString, string qualifiedTableName, Action validate)
        {
            string key = connectionString + "\0" + qualifiedTableName;
            if (IsValidated(key)) return;

            // Candado aparte: un destino lento no bloquea a los que ya están validados.
            lock (ValidationLock)
            {
                if (IsValidated(key)) return;

                validate();

                lock (ValidatedTargets)
                {
                    ValidatedTargets.Add(key);
                }
            }
        }

        private static bool IsValidated(string key)
        {
            lock (ValidatedTargets)
            {
                return ValidatedTargets.Contains(key);
            }
        }
    }
}
