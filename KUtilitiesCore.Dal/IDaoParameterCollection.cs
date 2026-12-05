using System.Data;
using System.Data.Common;
using System.Linq.Expressions;

namespace KUtilitiesCore.Dal
{
    /// <summary>
    /// Colección de parámetros de base de datos con funcionalidad de solo lectura y manipulación avanzada.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Una cadena (<see cref="DbType.String"/>) agregada sin tamaño, o con tamaño 0, se declara así:
    /// de entrada, 4000 si el valor tiene hasta 4000 caracteres (o es nulo) y -1
    /// (<c>nvarchar(max)</c>) si tiene más; de salida o de entrada/salida, -1. Un tamaño distinto de
    /// 0 se respeta.
    /// </para>
    /// <para>
    /// En las direcciones <see cref="ParameterDirection.Input"/> e
    /// <see cref="ParameterDirection.InputOutput"/>, un valor nulo se guarda como
    /// <see cref="DBNull.Value"/> y llega al servidor como <c>NULL</c>. Esto incluye
    /// <c>Add&lt;object&gt;(nombre, null)</c>, que conserva el <see cref="DbType"/> por omisión del
    /// proveedor.
    /// </para>
    /// <para>
    /// Para enviar <c>NULL</c> pasa <see langword="null"/>: <see cref="DBNull.Value"/> solo se admite
    /// en la sobrecarga con <see cref="DbType"/>. En las sobrecargas genéricas, incluida
    /// <c>Add&lt;object&gt;</c>, lanza <see cref="NotSupportedException"/>.
    /// </para>
    /// <para>
    /// El tamaño y los nulos se resuelven al agregar el parámetro: cambiar
    /// <see cref="DbParameter.Value"/> después no los recalcula, por lo que un texto de más de 4000
    /// caracteres asignado más tarde a un parámetro de tamaño 4000 se trunca.
    /// </para>
    /// </remarks>
    public interface IDaoParameterCollection : IReadOnlyCollection<DbParameter>
    {

        /// <summary>
        /// Acceso por nombre a los parámetros.
        /// </summary>
        DbParameter this[string parameterName] { get; }

        /// <summary>
        /// Agrega un parámetro basado en una propiedad.
        /// </summary>
        void Add<TSource, TValue>(
            TSource sourceObj,
            Expression<Func<TSource, TValue>> propertyExpression,
            ParameterDirection direction = ParameterDirection.Input);

        /// <summary>
        /// Agrega un parámetro con valor inicial y configuraciones.
        /// </summary>
        void Add<TType>(
            string parameterName,
            TType value,
            int size,
            byte scale,
            byte precision,
            ParameterDirection direction = ParameterDirection.Input);

        /// <summary>
        /// Agrega un parámetro con valor inicial.
        /// </summary>
        void Add<TType>(string parameterName, TType value, ParameterDirection direction = ParameterDirection.Input);

        /// <summary>
        /// Agrega un parámetro con configuraciones avanzadas.
        /// </summary>
        void Add(
            string parameterName,
            object? value,
            DbType dbType,
            int size,
            byte scale,
            byte precision,
            ParameterDirection direction = ParameterDirection.Input);

        /// <summary>
        /// Agrega un parámetro sin valor inicial.
        /// </summary>
        void Add<TType>(string parameterName, ParameterDirection direction = ParameterDirection.Input);

        /// <summary>
        /// Agrega un parámetro especificando solo el tipo de datos.
        /// </summary>
        void Add(string parameterName, DbType dbType, ParameterDirection direction = ParameterDirection.Input);

        /// <summary>
        /// Elimina todos los parámetros.
        /// </summary>
        void Clear();

        /// <summary>
        /// Verifica existencia de un parámetro por nombre.
        /// </summary>
        bool Contains(string parameterName);

        /// <summary>
        /// Obtiene el valor del parámetro, convertido al tipo solicitado.
        /// Devuelve el valor por defecto del tipo (o una referencia nula para tipos de
        /// referencia) si el parámetro no existe o su valor es <see langword="null"/> o
        /// <see cref="DBNull"/>, por lo que el llamador debe validar el resultado.
        /// </summary>
        /// <typeparam name="TValue">Especifica el tipo de conversión del objeto.</typeparam>
        /// <param name="parameterName">Nombre del parámetro.</param>
        TValue? GetParamValue<TValue>(string parameterName);

        /// <summary>
        /// Elimina un parámetro por nombre.
        /// </summary>
        bool Remove(string parameterName);

        /// <summary>
        /// Elimina un parámetro específico.
        /// </summary>
        bool Remove(DbParameter param);

    }
}