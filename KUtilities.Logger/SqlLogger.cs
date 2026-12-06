using KUtilitiesCore.Logger.Helpers;
using KUtilitiesCore.Logger.Options;
using Microsoft.Extensions.Logging;
using System;
using System.Data;
using Microsoft.Data.SqlClient;
using KUtilitiesCore.Logger.Info;

namespace KUtilitiesCore.Logger
{
    /// <summary>
    /// Implementación de logger que escribe entradas en una tabla de SQL Server.
    /// </summary>
    /// <typeparam name="TCategoryName">Categoría del logger.</typeparam>
    /// <remarks>
    /// <para>
    /// Cada valor se envía con el tipo y tamaño de su columna: <c>Timestamp</c> <c>datetime2(7)</c>, <c>EventId</c>
    /// <c>int</c>, <c>LogLevel</c> <c>nvarchar(50)</c>, <c>Category</c> y <c>UserName</c> <c>nvarchar(255)</c>,
    /// <c>ApplicationName</c> <c>nvarchar(100)</c>, <c>Message</c> y <c>Exception</c> <c>nvarchar(max)</c>.
    /// Los valores nulos se guardan como <c>NULL</c>.
    /// </para>
    /// <para>
    /// Un texto más largo que su columna se recorta al tamaño de la columna en lugar de perder la entrada.
    /// </para>
    /// <para>
    /// El usuario se resuelve una vez por entrada, antes de conectar. Si la resolución lanza, la entrada se
    /// guarda con <c>UserName</c> <c>NULL</c>.
    /// </para>
    /// <para>
    /// Con <see cref="SqlLoggerOptions.AutoCreateTable"/>, si una escritura falla porque la tabla no existe
    /// (error 208 de SQL Server), la tabla se comprueba y se crea de nuevo y esa entrada se reintenta una sola
    /// vez. Así, una tabla borrada mientras la aplicación escribe vuelve a aparecer; para evitarlo, desactiva
    /// la creación automática. Si no se puede recrear (por ejemplo, porque falta su esquema), cada escritura lo
    /// vuelve a intentar mientras dure ese estado. Las escrituras que terminan bien no consultan el esquema, y
    /// cualquier otro error pierde la entrada sin reintentar.
    /// </para>
    /// <para>
    /// Varios procesos pueden compartir la tabla: si la creación falla pero la tabla ya existe porque otro la
    /// creó a la vez, se da por creada y la entrada no se pierde.
    /// </para>
    /// <para>
    /// <see cref="SqlLoggerOptions.SchemaName"/> y <see cref="SqlLoggerOptions.TableName"/> se tratan siempre como
    /// identificadores delimitados y se leen al construir el logger. Los errores de validación y de escritura no
    /// se propagan: se escriben en la salida de depuración.
    /// </para>
    /// </remarks>
    public class SqlLogger<TCategoryName> : LoggerServiceAbstract<TCategoryName, SqlLoggerOptions>, ISqlLoggerService<TCategoryName>
    {
        private const int LogLevelSize = 50;
        private const int CategorySize = 255;
        private const int UserNameSize = 255;
        private const int ApplicationNameSize = 100;
        private const int MaxSize = -1;
        private const byte TimestampScale = 7;
        private const int InvalidObjectNameError = 208;

        private readonly string _qualifiedTableName;

        /// <summary>
        /// Inicializa una nueva instancia de la clase <see cref="SqlLogger{TCategoryName}"/>.
        /// </summary>
        /// <param name="options">Opciones de configuración.</param>
        public SqlLogger(SqlLoggerOptions options) : base(options)
        {
            _qualifiedTableName = $"{QuoteIdentifier(options.SchemaName)}.{QuoteIdentifier(options.TableName)}";

            if (options.AutoCreateTable)
            {
                EnsureDatabaseCreated();
            }
        }

        /// <inheritdoc/>
        internal override void WriteLog(LogEntry entry)
        {
            try
            {
                // Antes de conectar: el delegado es código del consumidor y no debe retener la conexión.
                string? userName = GetSafeResolveduser();
                string? exception = entry.Exception != null
                    ? new ExceptionInfo(entry.Exception).GetReport()
                    : null;

                try
                {
                    InsertEntry(entry, userName, exception);
                }
                catch (SqlException ex) when (LogOptions.AutoCreateTable && IsMissingTable(ex))
                {
                    // El 208 se produce al compilar: el INSERT no llegó a ejecutarse y repetirlo no duplica.
                    System.Diagnostics.Debug.WriteLine("La tabla del registro SQL no existe; se vuelve a crear.");
                    SqlLogTableRegistry.Revalidate(
                        LogOptions.ConnectionString, _qualifiedTableName, CreateTableIfMissing);
                    InsertEntry(entry, userName, exception);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al escribir en el registro SQL: {ex.Message}");
            }
        }

        private void InsertEntry(LogEntry entry, string? userName, string? exception)
        {
            using (var connection = new SqlConnection(LogOptions.ConnectionString))
            {
                connection.Open();
                string query = $@"
                    INSERT INTO {_qualifiedTableName} 
                    ([Timestamp], [LogLevel], [Category], [EventId], [UserName], [Message], [Exception], [ApplicationName])
                    VALUES (@Timestamp, @LogLevel, @Category, @EventId, @UserName, @Message, @Exception, @ApplicationName)";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.Add("@Timestamp", SqlDbType.DateTime2).Scale = TimestampScale;
                    command.Parameters["@Timestamp"].Value = entry.Timestamp;
                    command.Parameters.Add("@EventId", SqlDbType.Int).Value = entry.Event.Id;
                    AddText(command, "@LogLevel", LogLevelSize, entry.Level.ToString());
                    AddText(command, "@Category", CategorySize, CategoryName);
                    AddText(command, "@UserName", UserNameSize, userName);
                    AddText(command, "@Message", MaxSize, entry.Message);
                    AddText(command, "@Exception", MaxSize, exception);
                    AddText(command, "@ApplicationName", ApplicationNameSize, LogOptions.ApplicationName);

                    command.ExecuteNonQuery();
                }
            }
        }

        // Se decide por el número del error: los mensajes del servidor están localizados.
        private static bool IsMissingTable(SqlException exception)
        {
            foreach (SqlError error in exception.Errors)
            {
                if (error.Number == InvalidObjectNameError) return true;
            }

            return false;
        }

        // SqlClient envía como mucho "size" caracteres, así que un texto más largo se recorta.
        private static void AddText(SqlCommand command, string name, int size, string? value)
            => command.Parameters.Add(name, SqlDbType.NVarChar, size).Value = (object?)value ?? DBNull.Value;

        // Los identificadores no admiten parámetros: se delimitan duplicando el corchete de cierre.
        private static string QuoteIdentifier(string? name)
            => "[" + (name ?? string.Empty).Replace("]", "]]") + "]";

        private string? GetSafeResolveduser()
        {
            try
            {
                return LogOptions.ResolveUser != null
                    ? LogOptions.ResolveUser() // delegado configurable
                    : Environment.UserName; // fallback
            }
            catch (Exception ex)
            {
                // Solo el tipo: el mensaje del código del consumidor puede llevar datos de identidad.
                System.Diagnostics.Debug.WriteLine(
                    $"No se pudo resolver el usuario del registro SQL ({ex.GetType().Name}); la entrada se guarda sin usuario.");
                return null;
            }
        }

        /// <summary>
        /// Comprueba que exista la tabla de registro y la crea si falta.
        /// </summary>
        /// <remarks>
        /// La comprobación se hace una vez por destino (cadena de conexión, esquema y tabla) en el proceso,
        /// compartida entre todas las categorías, y se repite cuando una escritura informa que la tabla no
        /// existe. Si falla no se recuerda, de modo que la siguiente llamada vuelve a intentarlo; el error no se
        /// propaga. Las comprobaciones pendientes se hacen de una en una: mientras el servidor no responde,
        /// cada logger nuevo puede esperar en fila hasta el tiempo de conexión.
        /// </remarks>
        public void EnsureDatabaseCreated()
        {
            try
            {
                SqlLogTableRegistry.EnsureValidated(
                    LogOptions.ConnectionString, _qualifiedTableName, CreateTableIfMissing);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al preparar la tabla del registro SQL: {ex.Message}");
            }
        }

        private void CreateTableIfMissing()
        {
            using (var connection = new SqlConnection(LogOptions.ConnectionString))
            {
                connection.Open();
                string createTableSql = $@"
                    IF OBJECT_ID(@objectName, N'U') IS NULL
                    BEGIN
                        CREATE TABLE {_qualifiedTableName}(
                            [Id] [int] IDENTITY(1,1) NOT NULL PRIMARY KEY,
                            [Timestamp] [datetime2]({TimestampScale}) NOT NULL,
                            [LogLevel] [nvarchar]({LogLevelSize}) NOT NULL,
                            [Category] [nvarchar]({CategorySize}) NOT NULL,
                            [EventId] [int] NULL,
                            [UserName] [nvarchar]({UserNameSize}) NULL,
                            [Message] [nvarchar](max) NULL,
                            [Exception] [nvarchar](max) NULL,
                            [ApplicationName] [nvarchar]({ApplicationNameSize}) NULL
                        )
                    END";

                using (var command = new SqlCommand(createTableSql, connection))
                {
                    command.Parameters.Add("@objectName", SqlDbType.NVarChar, MaxSize).Value = _qualifiedTableName;
                    try
                    {
                        command.ExecuteNonQuery();
                    }
                    catch (SqlException)
                    {
                        // La comprobación y el CREATE no son atómicos entre sesiones: otro proceso pudo
                        // crearla en medio (error 2714). Si la tabla existe, no hay nada que recuperar.
                        if (!TableExists()) throw;
                    }
                }
            }
        }

        // Conexión propia: tras un error, la del CREATE puede no ser reutilizable.
        private bool TableExists()
        {
            using (var connection = new SqlConnection(LogOptions.ConnectionString))
            {
                connection.Open();
                const string query = "SELECT CASE WHEN OBJECT_ID(@objectName, N'U') IS NULL THEN 0 ELSE 1 END";
                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.Add("@objectName", SqlDbType.NVarChar, MaxSize).Value = _qualifiedTableName;
                    return (int)command.ExecuteScalar() == 1;
                }
            }
        }
    }
}
