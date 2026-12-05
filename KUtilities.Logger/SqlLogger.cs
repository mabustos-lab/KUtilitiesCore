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
                
                using (var connection = new SqlConnection(LogOptions.ConnectionString))
                {
                    connection.Open();
                    string query = $@"
                        INSERT INTO {_qualifiedTableName} 
                        ([Timestamp], [LogLevel], [Category], [EventId], [UserName], [Message], [Exception], [ApplicationName])
                        VALUES (@Timestamp, @LogLevel, @Category, @EventId, @UserName, @Message, @Exception, @ApplicationName)";

                    using (var command = new SqlCommand(query, connection))
                    {
                        string? exception = entry.Exception != null
                            ? new ExceptionInfo(entry.Exception).GetReport()
                            : null;

                        command.Parameters.Add("@Timestamp", SqlDbType.DateTime2).Scale = TimestampScale;
                        command.Parameters["@Timestamp"].Value = entry.Timestamp;
                        command.Parameters.Add("@EventId", SqlDbType.Int).Value = entry.Event.Id;
                        AddText(command, "@LogLevel", LogLevelSize, entry.Level.ToString());
                        AddText(command, "@Category", CategorySize, CategoryName);
                        AddText(command, "@UserName", UserNameSize, GetSafeResolveduser());
                        AddText(command, "@Message", MaxSize, entry.Message);
                        AddText(command, "@Exception", MaxSize, exception);
                        AddText(command, "@ApplicationName", ApplicationNameSize, LogOptions.ApplicationName);

                        command.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al escribir en el registro SQL: {ex.Message}");
            }
        }

        // SqlClient envía como mucho "size" caracteres, así que un texto más largo se recorta.
        private static void AddText(SqlCommand command, string name, int size, string? value)
            => command.Parameters.Add(name, SqlDbType.NVarChar, size).Value = (object?)value ?? DBNull.Value;

        // Los identificadores no admiten parámetros: se delimitan duplicando el corchete de cierre.
        private static string QuoteIdentifier(string? name)
            => "[" + (name ?? string.Empty).Replace("]", "]]") + "]";

        private string? GetSafeResolveduser()
        {
            string userName = string.Empty;

            if (LogOptions.ResolveUser != null)
            {
                userName = LogOptions.ResolveUser(); // delegado configurable
            }
            else
            {
                userName = Environment.UserName; // fallback
            }
            return userName;
        }

        /// <summary>
        /// Comprueba que exista la tabla de registro y la crea si falta.
        /// </summary>
        /// <remarks>
        /// La comprobación se hace una vez por destino (cadena de conexión, esquema y tabla) en el proceso,
        /// compartida entre todas las categorías. Si falla no se recuerda, de modo que la siguiente llamada
        /// vuelve a intentarlo; el error no se propaga. Las comprobaciones pendientes se hacen de una en una:
        /// mientras el servidor no responde, cada logger nuevo puede esperar en fila hasta el tiempo de conexión.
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
                    command.ExecuteNonQuery();
                }
            }
        }
    }
}
