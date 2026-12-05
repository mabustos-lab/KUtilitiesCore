using KUtilitiesCore.Dal.ConnectionBuilder;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace KUtilitiesCore.Dal.Tests
{
    /// <summary>
    /// Proveedor simulado, sin red, para las pruebas de cancelación de <see cref="DaoContext"/>.
    /// Cada instancia se registra con un nombre propio en <see cref="DbProviderFactories"/>.
    /// </summary>
    internal sealed class CancellationFakeProviderFactory : DbProviderFactory, IDisposable
    {
        private readonly string _providerName = $"KUtilitiesCore.Tests.Cancellation.{Guid.NewGuid():N}";

        public CancellationFakeProviderFactory() => DbProviderFactories.RegisterFactory(_providerName, this);

        /// <summary>Excepción que lanza la ejecución de los comandos.</summary>
        public DbException Error { get; set; } = new FakeDbException();

        /// <summary>
        /// Si es <see langword="true"/>, la ejecución espera a que se cancele el token antes de lanzar
        /// <see cref="Error"/>; si es <see langword="false"/>, la lanza de inmediato.
        /// </summary>
        public bool WaitsForCancellation { get; set; } = true;

        /// <summary>Se completa cuando un comando empieza a ejecutarse con un token sin cancelar.</summary>
        public TaskCompletionSource ExecutionStarted { get; }
            = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Acción que se ejecuta justo antes de lanzar <see cref="Error"/>.</summary>
        public Action? BeforeThrow { get; set; }

        public DaoContext CreateContext(Microsoft.Extensions.Logging.ILogger<DaoContext>? logger = null)
            => new(new FakeConnectionString(_providerName), logger);

        public override DbConnection CreateConnection() => new FakeDbConnection();

        public override DbCommand CreateCommand() => new FakeDbCommand(this);

        public override DbParameter CreateParameter() => new SqlParameter();

        public void Dispose() => DbProviderFactories.UnregisterFactory(_providerName);

        private sealed class FakeConnectionString(string providerName) : IConnectionString
        {
            public string CnnString { get; } = "Server=fake";

            public string ProviderName { get; set; } = providerName;
        }
    }

    /// <summary>Conexión simulada que se abre sin red.</summary>
    internal sealed class FakeDbConnection : DbConnection
    {
        private ConnectionState _state = ConnectionState.Closed;

        [AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;

        public override string Database => string.Empty;

        public override string DataSource => string.Empty;

        public override string ServerVersion => string.Empty;

        public override ConnectionState State => _state;

        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();

        public override void Open() => _state = ConnectionState.Open;

        public override void Close() => _state = ConnectionState.Closed;

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
            => throw new NotSupportedException();

        protected override DbCommand CreateDbCommand() => throw new NotSupportedException();
    }

    /// <summary>
    /// Comando simulado cuya ejecución asíncrona falla con la excepción configurada en la fábrica.
    /// </summary>
    internal sealed class FakeDbCommand(CancellationFakeProviderFactory factory) : DbCommand
    {
        // La colección de parámetros de un SqlCommand evita escribir un doble de DbParameterCollection.
        private readonly SqlCommand _parameterHolder = new();

        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;

        public override int CommandTimeout { get; set; }

        public override CommandType CommandType { get; set; }

        public override bool DesignTimeVisible { get; set; }

        public override UpdateRowSource UpdatedRowSource { get; set; }

        protected override DbConnection? DbConnection { get; set; }

        protected override DbParameterCollection DbParameterCollection => _parameterHolder.Parameters;

        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel()
        {
        }

        public override void Prepare()
        {
        }

        public override int ExecuteNonQuery() => throw factory.Error;

        public override object? ExecuteScalar() => throw factory.Error;

        public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
            => FailAsync<int>(cancellationToken);

        public override Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken)
            => FailAsync<object?>(cancellationToken);

        protected override Task<DbDataReader> ExecuteDbDataReaderAsync(
            CommandBehavior behavior, CancellationToken cancellationToken)
            => FailAsync<DbDataReader>(cancellationToken);

        protected override DbParameter CreateDbParameter() => new SqlParameter();

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw factory.Error;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _parameterHolder.Dispose();
            base.Dispose(disposing);
        }

        private async Task<T> FailAsync<T>(CancellationToken cancellationToken)
        {
            // Igual que SqlClient, un token cancelado de antemano termina la tarea sin ejecutar nada.
            cancellationToken.ThrowIfCancellationRequested();
            factory.ExecutionStarted.TrySetResult();
            if (factory.WaitsForCancellation)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
            factory.BeforeThrow?.Invoke();
            throw factory.Error;
        }
    }

    /// <summary>Excepción de un proveedor distinto de SqlClient.</summary>
    internal sealed class FakeDbException : DbException
    {
        public FakeDbException()
            : base("Fallo del proveedor simulado.")
        {
        }
    }
}
