using KUtilitiesCore.Dal;
using KUtilitiesCore.Dal.ConnectionBuilder;
using Microsoft.Data.SqlClient;
using System.Data.Common;

namespace KUtilitiesCore.Dal.Tests
{
    /// <summary>
    /// Entorno de las pruebas de integración opcionales contra un SQL Server real. Se activa con la
    /// variable <c>KUTILS_IT_SQL_CONNECTION</c> (cadena de conexión completa a una base de pruebas);
    /// cada instancia crea su propia tabla destino y la borra al liberarse.
    /// </summary>
    internal sealed class SqlIntegrationEnvironment : IDisposable
    {
        public const string ConnectionVariableName = "KUTILS_IT_SQL_CONNECTION";

        private const string ProviderName = "System.Data.SqlClient";

        // Si una transacción sin finalizar retiene bloqueos, la prueba falla en lugar de colgarse.
        private const int CommandTimeoutSeconds = 15;

        private readonly string _connectionString;

        private SqlIntegrationEnvironment(string connectionString)
        {
            // Sin pool: sp_reset_connection no restablece el nivel de aislamiento, y una sesión reutilizada
            // arrastraría el de otra prueba.
            _connectionString = new SqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString;
            TableName = $"dbo.BulkIt_{Guid.NewGuid():N}";
        }

        /// <summary>Nombre calificado de la tabla destino propia de esta instancia.</summary>
        public string TableName { get; }

        /// <summary>
        /// Crea el entorno y su tabla destino, o marca la prueba como no concluyente si falta la variable.
        /// </summary>
        public static SqlIntegrationEnvironment Create()
        {
            string? connectionString = Environment.GetEnvironmentVariable(ConnectionVariableName);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                Assert.Inconclusive(
                    $"Prueba de integración omitida: falta la variable {ConnectionVariableName}.");
            }

            DbProviderFactories.RegisterFactory(ProviderName, SqlClientFactory.Instance);

            var environment = new SqlIntegrationEnvironment(connectionString!);
            using var context = environment.CreateContext();
            context.ExecuteNonQuery(
                $"CREATE TABLE {environment.TableName} (Id int NOT NULL, Name nvarchar(50) NOT NULL);");
            return environment;
        }

        /// <summary>Crea un contexto nuevo contra la base de pruebas; el llamador lo libera.</summary>
        public DaoContext CreateContext()
            => new(new EnvironmentConnectionString(_connectionString)) { ConnectionTimeout = CommandTimeoutSeconds };

        /// <summary>Cuenta las filas persistidas usando un contexto (y una transacción) independiente.</summary>
        public int CountRows()
        {
            using var context = CreateContext();
            return context.Scalar<int>($"SELECT COUNT(*) FROM {TableName};");
        }

        public void Dispose()
        {
            using var context = CreateContext();
            context.ExecuteNonQuery($"DROP TABLE IF EXISTS {TableName};");
        }

        private sealed class EnvironmentConnectionString(string connectionString) : IConnectionString
        {
            public string CnnString { get; } = connectionString;

            public string ProviderName { get; set; } = SqlIntegrationEnvironment.ProviderName;
        }
    }
}
