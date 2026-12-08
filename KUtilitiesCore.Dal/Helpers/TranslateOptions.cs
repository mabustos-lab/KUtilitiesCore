using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KUtilitiesCore.Dal.Helpers
{
    /// <summary>
    /// Opciones de configuración para el mapeo
    /// </summary>
    public class TranslateOptions
    {
        /// <summary>
        /// Si es true, lanza excepción cuando no se pueden mapear todas las propiedades requeridas
        /// </summary>
        public bool StrictMapping { get; set; } = false;

        /// <summary>
        /// Lista de propiedades que deben mapearse obligatoriamente (solo aplica en StrictMapping = true)
        /// </summary>
        public string[] RequiredProperties { get; set; } = Array.Empty<string>();

        /// <summary>
        /// Si es true, ignora propiedades que no existen en el resultado del reader
        /// </summary>
        public bool IgnoreMissingColumns { get; set; } = false;

        /// <summary>
        /// Prefijos que se quitan del nombre de la propiedad para buscar su columna cuando no hay
        /// coincidencia directa: con el prefijo <c>Usr</c>, la propiedad <c>UsrName</c> se llena
        /// con la columna <c>Name</c>. El nombre de la columna no se modifica. Se quita el primero que
        /// coincida; los prefijos <see langword="null"/> o vacíos se ignoran.
        /// </summary>
        public string[] ColumnPrefixesToRemove { get; set; } = Array.Empty<string>();
    }
}
