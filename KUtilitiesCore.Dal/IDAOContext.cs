#nullable enable
using KUtilitiesCore.Dal.Helpers;
using System.Data;
using System.Data.Common;

namespace KUtilitiesCore.Dal
{
    /// <summary>
    /// Define una interfaz para interactuar con el contexto de acceso a datos, proporcionando
    /// métodos para la creación de comandos, ejecución de consultas y manejo de transacciones.
    /// </summary>
    public interface IDaoContext : ISqlExecutorContext
    {

        /// <summary>
        /// Crea un adaptador de datos basado en un comando de base de datos.
        /// </summary>
        /// <param name="command">El comando de base de datos para el cual se creará el adaptador.</param>
        /// <returns>Una instancia de <see cref="DbDataAdapter"/>.</returns>
        DbDataAdapter CreateAdapter(DbCommand command);

        /// <summary>
        /// Crea un nuevo comando de base de datos con los parámetros especificados.
        /// </summary>
        /// <param name="sql">La consulta SQL a ejecutar.</param>
        /// <param name="parameters">La colección de parámetros para la consulta SQL.</param>
        /// <param name="commandType">El tipo de comando (Texto, Stored Procedure, etc.).</param>
        /// <param name="transaction">La transacción asociada al comando, si existe.</param>
        /// <returns>Un nuevo objeto <see cref="DbCommand"/>.</returns>
        DbCommand CreateCommand(string sql,
            IDaoParameterCollection? parameters = null,
            CommandType commandType = CommandType.Text, ITransaction? transaction = null);

        /// <summary>
        /// Crea un generador de comandos para construir automáticamente comandos de inserción,
        /// actualización y eliminación.
        /// </summary>
        /// <returns>Una instancia de <see cref="DbCommandBuilder"/>.</returns>
        DbCommandBuilder CreateCommandBuilder();

        /// <summary>
        /// Ejecuta una consulta y devuelve una colección de objetos mapeados.
        /// </summary>
        /// <param name="sql">
        /// La consulta SQL que debe retornar resultados del tipo del objeto a mapear.
        /// </param>
        /// <param name="translate">
        /// Convertidor de los conjuntos de resultados. Si es <see langword="null"/>, se usa
        /// <see cref="DataReaderConverter.GetDefault"/> y cada conjunto se devuelve como <see cref="DataTable"/>.
        /// </param>
        /// <param name="parameters">La colección de parámetros para la consulta SQL.</param>
        /// <param name="commandType">El tipo de comando (Texto, Stored Procedure, etc.).</param>
        /// <param name="transaction">La transacción asociada, si existe.</param>
        /// <returns>Una colección de conjuntos de resultados recuperados de un lector de datos.</returns>
        IReaderResultSet ExecuteReader(string sql, IDataReaderConverter? translate,
            IDaoParameterCollection? parameters = null,
            CommandType commandType = CommandType.Text, ITransaction? transaction = null);


        /// <summary>
        /// Ejecuta de manera asincrona una consulta y devuelve una colección de objetos mapeados.
        /// </summary>
        /// <param name="sql">
        /// La consulta SQL que debe retornar resultados del tipo del objeto a mapear.
        /// </param>
        /// <param name="translate">
        /// Convertidor de los conjuntos de resultados. Si es <see langword="null"/>, se usa
        /// <see cref="DataReaderConverter.GetDefault"/> y cada conjunto se devuelve como <see cref="DataTable"/>.
        /// </param>
        /// <param name="parameters">La colección de parámetros para la consulta SQL.</param>
        /// <param name="commandType">El tipo de comando (Texto, Stored Procedure, etc.).</param>
        /// <param name="transaction">La transacción asociada, si existe.</param>
        /// <param name="cancellationToken">Token para cancelar la operación asíncrona.</param>
        /// <returns>Una colección de conjuntos de resultados recuperados de un lector de datos.</returns>
        /// <exception cref="OperationCanceledException">
        /// El token se canceló antes de ejecutar o durante la ejecución del comando. Al cancelar durante la
        /// ejecución, si el proveedor informa con una excepción de base de datos, la excepción lleva el token
        /// recibido y la excepción del proveedor como interna.
        /// Si el proveedor lanza él mismo <see cref="OperationCanceledException"/>, se propaga esa misma
        /// instancia, sin envolverla: su token es el del proveedor y puede no ser el recibido.
        /// </exception>
        /// <remarks>
        /// Un error del servidor (número distinto de 0 y severidad 11 o mayor) no se oculta como
        /// cancelación: se lanza <see cref="Exceptions.DataAccessException"/> aunque el token esté cancelado.
        /// Un fallo del proveedor sin error del servidor que coincida con la cancelación se informa como
        /// cancelación. La transacción recibida no se confirma, revierte ni libera: la decide el llamador.
        /// La lectura de las filas, posterior a la ejecución, no observa el token.
        /// </remarks>
        Task<IReaderResultSet> ExecuteReaderAsync(string sql, IDataReaderConverter? translate,
            IDaoParameterCollection? parameters = null,
            CommandType commandType = CommandType.Text, ITransaction? transaction = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Ejecuta una consulta SELECT y rellena un DataSet con la información.
        /// </summary>
        /// <param name="sql"> La consulta SQL a ejecutar. Comando SELECT: se requieren
        /// las columnas clave.</param>
        /// <param name="ds"> Objeto <see cref="DataSet"/> que se va a rellenar
        /// con registros y, si es necesario, con esquema. </param>
        /// <param name="tableName">El nombre de la tabla de origen que se utilizará para la asignación de tablas.</param>
        /// <param name="parameters">La colección de parámetros para la consulta SQL.</param>
        /// <param name="commandType">El tipo de comando (Texto, Stored Procedure, etc.).</param>
        /// <param name="transaction">La transacción asociada, si existe.</param>
        void FillDataSet(string sql, DataSet ds, string tableName, IDaoParameterCollection? parameters = null,
            CommandType commandType = CommandType.Text, ITransaction? transaction = null);
        /// <summary>
        /// Ejecuta una consulta SELECT y rellena un DataSet con la información de manera asyncrona.
        /// </summary>
        /// <param name="sql"> La consulta SQL a ejecutar. Comando SELECT: se requieren
        /// las columnas clave.</param>
        /// <param name="ds"> Objeto <see cref="DataSet"/> que se va a rellenar
        /// con registros y, si es necesario, con esquema. </param>
        /// <param name="tableName">El nombre de la tabla de origen que se utilizará para la asignación de tablas.</param>
        /// <param name="parameters">La colección de parámetros para la consulta SQL.</param>
        /// <param name="commandType">El tipo de comando (Texto, Stored Procedure, etc.).</param>
        /// <param name="transaction">La transacción asociada, si existe.</param>
        /// <param name="cancellationToken">Token para cancelar la operación asíncrona.</param>
        /// <exception cref="OperationCanceledException">
        /// El token se canceló antes de ejecutar o durante la ejecución del comando. Al cancelar durante la
        /// ejecución, si el proveedor informa con una excepción de base de datos, la excepción lleva el token
        /// recibido y la excepción del proveedor como interna.
        /// Si el proveedor lanza él mismo <see cref="OperationCanceledException"/>, se propaga esa misma
        /// instancia, sin envolverla: su token es el del proveedor y puede no ser el recibido.
        /// </exception>
        /// <remarks>
        /// Un error del servidor (número distinto de 0 y severidad 11 o mayor) no se oculta como
        /// cancelación: se lanza <see cref="Exceptions.DataAccessException"/> aunque el token esté cancelado.
        /// Un fallo del proveedor sin error del servidor que coincida con la cancelación se informa como
        /// cancelación. La transacción recibida no se confirma, revierte ni libera: la decide el llamador.
        /// La lectura de las filas, posterior a la ejecución, no observa el token.
        /// </remarks>
        Task FillDataSetAsync(string sql, DataSet ds, string tableName,IDaoParameterCollection? parameters = null,
            CommandType commandType = CommandType.Text, ITransaction? transaction = null,
            CancellationToken cancellationToken = default);
        /// <summary>
        /// Actualiza los cambios realizados en el DataSet para una tabla determinada.
        /// </summary>
        /// <param name="ds">El DataSet que contiene los cambios a actualizar.</param>
        /// <param name="selectCommandText">
        /// El comando SELECT con las columnas clave, utilizado para recuperar los datos originales.
        /// </param>
        /// <param name="tableName">El nombre de la tabla en el DataSet.</param>
        /// <param name="commandType">El tipo de comando (Texto, Stored Procedure, etc.).</param>
        /// <param name="transaction">La transacción asociada, si existe.</param>
        /// <returns>El número de filas afectadas por la actualización.</returns>
        int UpdateDataSet(DataSet ds, string selectCommandText, string tableName,
            CommandType commandType = CommandType.Text, ITransaction? transaction = null);
        /// <summary>
        /// Actualiza los cambios realizados en el DataSet para una tabla determinada.
        /// </summary>
        /// <param name="ds">El DataSet que contiene los cambios a actualizar.</param>
        /// <param name="selectCommandText">
        /// El comando SELECT con las columnas clave, utilizado para recuperar los datos originales.
        /// </param>
        /// <param name="tableName">El nombre de la tabla en el DataSet.</param>
        /// <param name="commandType">El tipo de comando (Texto, Stored Procedure, etc.).</param>
        /// <param name="transaction">La transacción asociada, si existe.</param>
        /// <param name="cancellationToken">Token para cancelar la operación asíncrona.</param>
        /// <returns>El número de filas afectadas por la actualización.</returns>
        /// <exception cref="OperationCanceledException">El token se canceló antes de empezar una fase de la operación.</exception>
        /// <remarks>
        /// El token solo evita empezar: una actualización ya iniciada en el servidor no se interrumpe.
        /// </remarks>
        Task<int> UpdateDataSetAsync(DataSet ds, string selectCommandText, string tableName,
            CommandType commandType = CommandType.Text, ITransaction? transaction = null,
            CancellationToken cancellationToken = default);
    }
}