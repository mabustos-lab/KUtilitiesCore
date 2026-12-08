namespace KUtilitiesCore.Dal.Helpers
{
    /// <summary>
    /// Convierte el valor de una columna al tipo de la propiedad que lo recibe. Lo comparten
    /// <see cref="Translator{T}"/> y <see cref="ReaderResultSet"/> para que ambas rutas de
    /// mapeo acepten los mismos tipos.
    /// </summary>
    internal static class MappedValueConverter
    {
        /// <summary>
        /// Convierte un valor no nulo, admitiendo tipos anulables y enumeraciones a partir de
        /// su valor numérico.
        /// </summary>
        /// <param name="value">Valor de la columna, distinto de <see cref="DBNull"/>.</param>
        /// <param name="targetType">Tipo de la propiedad destino.</param>
        /// <returns>El valor listo para asignar.</returns>
        public static object Convert(object value, Type targetType)
        {
            var underlyingType = Nullable.GetUnderlyingType(targetType) ?? targetType;

            if (underlyingType.IsEnum)
            {
                return Enum.ToObject(underlyingType, value);
            }

            return System.Convert.ChangeType(value, underlyingType);
        }
    }
}
