#nullable enable
using KUtilitiesCore.Dal.ConnectionBuilder;
using KUtilitiesCore.Dal.Exceptions;
using KUtilitiesCore.Dal.Helpers;
using KUtilitiesCore.Dal.SQLLog;
using KUtilitiesCore.Logger;
using KUtilitiesCore.Telemetry;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Diagnostics;

#if NET48

using SqlClient = System.Data.SqlClient;

#else
﻿using SqlClient = Microsoft.Data.SqlClient;
#endif

namespace KUtilitiesCore.Dal
{
    /// <summary>
    ﻿    /// Proporciona un contexto centralizado para las operaciones de acceso a datos, incluyendo la
    ﻿    /// creación de comandos, transacciones, gestión de conexiones a la base de datos y mecanismos
    ﻿    /// de resiliencia.
    ﻿    /// </summary>
    ﻿    /// <remarks>
    ﻿    /// Esta clase sirve como punto central para ejecutar operaciones de base de datos de manera
    ﻿    /// robusta y eficiente. Incluye características como pool de comandos, reintentos automáticos
    ﻿    /// para errores transitorios, telemetría integrada y gestión mejorada de recursos.
    ﻿    /// </remarks>

    public class DaoContext : IDaoContext
    {
        #region Fields

        private readonly ConcurrentBag<DbCommand> _commandPool;

        private readonly IConnectionString _connectionString;

        private readonly DbProviderFactory _factory;

        private readonly ILogger<DaoContext>? _logger;

        private readonly IMetrics _metrics;

        private Lazy<DbConnection>? _connection;

        /// <summary>
        /// Conexión publicada de forma anticipada durante la materialización del <see cref="Lazy{T}"/>.
        /// Permite que los handlers de <see cref="OnConnectionOpened"/>/<see cref="OnConnectionOpenedAsync"/>
        /// resuelvan <see cref="Connection"/> sin re-entrar en la fábrica del Lazy (guarda de re-entrada).
        /// </summary>
        private volatile DbConnection? _openedConnection;

        private TimeSpan _defaultTimeout = TimeSpan.FromSeconds(30);

        private bool _disposedValue;
        private IDisposable? _sqlLoggerDisposable = null;
        private const int _maxPoolSize = 20;
        private const string CanceledMessage = "Se canceló la ejecución del comando de base de datos.";

        #endregion Fields

        #region Constructors

        /// <summary>
﻿        /// Inicializa una nueva instancia de la clase <see cref="DaoContext"/> con el constructor
﻿        /// de conexión especificado.
﻿        /// </summary>
﻿        /// <param name="cnnStr">
﻿        /// El constructor de conexión que proporciona la cadena de conexión y el nombre del
﻿        /// proveedor para el acceso a la base de datos. Este parámetro no puede ser <see langword="null"/>.
﻿        /// </param>
﻿        /// <param name="logger">Instancia del logger para registrar eventos y errores. Opcional.</param>
﻿        /// <param name="metrics">Instancia para el seguimiento de métricas y telemetría. Opcional.</param>
﻿        /// <exception cref="ArgumentNullException">
﻿        /// Se lanza cuando <paramref name="cnnStr"/> es <see langword="null"/>.
﻿        /// </exception>
﻿        /// <exception cref="ArgumentException">
﻿        /// Se lanza cuando no se puede crear la fábrica del proveedor de base de datos.
﻿        /// </exception>
        public DaoContext(IConnectionString cnnStr, ILogger<DaoContext>? logger = null, IMetrics? metrics = null)
        {
            _connectionString = cnnStr ?? throw new ArgumentNullException(nameof(cnnStr));
            _logger = logger;
            _commandPool = new ConcurrentBag<DbCommand>();
            _metrics = metrics ?? NullMetrics.Instance;
            try
            {
                _factory = DbProviderFactories.GetFactory(cnnStr.ProviderName);
                _connection = new Lazy<DbConnection>(CreateConnection);
                _logger?.LogInformation("DaoContext inicializado para el proveedor: {ProviderName}", cnnStr.ProviderName);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error al crear DbProviderFactory para {ProviderName}", cnnStr.ProviderName);
                throw new ArgumentException($"No se pudo crear el proveedor de base de datos: {cnnStr.ProviderName}", ex);
            }
        }

        #endregion Constructors

        #region Properties

        /// <inheritdoc/>
        public DbConnection Connection
           => _openedConnection
             ?? _connection?.Value
             ?? throw new ObjectDisposedException(nameof(DaoContext),
                 "El contexto de acceso a datos ha sido liberado y no puede ser utilizado");

        /// <inheritdoc/>
        public int ConnectionTimeout
        {
            get { return (int)_defaultTimeout.TotalSeconds; }
            set
            {
                if (value <= 0)
                    throw new ArgumentOutOfRangeException(nameof(value), "El tiempo de espera debe ser mayor a cero");

                _defaultTimeout = TimeSpan.FromSeconds(value);
                _logger?.LogDebug("Timeout de conexión establecido en {Timeout} segundos", value);
            }
        }

        /// <inheritdoc/>
        public Action<ISqlExecutorContext>? OnConnectionOpened { get; set; }

        /// <inheritdoc/>
        public Func<ISqlExecutorContext, Task>? OnConnectionOpenedAsync { get; set; }

        /// <inheritdoc/>
        public string ProviderName => _connectionString.ProviderName;

        #endregion Properties

        #region Methods

        /// <inheritdoc/>
        public ITransaction BeginTransaction(IsolationLevel isolationLevel = IsolationLevel.Snapshot)
        {
            EnsureNotDisposed();
            try
            {
                var transaction = new TransactionBase(Connection.BeginTransaction(isolationLevel));
                _logger?.LogDebug("Transacción iniciada con nivel de aislamiento: {IsolationLevel}", isolationLevel);
                return transaction;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error al iniciar transacción con nivel de aislamiento: {IsolationLevel}", isolationLevel);
                throw new DataAccessException("Error al iniciar la transacción de base de datos", null, _connectionString.ProviderName, ex);
            }
        }

        /// <inheritdoc/>
        public DbDataAdapter CreateAdapter(DbCommand command)
        {
            EnsureNotDisposed();
            if (command == null)
                throw new ArgumentNullException(nameof(command));

            try
            {
                DbDataAdapter dataAdapter = _factory.CreateDataAdapter()
                    ?? throw new InvalidOperationException("El proveedor de base de datos no admite adaptadores de datos.");
                dataAdapter.SelectCommand = command;
                return dataAdapter;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error al crear adaptador de datos para el comando");
                throw new DataAccessException("Error al crear adaptador de datos", command.CommandText, _connectionString.ProviderName, ex);
            }
        }

        /// <inheritdoc/>
        public DbCommand CreateCommand(string sql, IDaoParameterCollection? parameters = null,
           CommandType commandType = CommandType.Text, ITransaction? transaction = null)
        {
            EnsureNotDisposed();

            if (string.IsNullOrWhiteSpace(sql))
                throw new ArgumentException("La sentencia SQL no puede estar vacía o ser nula", nameof(sql));

            DbCommand command = GetPooledCommand();

            try
            {
                // Validar compatibilidad de transacción
                if (transaction != null)
                {
                    var tx = ((TransactionBase)transaction).GetTransactionObject()
                        ?? throw new InvalidOperationException("La transacción interna no está activa.");
                    if (tx.Connection != Connection)
                    {
                        ReturnToPool(command);
                        throw new InvalidOperationException("La transacción pertenece a una conexión diferente");
                    }
                    command.Transaction = tx;
                }

                command.Connection = Connection;
                command.CommandText = sql;
                command.CommandType = commandType;
                command.CommandTimeout = (int)_defaultTimeout.TotalSeconds;
                command.Parameters.Clear();

                if (parameters != null)
                {
                    foreach (DbParameter parameter in parameters)
                    {
                        command.Parameters.Add(parameter);
                    }
                }

                _logger?.LogDebug("Comando creado: {CommandType} - {Sql}", commandType, sql);
                return command;
            }
            catch (Exception ex)
            {
                ReturnToPool(command);
                _logger?.LogError(ex, "Error al crear comando: {Sql}", sql);
                throw new DataAccessException("Error al crear comando de base de datos", sql, _connectionString.ProviderName, ex);
            }
        }

        /// <inheritdoc/>
        public DbCommandBuilder CreateCommandBuilder()
        {
            EnsureNotDisposed();
            try
            {
                return _factory.CreateCommandBuilder()
                    ?? throw new InvalidOperationException("El proveedor de base de datos no admite constructores de comandos.");
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error al crear constructor de comandos");
                throw new DataAccessException("Error al crear constructor de comandos", null, _connectionString.ProviderName, ex);
            }
        }

        /// <inheritdoc/>
        public IDaoParameterCollection CreateParameterCollection()
        {
            EnsureNotDisposed();
            return new DaoParameterCollection(CreateParameter);
        }

        /// <inheritdoc/>
        public bool DatabaseExists()
        {
            EnsureNotDisposed();

            if (_connection is not null && _connection.IsValueCreated && _connection.Value.State == ConnectionState.Open)
                return true;

            try
            {
                // Sonda: usa el núcleo sin publicar campo ni invocar hooks para no
                // materializar la conexión lógica del contexto.
                using (var tempConnection = CreateConnectionCore())
                {
                    return tempConnection.State == ConnectionState.Open;
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "La base de datos no está disponible");
                return false;
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        /// <inheritdoc/>
        public int ExecuteNonQuery(string sql, IDaoParameterCollection? parameters = null,
           CommandType commandType = CommandType.Text, ITransaction? transaction = null)
        {
            EnsureNotDisposed();
            var stopwatch = Stopwatch.StartNew();
            DbCommand? command = null;

            try
            {
                command = CreateCommand(sql, parameters, commandType, transaction);
                int result = command.ExecuteNonQuery();

                stopwatch.Stop();
                _metrics.TrackMetric("NonQueryExecutionTime", stopwatch.ElapsedMilliseconds);
                _logger?.LogDebug("ExecuteNonQuery ejecutado: {FilasAfectadas} filas afectadas en {Tiempo}ms",
                    result, stopwatch.ElapsedMilliseconds);

                return result;
            }
            catch (DbException ex)
            {
                stopwatch.Stop();
                _logger?.LogError(ex, "Error en ExecuteNonQuery: {Sql}", sql);
                throw new DataAccessException("Error al ejecutar comando no query", sql, _connectionString.ProviderName, ex);
            }
            finally
            {
                ReturnToPool(command);
            }
        }

        /// <inheritdoc/>
        public async Task<int> ExecuteNonQueryAsync(string sql, IDaoParameterCollection? parameters = null,
           CommandType commandType = CommandType.Text, ITransaction? transaction = null,
           CancellationToken cancellationToken = default)
        {
            EnsureNotDisposed();
            var stopwatch = Stopwatch.StartNew();
            DbCommand? command = null;

            try
            {
                command = CreateCommand(sql, parameters, commandType, transaction);
                int result = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

                stopwatch.Stop();
                _metrics.TrackMetric("NonQueryExecutionTime", stopwatch.ElapsedMilliseconds);
                _logger?.LogDebug("ExecuteNonQueryAsync ejecutado: {FilasAfectadas} filas afectadas en {Tiempo}ms",
                    result, stopwatch.ElapsedMilliseconds);

                return result;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // El proveedor ya informa la cancelación: se propaga su misma excepción.
                stopwatch.Stop();
                _logger?.LogDebug("Ejecución cancelada en {Metodo}: {Sql}", nameof(ExecuteNonQueryAsync), sql);
                throw;
            }
            catch (DbException ex) when (IsExecutionCanceled(ex, cancellationToken))
            {
                stopwatch.Stop();
                _logger?.LogDebug("Ejecución cancelada en {Metodo}: {Sql}", nameof(ExecuteNonQueryAsync), sql);
                throw new OperationCanceledException(CanceledMessage, ex, cancellationToken);
            }
            catch (DbException ex)
            {
                stopwatch.Stop();
                _logger?.LogError(ex, "Error en ExecuteNonQueryAsync: {Sql}", sql);
                throw new DataAccessException("Error al ejecutar comando no query asíncrono", sql, _connectionString.ProviderName, ex);
            }
            finally
            {
                ReturnToPool(command);
            }
        }
        /// <inheritdoc/>
        public IReaderResultSet ExecuteReader(string sql, IDataReaderConverter? translate,
           IDaoParameterCollection? parameters = null, CommandType commandType = CommandType.Text,
           ITransaction? transaction = null)
            => ExecuteReaderCore(sql,translate, parameters, commandType, transaction);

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
        /// <param name="dbDataReader">Opcional: un DbDataReader para usar en lugar de crear uno nuevo desde el comando. Para fines de prueba.</param>
        /// <returns>Una colección de conjuntos de resultados recuperados de un lector de datos.</returns>
        public IReaderResultSet ExecuteReaderCore(string sql, IDataReaderConverter? translate,
           IDaoParameterCollection? parameters = null, CommandType commandType = CommandType.Text,
           ITransaction? transaction = null, DbDataReader? dbDataReader = null)
        {
            EnsureNotDisposed();
            var stopwatch = Stopwatch.StartNew();
            DbCommand? command = null;
            DbDataReader? reader = null;
            ReaderResultSet fullResultSet = new ReaderResultSet(); // Acumula todos los resultados aquí.
            bool moreResultSets = true; 
            try
            {
                if (translate == null)
                {
                    translate = DataReaderConverter.GetDefault();
                }

                if (translate is DataReaderConverter concreteConverter)
                {
                    concreteConverter.SetParametersUsed(parameters);
                }
                fullResultSet.SetParams(parameters);

                if (dbDataReader != null)
                {
                    reader = dbDataReader;
                }
                else
                {
                    command = CreateCommand(sql, parameters, commandType, transaction);
                    reader = command.ExecuteReader();
                }

                using (reader) 
                {
                    do
                    {
                        IReaderResultSet currentResultSet = translate.BuildReaderResultSet(reader, ref moreResultSets);
                        if (currentResultSet is ReaderResultSet rs)
                        {
                            foreach (var item in rs._results) // Acceder a la lista interna para acumulación
                            {
                                fullResultSet.AddResult(item);
                            }
                        }
                    } while (moreResultSets);
                }

                stopwatch.Stop();
                _metrics.TrackMetric("ReaderExecutionTime", stopwatch.ElapsedMilliseconds);
                _logger?.LogDebug("ExecuteReader ejecutado en {Tiempo}ms", stopwatch.ElapsedMilliseconds);

                return fullResultSet;
            }
            catch (DbException ex)
            {
                stopwatch.Stop();
                _logger?.LogError(ex, "Error en ExecuteReader: {Sql}", sql);
                throw new DataAccessException("Error al ejecutar reader", sql, _connectionString.ProviderName, ex);
            }
            finally
            {
                if (command != null)
                {
                    ReturnToPool(command);
                }
            }
        }
        /// <inheritdoc/>
        public async Task<IReaderResultSet> ExecuteReaderAsync(
            string sql,
            IDataReaderConverter? translate,
            IDaoParameterCollection? parameters = null,
            CommandType commandType = CommandType.Text,
            ITransaction? transaction = null,
            CancellationToken cancellationToken = default) => await ExecuteReaderAsyncCore(
            sql,
            translate,
            parameters,
            commandType,
            transaction,
            cancellationToken,
            null);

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
        /// <param name="dbDataReader">Opcional: un DbDataReader para usar en lugar de crear uno nuevo desde el comando. Para fines de prueba.</param>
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
        public async Task<IReaderResultSet> ExecuteReaderAsyncCore(string sql, IDataReaderConverter? translate,
           IDaoParameterCollection? parameters = null, CommandType commandType = CommandType.Text, ITransaction? transaction = null,
           CancellationToken cancellationToken = default, DbDataReader? dbDataReader = null)
        {
            EnsureNotDisposed();
            var stopwatch = Stopwatch.StartNew();
            DbCommand? command = null;
            DbDataReader? reader = null;
            ReaderResultSet fullResultSet = new ReaderResultSet(); // Accumulate all results here
            bool moreResultSets = true; // Initialize to true to enter the do-while loop﻿
            try
            {
                if (translate == null)
                {
                    translate = DataReaderConverter.GetDefault();
                }

                if (translate is DataReaderConverter concreteConverter)
                {
                    concreteConverter.SetParametersUsed(parameters);
                }
                fullResultSet.SetParams(parameters);

                if (dbDataReader != null)
                {
                    reader = dbDataReader;
                }
                else
                {
                    command = CreateCommand(sql, parameters, commandType, transaction);
                    reader = await command.ExecuteReaderAsync(cancellationToken)
                        .ConfigureAwait(false);
                }

                using (reader) // Ensure the reader is disposed after all processing
                {
                    do
                    {
                        IReaderResultSet currentResultSet = translate.BuildReaderResultSet(reader, ref moreResultSets);
                        if (currentResultSet is ReaderResultSet rs)
                        {
                            foreach (var item in rs._results) // Access internal list for accumulation
                            {
                                fullResultSet.AddResult(item);
                            }
                        }
                    } while (moreResultSets);
                }

                stopwatch.Stop();
                _metrics.TrackMetric("ReaderExecutionTime", stopwatch.ElapsedMilliseconds);
                _logger?.LogDebug("ExecuteReaderAsync ejecutado en {Tiempo}ms", stopwatch.ElapsedMilliseconds);

                return fullResultSet;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // El proveedor ya informa la cancelación: se propaga su misma excepción.
                stopwatch.Stop();
                _logger?.LogDebug("Ejecución cancelada en {Metodo}: {Sql}", nameof(ExecuteReaderAsync), sql);
                throw;
            }
            catch (DbException ex) when (IsExecutionCanceled(ex, cancellationToken))
            {
                stopwatch.Stop();
                _logger?.LogDebug("Ejecución cancelada en {Metodo}: {Sql}", nameof(ExecuteReaderAsync), sql);
                throw new OperationCanceledException(CanceledMessage, ex, cancellationToken);
            }
            catch (DbException ex)
            {
                stopwatch.Stop();
                _logger?.LogError(ex, "Error en ExecuteReaderAsync: {Sql}", sql);
                throw new DataAccessException("Error al ejecutar reader asíncrono", sql, _connectionString.ProviderName, ex);
            }
            finally
            {
                if (command != null)
                {
                    ReturnToPool(command);
                }
            }
        }         /// <inheritdoc/>

        public void FillDataSet(string sql, DataSet ds, string tableName, IDaoParameterCollection? parameters = null, CommandType commandType = CommandType.Text, ITransaction? transaction = null)
        {
            EnsureNotDisposed();
            var stopwatch = Stopwatch.StartNew();
            DbCommand? command = null;
            try
            {
                command = CreateCommand(sql, parameters, commandType, transaction);
                using DbDataAdapter adapter = _factory.CreateDataAdapter()
                    ?? throw new InvalidOperationException("El proveedor de base de datos no admite adaptadores de datos.");
                adapter.SelectCommand = command;
                adapter.Fill(ds, tableName);

                stopwatch.Stop();
                _metrics.TrackMetric("FillDataSetExecutionTime", stopwatch.ElapsedMilliseconds);
                _logger?.LogDebug("FillDataSet ejecutado en {Tiempo}ms", stopwatch.ElapsedMilliseconds);
            }
            catch (DbException ex)
            {
                stopwatch.Stop();
                _logger?.LogError(ex, "Error en FillDataSet: {Sql}", sql);
                throw new DataAccessException("Error al llenar DataSet", sql, _connectionString.ProviderName, ex);
            }
            finally
            {
                ReturnToPool(command);
            }
        }

        /// <inheritdoc/>
        public async Task FillDataSetAsync(string sql, DataSet ds, string tableName, IDaoParameterCollection? parameters = null, CommandType commandType = CommandType.Text, ITransaction? transaction = null, CancellationToken cancellationToken = default)
        {
            EnsureNotDisposed();
            var stopwatch = Stopwatch.StartNew();
            DbCommand? command = null;
            try
            {
                command = CreateCommand(sql, parameters, commandType, transaction);
                using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken)
                    .ConfigureAwait(false);

                DataTable dataTable = new DataTable(tableName);
                dataTable.Load(reader);
                ds.Tables.Add(dataTable);

                stopwatch.Stop();
                _metrics.TrackMetric("FillDataSetAsyncExecutionTime", stopwatch.ElapsedMilliseconds);
                _logger?.LogDebug("FillDataSetAsync ejecutado en {Tiempo}ms", stopwatch.ElapsedMilliseconds);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // El proveedor ya informa la cancelación: se propaga su misma excepción.
                stopwatch.Stop();
                _logger?.LogDebug("Ejecución cancelada en {Metodo}: {Sql}", nameof(FillDataSetAsync), sql);
                throw;
            }
            catch (DbException ex) when (IsExecutionCanceled(ex, cancellationToken))
            {
                stopwatch.Stop();
                _logger?.LogDebug("Ejecución cancelada en {Metodo}: {Sql}", nameof(FillDataSetAsync), sql);
                throw new OperationCanceledException(CanceledMessage, ex, cancellationToken);
            }
            catch (DbException ex)
            {
                stopwatch.Stop();
                _logger?.LogError(ex, "Error en FillDataSetAsync: {Sql}", sql);
                throw new DataAccessException("Error al llenar DataSet de forma asíncrona",
                    sql, _connectionString.ProviderName, ex);
            }
            finally
            {
                ReturnToPool(command);
            }
        }

        /// <inheritdoc/>
        public TResult? Scalar<TResult>(string sql, IDaoParameterCollection? parameters = null,
           CommandType commandType = CommandType.Text, ITransaction? transaction = null)
        {
            EnsureNotDisposed();
            var stopwatch = Stopwatch.StartNew();
            DbCommand? command = null;
            try
            {
                command = CreateCommand(sql, parameters, commandType, transaction);
                object? result = command.ExecuteScalar();
                TResult? typedResult = result is DBNull or null ? default : (TResult)Convert.ChangeType(result, typeof(TResult));

                stopwatch.Stop();
                _metrics.TrackMetric("ScalarExecutionTime", stopwatch.ElapsedMilliseconds);
                _logger?.LogDebug("Scalar ejecutado en {Tiempo}ms", stopwatch.ElapsedMilliseconds);

                return typedResult;
            }
            catch (DbException ex)
            {
                stopwatch.Stop();
                _logger?.LogError(ex, "Error en Scalar: {Sql}", sql);
                throw new DataAccessException("Error al ejecutar consulta escalar", sql, _connectionString.ProviderName, ex);
            }
            finally
            {
                ReturnToPool(command);
            }
        }

        /// <inheritdoc/>
        public async Task<TResult?> ScalarAsync<TResult>(string sql, IDaoParameterCollection? parameters = null, CommandType commandType = CommandType.Text, ITransaction? transaction = null, CancellationToken cancellationToken = default)
        {
            EnsureNotDisposed();
            var stopwatch = Stopwatch.StartNew();
            DbCommand? command = null;
            try
            {
                command = CreateCommand(sql, parameters, commandType, transaction);
                object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                // TResult sin restricciones: default es null para tipos por referencia cuando la
                // consulta no retorna valor; el contrato Task<TResult?> lo expresa directamente.
                TResult? typedResult = result is DBNull or null ? default : (TResult)Convert.ChangeType(result, typeof(TResult));

                stopwatch.Stop();
                _metrics.TrackMetric("ScalarAsyncExecutionTime", stopwatch.ElapsedMilliseconds);
                _logger?.LogDebug("ScalarAsync ejecutado en {Tiempo}ms", stopwatch.ElapsedMilliseconds);

                return typedResult;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // El proveedor ya informa la cancelación: se propaga su misma excepción.
                stopwatch.Stop();
                _logger?.LogDebug("Ejecución cancelada en {Metodo}: {Sql}", nameof(ScalarAsync), sql);
                throw;
            }
            catch (DbException ex) when (IsExecutionCanceled(ex, cancellationToken))
            {
                stopwatch.Stop();
                _logger?.LogDebug("Ejecución cancelada en {Metodo}: {Sql}", nameof(ScalarAsync), sql);
                throw new OperationCanceledException(CanceledMessage, ex, cancellationToken);
            }
            catch (DbException ex)
            {
                stopwatch.Stop();
                _logger?.LogError(ex, "Error en ScalarAsync: {Sql}", sql);
                throw new DataAccessException("Error al ejecutar consulta escalar asíncrona", sql, _connectionString.ProviderName, ex);
            }
            finally
            {
                ReturnToPool(command);
            }
        }

        /// <inheritdoc/>
        public int UpdateDataSet(DataSet ds, string selectCommandText, string tableName, CommandType commandType = CommandType.Text, ITransaction? transaction = null)
        {
            EnsureNotDisposed();
            var stopwatch = Stopwatch.StartNew();
            DbCommand? command = null;
            try
            {
                command = CreateCommand(selectCommandText, null, commandType, transaction);
                using DbDataAdapter adapter = _factory.CreateDataAdapter()
                    ?? throw new InvalidOperationException("El proveedor de base de datos no admite adaptadores de datos.");
                adapter.SelectCommand = command;

                using DbCommandBuilder builder = CreateCommandBuilder();
                builder.DataAdapter = adapter;
                adapter.InsertCommand = builder.GetInsertCommand();
                adapter.UpdateCommand = builder.GetUpdateCommand();
                adapter.DeleteCommand = builder.GetDeleteCommand();

                // Asignar transacción a los comandos generados
                if (transaction != null)
                {
                    var tx = ((TransactionBase)transaction).GetTransactionObject();
                    if (adapter.InsertCommand != null) adapter.InsertCommand.Transaction = tx;
                    if (adapter.UpdateCommand != null) adapter.UpdateCommand.Transaction = tx;
                    if (adapter.DeleteCommand != null) adapter.DeleteCommand.Transaction = tx;
                }

                int rowsAffected = adapter.Update(ds, tableName);

                stopwatch.Stop();
                _metrics.TrackMetric("UpdateDataSetExecutionTime", stopwatch.ElapsedMilliseconds);
                _logger?.LogDebug("UpdateDataSet ejecutado: {FilasAfectadas} filas afectadas en {Tiempo}ms",
                    rowsAffected, stopwatch.ElapsedMilliseconds);

                return rowsAffected;
            }
            catch (DbException ex)
            {
                stopwatch.Stop();
                _logger?.LogError(ex, "Error en UpdateDataSet para tabla: {TableName}", tableName);
                throw new DataAccessException("Error al actualizar DataSet", selectCommandText, _connectionString.ProviderName, ex);
            }
            finally
            {
                ReturnToPool(command);
            }
        }

        /// <inheritdoc/>
        public async Task<int> UpdateDataSetAsync(DataSet ds, string selectCommandText, string tableName, CommandType commandType = CommandType.Text, ITransaction? transaction = null, CancellationToken cancellationToken = default)
        {
            EnsureNotDisposed();
            var stopwatch = Stopwatch.StartNew();
            DbCommand? command = null;
            try
            {
                command = CreateCommand(selectCommandText, null,
                    commandType, transaction);
                using DbDataAdapter adapter = _factory.CreateDataAdapter()
                    ?? throw new InvalidOperationException("El proveedor de base de datos no admite adaptadores de datos.");
                adapter.SelectCommand = command;

                using DbCommandBuilder builder = CreateCommandBuilder();
                builder.DataAdapter = adapter;
                // Generar comandos de forma asíncrona si es posible
                await Task.Run(() =>
               {
                   adapter.InsertCommand = builder.GetInsertCommand();
                   adapter.UpdateCommand = builder.GetUpdateCommand();
                   adapter.DeleteCommand = builder.GetDeleteCommand();
               }, cancellationToken).ConfigureAwait(false);

                // Asignar transacción a los comandos generados
                if (transaction != null)
                {
                    var tx = ((TransactionBase)transaction).GetTransactionObject();
                    if (adapter.InsertCommand != null) adapter.InsertCommand.Transaction = tx;
                    if (adapter.UpdateCommand != null) adapter.UpdateCommand.Transaction = tx;
                    if (adapter.DeleteCommand != null) adapter.DeleteCommand.Transaction = tx;
                }

                // Ejecutar actualización de forma asíncrona
                int rowsAffected = await Task.Run(() => adapter.Update(ds, tableName),
                   cancellationToken).ConfigureAwait(false);

                stopwatch.Stop();
                _metrics.TrackMetric("UpdateDataSetAsyncExecutionTime", stopwatch.ElapsedMilliseconds);
                _logger?.LogDebug("UpdateDataSetAsync ejecutado: {FilasAfectadas} filas en {Tiempo}ms",
                    rowsAffected, stopwatch.ElapsedMilliseconds);

                return rowsAffected;
            }
            catch (DbException ex)
            {
                stopwatch.Stop();
                _logger?.LogError(ex, "Error en UpdateDataSetAsync para tabla: {TableName}", tableName);
                throw new DataAccessException("Error al actualizar DataSet de forma asíncrona",
                    selectCommandText, _connectionString.ProviderName, ex);
            }
            finally
            {
                ReturnToPool(command);
            }
        }

        internal DbDataAdapter CreateDataAdapter()
        {
            EnsureNotDisposed();
            return _factory.CreateDataAdapter()
                ?? throw new InvalidOperationException("El proveedor de base de datos no admite adaptadores de datos.");
        }

        /// <summary>
﻿        /// Libera los recursos no administrados utilizados por la clase y opcionalmente libera los
﻿        /// recursos administrados.
﻿        /// </summary>
﻿        /// <param name="disposing">
﻿        /// Es <see langword="true"/> para liberar tanto recursos administrados como no
﻿        /// administrados; es <see langword="false"/> para liberar únicamente recursos no administrados.
﻿        /// </param>
        protected virtual void Dispose(bool disposing)
        {
            if (!_disposedValue)
            {
                if (disposing)
                {
                    _sqlLoggerDisposable?.Dispose();
                    // Liberar conexión de forma segura
                    if (_connection != null && _connection.IsValueCreated)
                    {
                        try
                        {
                            if (_connection.Value.State != ConnectionState.Closed)
                            {
                                _connection.Value.Close();
                            }
                            _connection.Value.Dispose();
                            _logger?.LogDebug("Conexión de base de datos liberada");
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogWarning(ex, "Error al liberar la conexión de base de datos");
                        }
                    }

                    // Liberar comandos del pool con verificación de estado
                    int disposedCount = 0;
                    while (_commandPool.TryTake(out DbCommand? command))
                    {
                        try
                        {
                            if (command.Connection?.State == ConnectionState.Open)
                            {
                                command.Cancel(); // Cancelar operaciones pendientes
                            }
                            command.Dispose();
                            disposedCount++;
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogWarning(ex, "Error al liberar comando del pool");
                        }
                    }

                    _logger?.LogInformation("DaoContext liberado. {Count} comandos eliminados del pool",
                        disposedCount);
                }

                _openedConnection = null;
                _connection = null;
                _disposedValue = true;
            }
        }

        /// <summary>
        /// Indica si una excepción del proveedor se debe a la cancelación del token: el token está
        /// cancelado y la excepción no trae un error del servidor (número distinto de 0 y severidad 11
        /// o mayor), que nunca se oculta como cancelación.
        /// </summary>
        private static bool IsExecutionCanceled(DbException exception, CancellationToken cancellationToken)
            => cancellationToken.IsCancellationRequested
                && !(exception is SqlClient.SqlException sqlException
                    && sqlException.Errors.Cast<SqlClient.SqlError>()
                        .Any(error => error.Number != 0 && error.Class >= 11));

        private DbConnection CreateConnection()
        {
            DbConnection? connection = null;
            try
            {
                connection = CreateConnectionCore();

                // Publicación anticipada: los handlers pueden resolver Connection sin
                // re-entrar en la fábrica del Lazy (semántica sin re-entrada del hook).
                _openedConnection = connection;

                EnableSqlLogging(connection);

                // Invocar delegado síncrono si está configurado
                OnConnectionOpened?.Invoke(this);

                // Invocar delegado asíncrono si está configurado (bloquea la
                // materialización hasta completar). Los handlers deben usar
                // ConfigureAwait(false) para evitar interbloqueos sync-over-async.
                OnConnectionOpenedAsync?.Invoke(this).GetAwaiter().GetResult();

                return connection;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error al crear y abrir conexión de base de datos");

                // Fail-closed: disponer la conexión abierta (sin fugas) y anular la
                // publicación anticipada. El Lazy cachea la excepción y envenena el
                // contexto de forma permanente: todo acceso posterior la re-lanza.
                _openedConnection = null;
                connection?.Dispose();
                throw new DataAccessException("Error al crear conexión de base de datos", null, _connectionString.ProviderName, ex);
            }
        }

        /// <summary>
        /// Crea y abre la conexión física sin publicar <see cref="_openedConnection"/> ni
        /// invocar los hooks de apertura. Usado por la sonda de <see cref="DatabaseExists"/>
        /// para verificar disponibilidad sin materializar la conexión lógica del contexto.
        /// </summary>
        /// <returns>Conexión abierta lista para usar; el llamador es dueño de su disposición.</returns>
        private DbConnection CreateConnectionCore()
        {
            DbConnection connection = _factory.CreateConnection()!;
            connection.ConnectionString = _connectionString.CnnString;
            connection.Open();
            _logger?.LogDebug("Conexión de base de datos creada y abierta");
            return connection;
        }

        private void EnableSqlLogging(DbConnection connection)
        {
            if (_logger != null)
            {
                var options = new SqlLoggingOptions
                {
                    MinimumLogLevel = _logger.IsEnabled(Microsoft.Extensions.Logging.LogLevel.Debug)
                        ? SqlLogLevel.Debug
                        : SqlLogLevel.Warning,
                    FilterSystemMessages = true,
                    IgnoredErrorNumbers = new[] { 5701 } // Ignorar "Changed database context"
                };
                if (_logger is ILoggerService KLogger)
                {
                    _sqlLoggerDisposable = connection.EnableSqlLogging(
                        msg => KLogger.Log(
                            MapToLogLevel(msg.LogLevel),
                            Logger.CommonEventsID.DataAccess,
                            "[SQL] {Message} (Proc:{Procedure}:{Line}, Err:{ErrorNumber}:{Severity})",
                            msg.Message,
                            msg.Procedure,
                            msg.LineNumber,
                            msg.ErrorNumber,
                            msg.Severity),
                        options);
                }
                else
                {
                    _sqlLoggerDisposable = connection.EnableSqlLogging(
                        msg => _logger.Log(
                            MapToLogLevel(msg.LogLevel),
                            "[SQL] {Message} (Proc:{Procedure}:{Line}, Err:{ErrorNumber}:{Severity})",
                            msg.Message,
                            msg.Procedure,
                            msg.LineNumber,
                            msg.ErrorNumber,
                            msg.Severity),
                        options);
                }
            }
        }

        private static Microsoft.Extensions.Logging.LogLevel MapToLogLevel(SqlLogLevel sqlLevel)
        {
            return sqlLevel switch
            {
                SqlLogLevel.Error => Microsoft.Extensions.Logging.LogLevel.Error,
                SqlLogLevel.Warning => Microsoft.Extensions.Logging.LogLevel.Warning,
                SqlLogLevel.Info => Microsoft.Extensions.Logging.LogLevel.Information,
                SqlLogLevel.Debug => Microsoft.Extensions.Logging.LogLevel.Debug,
                _ => Microsoft.Extensions.Logging.LogLevel.Information
            };
        }

        private DbParameter CreateParameter()
                            => _factory.CreateParameter()
                            ?? throw new InvalidOperationException("El proveedor de base de datos no admite la creación de parámetros.");

        private void EnsureNotDisposed()
        {
            if (_disposedValue)
            {
                throw new ObjectDisposedException(nameof(DaoContext), "El contexto de acceso a datos ha sido liberado y no puede ser utilizado");
            }
        }

        private DbCommand GetPooledCommand()
        {
            if (_commandPool.TryTake(out DbCommand? command))
            {
                // Verificar que el comando esté en estado válido
                if (command.Connection != null &&
                   command.Connection.State == ConnectionState.Open)
                {
                    _logger?.LogTrace("Comando reutilizado del pool");
                    return command;
                }
                else
                {
                    // Descargar comando con conexión inválida
                    command.Dispose();
                    _logger?.LogTrace("Comando descartado por conexión inválida");
                }
            }

            // Crear nuevo comando
            DbCommand newCommand = _factory.CreateCommand()
                ?? throw new InvalidOperationException("El proveedor de base de datos no admite la creación de comandos.");
            newCommand.CommandTimeout = (int)_defaultTimeout.TotalSeconds;
            _logger?.LogTrace("Nuevo comando creado");

            return newCommand;
        }

        private void ReturnToPool(DbCommand? command)
        {
            if (command == null) return;

            // Resetear completamente el comando
            ResetCommand(command);

            if (_commandPool.Count < _maxPoolSize &&
                command.Connection != null &&
                command.Connection.State == ConnectionState.Open)
            {
                _commandPool.Add(command);
                _logger?.LogTrace("Comando devuelto al pool. Tamaño actual: {Count}", _commandPool.Count);
            }
            else
            {
                command.Dispose();
                _logger?.LogTrace("Comando descartado, pool lleno o conexión cerrada");
            }
        }

        private void ResetCommand(DbCommand command)
        {
            if (command == null) return;

            // Resetear todas las propiedades a valores por defecto
            command.Parameters.Clear();
            command.CommandText = null;
            command.CommandType = CommandType.Text;
            command.Transaction = null;
            command.CommandTimeout = (int)_defaultTimeout.TotalSeconds;
            command.UpdatedRowSource = UpdateRowSource.Both;
            // Limpiar notificaciones (si aplica)
            if (command is SqlClient.SqlCommand sqlCommand)
            {
                sqlCommand.Notification = null;
            }
        }

        #endregion Methods
    }
}