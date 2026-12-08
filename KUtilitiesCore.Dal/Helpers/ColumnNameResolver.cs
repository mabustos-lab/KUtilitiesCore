using System.Reflection;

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
        /// Devuelve las propiedades que el mapeo puede asignar: públicas, de instancia, sin parámetros
        /// de índice, sin <see cref="IgnoreMappingAttribute"/> y con descriptor <c>set</c> visible desde
        /// <paramref name="type"/>, sea público, <c>private</c> o <c>init</c>. Las estáticas se excluyen
        /// porque asignarlas en cada fila escribiría estado global y, con mapeo estricto, se exigiría
        /// una columna que no pertenece a ningún registro.
        /// </summary>
        /// <remarks>
        /// Una propiedad heredada cuyo <c>set</c> privado está declarado en la clase base no es
        /// escribible desde el tipo derivado: no se asigna ni se exige.
        /// </remarks>
        /// <param name="type">Tipo del modelo.</param>
        /// <returns>Propiedades candidatas en orden de declaración.</returns>
        public static IEnumerable<PropertyInfo> GetMappableProperties(Type type)
        {
            return type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanWrite
                    && p.GetIndexParameters().Length == 0
                    && p.GetCustomAttribute<IgnoreMappingAttribute>() == null);
        }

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
        /// después por el nombre de la propiedad sin los prefijos de
        /// <see cref="TranslateOptions.ColumnPrefixesToRemove"/> (la columna no se modifica) y,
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
                // Un prefijo vacío coincidiría con todo y anularía a los siguientes.
                if (!string.IsNullOrEmpty(prefix) && input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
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
