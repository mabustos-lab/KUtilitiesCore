using KUtilitiesCore.Logger;
using KUtilitiesCore.Logger.Options;
using KUtilitiesCore.Logger.Providers;
using Microsoft.Extensions.Logging;

namespace KUtilitiesCore.LoggerTests
{
    [TestClass]
    [TestCategory("Integration")]
    public class SqlLoggerIntegrationTests
    {
        private const string UnreachableConnectionString =
            "Server=127.0.0.1,1;Database=Unreachable;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=1";

        #region Column types

        [TestMethod]
        public void Log_StoresTimestampWithFullPrecision()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();
            ILoggerService<CategoryA> logger = CreateLogger<CategoryA>(options);

            DateTime before = DateTime.Now;
            logger.LogInformation("first", null);
            logger.LogInformation("second", null);
            logger.LogInformation("third", null);
            DateTime after = DateTime.Now;

            IReadOnlyList<LogRow> rows = environment.ReadRows(options);
            Assert.HasCount(3, rows);
            foreach (LogRow row in rows)
            {
                Assert.IsTrue(row.Timestamp >= before && row.Timestamp <= after,
                    $"{row.Timestamp:O} fuera de la ventana {before:O} - {after:O}");
            }

            Assert.IsTrue(rows.Any(row => !IsDateTimeRounded(row.Timestamp)),
                "Todas las marcas de tiempo están redondeadas a la precisión de datetime.");
            Assert.IsTrue(rows.Any(row => row.Timestamp.Ticks % TimeSpan.TicksPerMillisecond != 0),
                "Ninguna marca de tiempo conserva fracción por debajo del milisegundo.");
        }

        [TestMethod]
        public void Log_StoresLongMessageCompletely()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();
            string message = new('m', 10_000);

            CreateLogger<CategoryA>(options).LogInformation(message, null);

            LogRow row = SingleRow(environment, options);
            Assert.IsNotNull(row.Message);
            Assert.IsTrue(row.Message.EndsWith(message, StringComparison.Ordinal));
        }

        [TestMethod]
        public void Log_StoresExceptionReport()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();
            string detail = new('e', 9_000);

            CreateLogger<CategoryA>(options).LogError(new InvalidOperationException(detail), "failure", null);

            LogRow row = SingleRow(environment, options);
            Assert.IsNotNull(row.Exception);
            Assert.Contains(detail, row.Exception);
            Assert.Contains(nameof(InvalidOperationException), row.Exception);
        }

        [TestMethod]
        public void Log_StoresEventId()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();

            CreateLogger<CategoryA>(options).LogInformation("message", new EventId(4321, "Sample"));

            Assert.AreEqual(4321, SingleRow(environment, options).EventId);
        }

        [TestMethod]
        public void CreateLogger_CreatesColumnsWithDeclaredTypes()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();

            CreateLogger<CategoryA>(options);

            CollectionAssert.AreEqual(
                new[]
                {
                    "Id int NOT NULL",
                    "Timestamp datetime2(7) NOT NULL",
                    "LogLevel nvarchar(50) NOT NULL",
                    "Category nvarchar(255) NOT NULL",
                    "EventId int NULL",
                    "UserName nvarchar(255) NULL",
                    "Message nvarchar(max) NULL",
                    "Exception nvarchar(max) NULL",
                    "ApplicationName nvarchar(100) NULL"
                },
                environment.ReadColumns(options).ToArray());
        }

        #endregion

        #region Nulls and long texts

        [TestMethod]
        public void Log_WithNullUser_StoresNull()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();
            options.ResolveUser = () => null!;

            CreateLogger<CategoryA>(options).LogInformation("message", null);

            Assert.IsNull(SingleRow(environment, options).UserName);
        }

        [TestMethod]
        public void Log_WithoutException_StoresNull()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();

            CreateLogger<CategoryA>(options).LogInformation("message", null);

            Assert.IsNull(SingleRow(environment, options).Exception);
        }

        [TestMethod]
        public void Log_WithLongApplicationName_TruncatesToColumnSize()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();
            string applicationName = new string('a', 100) + new string('b', 50);
            options.ApplicationName = applicationName;

            CreateLogger<CategoryA>(options).LogInformation("message", null);

            Assert.AreEqual(applicationName[..100], SingleRow(environment, options).ApplicationName);
        }

        [TestMethod]
        public void Log_WithLongUserName_TruncatesToColumnSize()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();
            string userName = new string('u', 255) + new string('v', 45);
            options.ResolveUser = () => userName;

            CreateLogger<CategoryA>(options).LogInformation("message", null);

            Assert.AreEqual(userName[..255], SingleRow(environment, options).UserName);
        }

        #endregion

        #region Schema and table names

        [TestMethod]
        public void Log_WithBracketAndQuoteInTableName_UsesExactName()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions($"Log]It'{Guid.NewGuid():N}");

            CreateLogger<CategoryA>(options).LogInformation("message", null);

            Assert.IsTrue(environment.TableExists(options.SchemaName, options.TableName));
            Assert.HasCount(1, environment.ReadRows(options));
        }

        [TestMethod]
        public void Log_WithInjectionInTableName_DoesNotExecuteIt()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            string suffix = Guid.NewGuid().ToString("N");
            string sentinel = $"Sentinel{suffix}";
            environment.CreateSentinelTable(sentinel);
            // Nombre de menos de 128 caracteres para que SQL Server lo acepte como identificador.
            SqlLoggerOptions options =
                environment.CreateOptions($"X{suffix}]; DROP TABLE [dbo].[{sentinel}]; --");

            CreateLogger<CategoryA>(options).LogInformation("message", null);

            Assert.IsTrue(environment.TableExists("dbo", sentinel), "La tabla centinela fue eliminada.");
            Assert.IsTrue(environment.TableExists(options.SchemaName, options.TableName));
            Assert.HasCount(1, environment.ReadRows(options));
        }

        [TestMethod]
        public void Log_WithSimpleNames_CreatesTableAndWrites()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();

            CreateLogger<CategoryA>(options).LogWarning("message", null);

            Assert.IsTrue(environment.TableExists("dbo", options.TableName));
            LogRow row = SingleRow(environment, options);
            Assert.AreEqual("Warning", row.LogLevel);
            Assert.AreEqual(nameof(CategoryA), row.Category);
            Assert.AreEqual("LoggerIntegrationTests", row.ApplicationName);
        }

        #endregion

        #region Validation per destination

        [TestMethod]
        public void CreateLogger_SameCategoryOtherTable_CreatesBothTables()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions first = environment.CreateOptions();
            SqlLoggerOptions second = environment.CreateOptions();

            CreateLogger<CategoryA>(first);
            CreateLogger<CategoryA>(second).LogInformation("message", null);

            Assert.IsTrue(environment.TableExists(first.SchemaName, first.TableName));
            Assert.IsTrue(environment.TableExists(second.SchemaName, second.TableName));
            Assert.HasCount(1, environment.ReadRows(second));
        }

        [TestMethod]
        public void CreateLogger_OtherCategorySameDestination_BothWrite()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();

            CreateLogger<CategoryA>(options).LogInformation("from a", null);
            CreateLogger<CategoryB>(options).LogInformation("from b", null);

            CollectionAssert.AreEqual(
                new[] { nameof(CategoryA), nameof(CategoryB) },
                environment.ReadRows(options).Select(row => row.Category).ToArray());
        }

        [TestMethod]
        public void CreateLogger_SameCategoryAndTableOtherConnectionString_CreatesTable()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            (string databaseName, string connectionString) = environment.ReserveDatabase();
            environment.CreateDatabase(databaseName);
            SqlLoggerOptions first = environment.CreateOptions();
            var second = new SqlLoggerOptions { ConnectionString = connectionString, TableName = first.TableName };

            CreateLogger<CategoryA>(first);
            CreateLogger<CategoryA>(second).LogInformation("message", null);

            Assert.IsTrue(environment.TableExists(second.SchemaName, second.TableName, connectionString));
            Assert.HasCount(1, environment.ReadRows(second));
        }

        [TestMethod]
        public void CreateLogger_AfterFailedValidation_ValidatesAgain()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            (string databaseName, string connectionString) = environment.ReserveDatabase();
            var options = new SqlLoggerOptions { ConnectionString = connectionString };

            CreateLogger<CategoryA>(options);
            environment.CreateDatabase(databaseName);
            CreateLogger<CategoryA>(options).LogInformation("message", null);

            Assert.IsTrue(environment.TableExists(options.SchemaName, options.TableName, connectionString));
            Assert.HasCount(1, environment.ReadRows(options));
        }

        [TestMethod]
        public void CreateLogger_WithoutAutoCreateTable_DoesNotCreateTable()
        {
            using var environment = SqlLoggerIntegrationEnvironment.Create();
            SqlLoggerOptions options = environment.CreateOptions();
            options.AutoCreateTable = false;

            CreateLogger<CategoryA>(options);

            Assert.IsFalse(environment.TableExists(options.SchemaName, options.TableName));
        }

        #endregion

        #region Test environment

        [TestMethod]
        public void Dispose_WhenDroppingTableFails_StillDropsDatabases()
        {
            using var observer = SqlLoggerIntegrationEnvironment.Create();
            var environment = SqlLoggerIntegrationEnvironment.Create();
            (string databaseName, _) = environment.ReserveDatabase();
            environment.CreateDatabase(databaseName);
            // Un identificador de más de 128 caracteres hace fallar el borrado de la tabla.
            environment.Track("dbo", new string('x', 200));

            Assert.Throws<AggregateException>(environment.Dispose);

            Assert.IsFalse(observer.DatabaseExists(databaseName));
        }

        #endregion

        #region Errors

        [TestMethod]
        public void Log_WithUnreachableServer_DoesNotThrow()
        {
            var options = new SqlLoggerOptions { ConnectionString = UnreachableConnectionString };

            ILoggerService<CategoryA> logger = CreateLogger<CategoryA>(options);

            logger.LogInformation("message", null);
        }

        #endregion

        // Un datetime avanza en pasos de 1/300 s: dentro de cada 10 ms solo admite estas tres fracciones.
        private static bool IsDateTimeRounded(DateTime value)
            => value.Ticks % (10 * TimeSpan.TicksPerMillisecond) is 0 or 33_333 or 66_667;

        private static ILoggerService<TCategory> CreateLogger<TCategory>(SqlLoggerOptions options)
            => new SqlLoggerServiceProvider(options).CreateLogger<TCategory>();

        private static LogRow SingleRow(SqlLoggerIntegrationEnvironment environment, SqlLoggerOptions options)
        {
            IReadOnlyList<LogRow> rows = environment.ReadRows(options);
            Assert.HasCount(1, rows);
            return rows[0];
        }

        private sealed class CategoryA;

        private sealed class CategoryB;
    }
}
