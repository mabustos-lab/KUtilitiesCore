namespace KUtilitiesCore.Dal.Helpers
{
    /// <summary>
    /// Resuelve qué columna de un resultado corresponde a una propiedad. Lo comparten
    /// <see cref="Translator{T}"/> y <see cref="ReaderResultSet"/> para que ambas rutas
    /// de mapeo den el mismo resultado.
    /// </summary>
    internal static class ColumnNameResolver
    {
        /// <summary>
        /// Construye el índice de columnas, sin distinguir mayúsculas. Si dos columnas
        /// solo difieren en mayúsculas, gana la última.
        /// </summary>
        /// <param name="columnNames">Nombres de columna en el orden del resultado.</param>
        /// <returns>Diccionario de nombre de columna a su posición.</returns>
        public static Dictionary<string, int> BuildColumnIndex(IEnumerable<string> columnNames)
        {
            var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int i = 0;
            foreach (var name in columnNames)
            {
                columns[name] = i++;
            }
            return columns;
        }

        /// <summary>
        /// Busca la columna de una propiedad: coincidencia directa (sin distinguir mayúsculas),
        /// después sin los prefijos de <see cref="TranslateOptions.ColumnPrefixesToRemove"/> y,
        /// por último, ignorando guiones bajos y espacios.
        /// </summary>
        /// <param name="propertyName">Nombre de la propiedad.</param>
        /// <param name="columns">Índice creado con <see cref="BuildColumnIndex"/>.</param>
        /// <param name="options">Opciones de mapeo.</param>
        /// <param name="index">Posición de la columna encontrada.</param>
        /// <returns><c>true</c> si se encontró una columna.</returns>
        public static bool TryFindColumnIndex(string propertyName, Dictionary<string, int> columns, TranslateOptions options, out int index)
        {
            if (columns.TryGetValue(propertyName, out index))
            {
                return true;
            }

            var propertyNameWithoutPrefix = RemovePrefixes(propertyName, options.ColumnPrefixesToRemove);
            if (propertyNameWithoutPrefix != propertyName && columns.TryGetValue(propertyNameWithoutPrefix, out index))
            {
                return true;
            }

            var normalizedProperty = NormalizeName(propertyName);
            foreach (var column in columns)
            {
                if (NormalizeName(column.Key).Equals(normalizedProperty, StringComparison.OrdinalIgnoreCase))
                {
                    index = column.Value;
                    return true;
                }
            }

            index = -1;
            return false;
        }

        private static string RemovePrefixes(string input, string[]? prefixes)
        {
            if (prefixes == null) return input;
            foreach (var prefix in prefixes)
            {
                if (input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return input.Substring(prefix.Length);
                }
            }
            return input;
        }

        private static string NormalizeName(string name)
        {
            return name.Replace("_", "").Replace(" ", "").Trim();
        }
    }
}
