using KUtilitiesCore.Logger.Options;
using Microsoft.Data.SqlClient;
using System.Data;

namespace KUtilitiesCore.LoggerTests
{
    /// <summary>
    /// Entorno de las pruebas de integración opcionales contra un SQL Server real. Se activa con la
    /// variable <c>KUTILS_IT_SQL_CONNECTION</c> (cadena de conexión completa a una base de pruebas);
    /// cada instancia borra al liberarse las tablas, esquemas y bases de datos que declaró.
    /// </summary>
    internal sealed class SqlLoggerIntegrationEnvironment : IDisposable
    {
        public const string ConnectionVariableName = "KUTILS_IT_SQL_CONNECTION";

        private readonly string _connectionString;
        private readonly List<(string Schema, string Table)> _tables = [];
        private readonly List<string> _schemas = [];
        private readonly List<string> _databases = [];

        private SqlLoggerIntegrationEnvironment(string connectionString)
        {
            // Sin pool: una base creada o borrada por la prueba no debe dejar sesiones reutilizables.
            _connectionString = new SqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString;
        }

        /// <summary>Crea el entorno, o marca la prueba como no concluyente si falta la variable.</summary>
        public static SqlLoggerIntegrationEnvironment Create()
        {
            string? connectionString = Environment.GetEnvironmentVariable(ConnectionVariableName);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                Assert.Inconclusive(
                    $"Prueba de integración omitida: falta la variable {ConnectionVariableName}.");
            }

            return new SqlLoggerIntegrationEnvironment(connectionString!);
        }

        /// <summary>Genera un nombre de tabla único.</summary>
        public static string NewTableName() => $"LogIt_{Guid.NewGuid():N}";

        /// <summary>Crea opciones del logger contra la base de pruebas y recuerda la tabla para borrarla.</summary>
        public SqlLoggerOptions CreateOptions(string? tableName = null, string schemaName = "dbo")
        {
            var options = new SqlLoggerOptions
            {
                ConnectionString = _connectionString,
                SchemaName = schemaName,
                TableName = tableName ?? NewTableName(),
                ApplicationName = "LoggerIntegrationTests"
            };
            Track(options.SchemaName, options.TableName);
            return options;
        }

        /// <summary>Registra una tabla que debe borrarse al liberar el entorno.</summary>
        public void Track(string schemaName, string tableName) => _tables.Add((schemaName, tableName));

        /// <summary>
        /// Crea un esquema con nombre único y lo recuerda para borrarlo. Marca la prueba como no concluyente
        /// si el usuario no puede crear esquemas.
        /// </summary>
        public string CreateSchema()
        {
            if (Scalar("SELECT HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'CREATE SCHEMA');") is not 1)
            {
                Assert.Inconclusive(
                    "Prueba de integración omitida: el usuario no puede crear esquemas.");
            }

            string schemaName = $"LogItSch_{Guid.NewGuid():N}";
            _schemas.Add(schemaName);
            CreateSchema(schemaName);
            return schemaName;
        }

        /// <summary>Vuelve a crear un esquema ya declarado y borrado por la prueba.</summary>
        public void CreateSchema(string schemaName) => Execute($"CREATE SCHEMA {Quote(schemaName)};");

        /// <summary>Borra un esquema vacío.</summary>
        public void DropSchema(string schemaName) => Execute($"DROP SCHEMA {Quote(schemaName)};");

        /// <summary>Indica si existe el esquema.</summary>
        public bool SchemaExists(string schemaName)
            => Scalar("SELECT COUNT(*) FROM sys.schemas WHERE name = @name;", null,
                new SqlParameter("@name", SqlDbType.NVarChar, 128) { Value = schemaName }) is 1;

        /// <summary>Borra la tabla del logger desde otra conexión.</summary>
        public void DropTable(string schemaName, string tableName, string? connectionString = null)
            => Execute($"DROP TABLE {Quote(schemaName)}.{Quote(tableName)};", connectionString);

        /// <summary>
        /// Hace que, en una base reservada, cada <c>CREATE TABLE</c> se pierda frente a otra sesión: un trigger
        /// deshace la instrucción, la ejecuta por su cuenta y falla, de modo que quien la lanzó recibe un error
        /// y la tabla existe. La carrera real (error 2714) no se puede forzar con bloqueos.
        /// </summary>
        public void SimulateTableCreatedByAnotherSession(string connectionString)
            => Execute(
                """
                CREATE TRIGGER [SimulateLostRace] ON DATABASE FOR CREATE_TABLE AS
                BEGIN
                    SET NOCOUNT ON;
                    DECLARE @statement nvarchar(max) =
                        EVENTDATA().value('(/EVENT_INSTANCE/TSQLCommand/CommandText)[1]', 'nvarchar(max)');
                    ROLLBACK;
                    EXEC (@statement);
                    RAISERROR('Otra sesion creo la tabla.', 16, 1);
                END
                """,
                connectionString);

        /// <summary>Crea la tabla del logger sin la columna <c>ApplicationName</c>.</summary>
        public void CreateTableWithoutApplicationName(SqlLoggerOptions options)
            => Execute(
                $"CREATE TABLE {Quote(options.SchemaName)}.{Quote(options.TableName)} (" +
                "[Id] int IDENTITY(1,1) NOT NULL PRIMARY KEY, [Timestamp] datetime2(7) NOT NULL, " +
                "[LogLevel] nvarchar(50) NOT NULL, [Category] nvarchar(255) NOT NULL, [EventId] int NULL, " +
                "[UserName] nvarchar(255) NULL, [Message] nvarchar(max) NULL, [Exception] nvarchar(max) NULL);");

        /// <summary>Cuenta las filas de la tabla del logger, tenga las columnas que tenga.</summary>
        public int CountRows(SqlLoggerOptions options)
            => (int)Scalar(
                $"SELECT COUNT(*) FROM {Quote(options.SchemaName)}.{Quote(options.TableName)};",
                options.ConnectionString)!;

        /// <summary>
        /// Reserva el nombre de una base de datos inexistente y devuelve la cadena de conexión que la usa.
        /// Marca la prueba como no concluyente si el usuario no puede crear bases de datos.
        /// </summary>
        public (string DatabaseName, string ConnectionString) ReserveDatabase()
        {
            if (Scalar("SELECT HAS_PERMS_BY_NAME(NULL, NULL, 'CREATE ANY DATABASE');") is not 1)
            {
                Assert.Inconclusive(
                    "Prueba de integración omitida: el usuario no puede crear bases de datos.");
            }

            string databaseName = $"LogItDb_{Guid.NewGuid():N}";
            _databases.Add(databaseName);
            var builder = new SqlConnectionStringBuilder(_connectionString) { InitialCatalog = databaseName };
            return (databaseName, builder.ConnectionString);
        }

        /// <summary>Crea la base de datos reservada.</summary>
        public void CreateDatabase(string databaseName) => Execute($"CREATE DATABASE {Quote(databaseName)};");

        /// <summary>Crea una tabla mínima que sirve de centinela.</summary>
        public void CreateSentinelTable(string tableName)
        {
            Track("dbo", tableName);
            Execute($"CREATE TABLE [dbo].{Quote(tableName)} (Id int NOT NULL);");
        }

        /// <summary>Indica si existe una tabla con exactamente ese nombre.</summary>
        public bool TableExists(string schemaName, string tableName, string? connectionString = null)
        {
            const string query =
                "SELECT COUNT(*) FROM sys.tables WHERE schema_id = SCHEMA_ID(@schema) AND name = @table;";
            return Scalar(query, connectionString,
                new SqlParameter("@schema", SqlDbType.NVarChar, 128) { Value = schemaName },
                new SqlParameter("@table", SqlDbType.NVarChar, 128) { Value = tableName }) is 1;
        }

        /// <summary>Indica si existe la base de datos.</summary>
        public bool DatabaseExists(string databaseName)
            => Scalar("SELECT COUNT(*) FROM sys.databases WHERE name = @name;", null,
                new SqlParameter("@name", SqlDbType.NVarChar, 128) { Value = databaseName }) is 1;

        /// <summary>Describe las columnas de la tabla del logger en orden: nombre, tipo y nulabilidad.</summary>
        public IReadOnlyList<string> ReadColumns(SqlLoggerOptions options)
        {
            using var connection = Open(options.ConnectionString);
            using var command = new SqlCommand(
                "SELECT COLUMN_NAME + ' ' + DATA_TYPE + " +
                "CASE WHEN DATA_TYPE = 'nvarchar' THEN '(' + CASE CHARACTER_MAXIMUM_LENGTH WHEN -1 THEN 'max' " +
                "ELSE CAST(CHARACTER_MAXIMUM_LENGTH AS varchar(10)) END + ')' " +
                "WHEN DATA_TYPE = 'datetime2' THEN '(' + CAST(DATETIME_PRECISION AS varchar(10)) + ')' ELSE '' END + " +
                "CASE IS_NULLABLE WHEN 'YES' THEN ' NULL' ELSE ' NOT NULL' END " +
                "FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = @schema AND TABLE_NAME = @table " +
                "ORDER BY ORDINAL_POSITION;",
                connection);
            command.Parameters.Add("@schema", SqlDbType.NVarChar, 128).Value = options.SchemaName;
            command.Parameters.Add("@table", SqlDbType.NVarChar, 128).Value = options.TableName;
            using SqlDataReader reader = command.ExecuteReader();

            var columns = new List<string>();
            while (reader.Read())
            {
                columns.Add(reader.GetString(0));
            }

            return columns;
        }

        /// <summary>Lee las filas escritas por el logger en el orden de inserción.</summary>
        public IReadOnlyList<LogRow> ReadRows(SqlLoggerOptions options)
        {
            using var connection = Open(options.ConnectionString);
            using var command = new SqlCommand(
                "SELECT [Timestamp], [LogLevel], [Category], [UserName], [Message], [Exception], [ApplicationName], [EventId] " +
                $"FROM {Quote(options.SchemaName)}.{Quote(options.TableName)} ORDER BY [Id];",
                connection);
            using SqlDataReader reader = command.ExecuteReader();

            var rows = new List<LogRow>();
            while (reader.Read())
            {
                rows.Add(new LogRow(
                    reader.GetDateTime(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4),
                    reader.IsDBNull(5) ? null : reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetInt32(7)));
            }

            return rows;
        }

        public void Dispose()
        {
            // Se intentan todos los borrados: un fallo no debe dejar huérfanos los demás objetos.
            IEnumerable<string> statements = _tables.Distinct()
                .Select(target => $"DROP TABLE IF EXISTS {Quote(target.Schema)}.{Quote(target.Table)};")
                // Los esquemas después de las tablas: solo se pueden borrar vacíos.
                .Concat(_schemas.Select(schema => $"DROP SCHEMA IF EXISTS {Quote(schema)};"))
                .Concat(_databases.Select(database => $"DROP DATABASE IF EXISTS {Quote(database)};"));

            var failures = new List<Exception>();
            foreach (string statement in statements.ToList())
            {
                try
                {
                    Execute(statement);
                }
                catch (SqlException ex)
                {
                    failures.Add(ex);
                }
            }

            if (failures.Count > 0)
            {
                throw new AggregateException("No se pudieron borrar todos los objetos de la prueba.", failures);
            }
        }

        private static string Quote(string name) => "[" + name.Replace("]", "]]") + "]";

        private SqlConnection Open(string? connectionString = null)
        {
            var connection = new SqlConnection(connectionString ?? _connectionString);
            connection.Open();
            return connection;
        }

        private void Execute(string sql, string? connectionString = null)
        {
            using var connection = Open(connectionString);
            using var command = new SqlCommand(sql, connection);
            command.ExecuteNonQuery();
        }

        private object? Scalar(string sql, string? connectionString = null, params SqlParameter[] parameters)
        {
            using var connection = Open(connectionString);
            using var command = new SqlCommand(sql, connection);
            command.Parameters.AddRange(parameters);
            return command.ExecuteScalar();
        }
    }

    /// <summary>Fila leída de la tabla de registro.</summary>
    internal sealed record LogRow(
        DateTime Timestamp,
        string LogLevel,
        string Category,
        string? UserName,
        string? Message,
        string? Exception,
        string? ApplicationName,
        int? EventId);
}
