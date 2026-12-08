using KUtilitiesCore.Dal.Exceptions;
using KUtilitiesCore.Dal.Helpers;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Moq;
using System.Data;

namespace KUtilitiesCore.Dal.Tests
{
    /// <summary>
    /// Pruebas unitarias de la cancelación de los métodos asíncronos de <see cref="DaoContext"/>
    /// (specs dal-async-cancellation y dal-context-extensions) con un proveedor simulado.
    /// </summary>
    [TestClass]
    public sealed class DaoContextCancellationTests : IDisposable
    {
        private const string Sql = "SELECT 1";
        private const string CanceledMessage = "Se canceló la ejecución del comando de base de datos.";

        private readonly CancellationFakeProviderFactory factory = new();

        public void Dispose() => factory.Dispose();

        [TestMethod]
        public async Task ScalarAsync_FakeProvider_ExecutesWithoutNetwork()
        {
            factory.WaitsForCancellation = false;
            using var context = factory.CreateContext();

            await Assert.ThrowsExactlyAsync<DataAccessException>(() => context.ScalarAsync<int>(Sql));
        }

        #region Cancelación durante la ejecución termina cancelada

        [TestMethod]
        public async Task ExecuteNonQueryAsync_CanceledDuringExecution_EndsCanceled()
            => await AssertCanceledDuringExecutionAsync(
                (context, token) => context.ExecuteNonQueryAsync(Sql, cancellationToken: token));

        [TestMethod]
        public async Task ScalarAsync_CanceledDuringExecution_EndsCanceled()
            => await AssertCanceledDuringExecutionAsync(
                (context, token) => context.ScalarAsync<int>(Sql, cancellationToken: token));

        [TestMethod]
        public async Task ExecuteReaderAsync_CanceledDuringExecution_EndsCanceled()
            => await AssertCanceledDuringExecutionAsync(
                (context, token) => context.ExecuteReaderAsync(
                    Sql, DataReaderConverter.GetDefault(), cancellationToken: token));

        [TestMethod]
        public async Task FillDataSetAsync_CanceledDuringExecution_EndsCanceledWithoutTables()
        {
            using var dataSet = new DataSet();

            await AssertCanceledDuringExecutionAsync(
                (context, token) => context.FillDataSetAsync(Sql, dataSet, "T", cancellationToken: token));

            Assert.IsEmpty(dataSet.Tables);
        }

        [TestMethod]
        public async Task ScalarAsync_OtherProviderExceptionWithCanceledToken_EndsCanceled()
        {
            // El token se cancela después de enviar el comando y antes de que falle.
            using var source = new CancellationTokenSource();
            factory.WaitsForCancellation = false;
            factory.BeforeThrow = source.Cancel;
            using var context = factory.CreateContext();

            Task<int> task = context.ScalarAsync<int>(Sql, cancellationToken: source.Token);

            await AssertCanceledAsync(task, source.Token);
        }

        #endregion Cancelación durante la ejecución termina cancelada

        #region Excepción de cancelación según el proveedor

        [TestMethod]
        public void SqlExceptionFactory_CreateCancellation_HasSingleErrorWithoutNumber()
        {
            SqlException exception = SqlExceptionFactory.CreateCancellation();

            Assert.HasCount(1, exception.Errors);
            Assert.AreEqual(0, exception.Errors[0].Number);
            Assert.AreEqual(11, exception.Errors[0].Class);
        }

        [TestMethod]
        [DataRow(nameof(DaoContext.ExecuteNonQueryAsync))]
        [DataRow(nameof(DaoContext.ScalarAsync))]
        [DataRow(nameof(DaoContext.ExecuteReaderAsync))]
        [DataRow(nameof(DaoContext.FillDataSetAsync))]
        public async Task AsyncMethod_SqlExceptionWithoutServerError_EndsCanceled(string method)
        {
            factory.Error = SqlExceptionFactory.CreateCancellation();

            await AssertCanceledDuringExecutionAsync(
                (context, token) => ExecuteAsync(method, context, token));
        }

        [TestMethod]
        [DataRow(nameof(DaoContext.ExecuteNonQueryAsync))]
        [DataRow(nameof(DaoContext.ScalarAsync))]
        [DataRow(nameof(DaoContext.ExecuteReaderAsync))]
        [DataRow(nameof(DaoContext.FillDataSetAsync))]
        public async Task AsyncMethod_ProviderOperationCanceled_PropagatesItAndLogsDebug(string method)
        {
            var providerException = new OperationCanceledException("Cancelado por el proveedor.");
            factory.Error = providerException;
            var logger = CreateLogger();
            using var context = factory.CreateContext(logger.Object);
            using var source = new CancellationTokenSource();

            Task task = ExecuteAsync(method, context, source.Token);
            await CancelDuringExecutionAsync(task, source);
            var exception = await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => task);

            Assert.IsTrue(task.IsCanceled);
            Assert.AreSame(providerException, exception);
            VerifyLog(logger, LogLevel.Debug, Times.Once(), "cancelada", method, Sql);
            VerifyLog(logger, LogLevel.Error, Times.Never());
        }

        [TestMethod]
        [DataRow(nameof(DaoContext.ExecuteNonQueryAsync))]
        [DataRow(nameof(DaoContext.ScalarAsync))]
        [DataRow(nameof(DaoContext.ExecuteReaderAsync))]
        [DataRow(nameof(DaoContext.FillDataSetAsync))]
        public async Task AsyncMethod_ProviderOperationCanceledWithoutTokenCancellation_IsNotLogged(string method)
        {
            var providerException = new OperationCanceledException("Cancelado por el proveedor.");
            factory.Error = providerException;
            factory.WaitsForCancellation = false;
            var logger = CreateLogger();
            using var context = factory.CreateContext(logger.Object);

            var exception = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
                () => ExecuteAsync(method, context, CancellationToken.None));

            Assert.AreSame(providerException, exception);
            VerifyLog(logger, LogLevel.Debug, Times.Never(), "cancelada");
        }

        [TestMethod]
        [DataRow(nameof(DaoContext.ExecuteNonQueryAsync))]
        [DataRow(nameof(DaoContext.ScalarAsync))]
        [DataRow(nameof(DaoContext.ExecuteReaderAsync))]
        [DataRow(nameof(DaoContext.FillDataSetAsync))]
        public async Task AsyncMethod_AlreadyCanceledToken_LogsDebugWithoutError(string method)
        {
            var logger = CreateLogger();
            using var context = factory.CreateContext(logger.Object);
            using var source = new CancellationTokenSource();
            await source.CancelAsync();

            await Assert.ThrowsAsync<OperationCanceledException>(
                () => ExecuteAsync(method, context, source.Token));

            VerifyLog(logger, LogLevel.Debug, Times.Once(), "cancelada", method, Sql);
            VerifyLog(logger, LogLevel.Error, Times.Never());
        }

        private static async Task ExecuteAsync(string method, DaoContext context, CancellationToken token)
        {
            using var dataSet = new DataSet();
            Task task = method switch
            {
                nameof(DaoContext.ExecuteNonQueryAsync) => context.ExecuteNonQueryAsync(Sql, cancellationToken: token),
                nameof(DaoContext.ScalarAsync) => context.ScalarAsync<int>(Sql, cancellationToken: token),
                nameof(DaoContext.ExecuteReaderAsync) => context.ExecuteReaderAsync(Sql, null, cancellationToken: token),
                nameof(DaoContext.FillDataSetAsync) => context.FillDataSetAsync(Sql, dataSet, "T", cancellationToken: token),
                _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Método sin cubrir.")
            };
            await task;
        }

        #endregion Excepción de cancelación según el proveedor

        #region Un error del servidor no se oculta como cancelación

        [TestMethod]
        public async Task ExecuteNonQueryAsync_ProviderErrorWithoutToken_ThrowsDataAccessException()
        {
            factory.WaitsForCancellation = false;
            using var context = factory.CreateContext();

            var exception = await Assert.ThrowsExactlyAsync<DataAccessException>(
                () => context.ExecuteNonQueryAsync(Sql));

            Assert.AreSame(factory.Error, exception.InnerException);
        }

        [TestMethod]
        public async Task ScalarAsync_ProviderErrorWithUncanceledToken_ThrowsDataAccessException()
        {
            factory.WaitsForCancellation = false;
            using var source = new CancellationTokenSource();
            using var context = factory.CreateContext();

            var exception = await Assert.ThrowsExactlyAsync<DataAccessException>(
                () => context.ScalarAsync<int>(Sql, cancellationToken: source.Token));

            Assert.AreSame(factory.Error, exception.InnerException);
        }

        [TestMethod]
        public async Task ExecuteNonQueryAsync_NumberedSqlExceptionWithCanceledToken_ThrowsDataAccessException()
        {
            // Una conexión rechazada da una SqlException real, con número distinto de 0 y severidad
            // mayor que 11, sin necesidad de un SQL Server: así la CI comprueba el criterio.
            SqlException numberedError = await CaptureRefusedConnectionErrorAsync();
            using var source = new CancellationTokenSource();
            factory.Error = numberedError;
            factory.WaitsForCancellation = false;
            factory.BeforeThrow = source.Cancel;
            using var context = factory.CreateContext();

            var exception = await Assert.ThrowsExactlyAsync<DataAccessException>(
                () => context.ExecuteNonQueryAsync(Sql, cancellationToken: source.Token));

            Assert.IsTrue(source.IsCancellationRequested);
            Assert.AreSame(numberedError, exception.InnerException);
        }

        #endregion Un error del servidor no se oculta como cancelación

        #region Token ya cancelado al empezar

        [TestMethod]
        public async Task AsyncMethods_AlreadyCanceledToken_EndCanceled()
        {
            using var source = new CancellationTokenSource();
            await source.CancelAsync();
            using var context = factory.CreateContext();
            using var dataSet = new DataSet();

            await Assert.ThrowsAsync<OperationCanceledException>(
                () => context.ExecuteNonQueryAsync(Sql, cancellationToken: source.Token));
            await Assert.ThrowsAsync<OperationCanceledException>(
                () => context.ScalarAsync<int>(Sql, cancellationToken: source.Token));
            await Assert.ThrowsAsync<OperationCanceledException>(
                () => context.ExecuteReaderAsync(Sql, DataReaderConverter.GetDefault(), cancellationToken: source.Token));
            await Assert.ThrowsAsync<OperationCanceledException>(
                () => context.FillDataSetAsync(Sql, dataSet, "T", cancellationToken: source.Token));
        }

        #endregion Token ya cancelado al empezar

        #region La cancelación no se registra como error

        [TestMethod]
        public async Task ExecuteNonQueryAsync_CanceledDuringExecution_LogsDebugWithoutError()
            => await AssertLogsCancellationAsync(
                (context, token) => context.ExecuteNonQueryAsync(Sql, cancellationToken: token));

        [TestMethod]
        public async Task ScalarAsync_CanceledDuringExecution_LogsDebugWithoutError()
            => await AssertLogsCancellationAsync(
                (context, token) => context.ScalarAsync<int>(Sql, cancellationToken: token));

        [TestMethod]
        public async Task ExecuteReaderAsync_CanceledDuringExecution_LogsDebugWithoutError()
            => await AssertLogsCancellationAsync(
                (context, token) => context.ExecuteReaderAsync(
                    Sql, DataReaderConverter.GetDefault(), cancellationToken: token));

        [TestMethod]
        public async Task FillDataSetAsync_CanceledDuringExecution_LogsDebugWithoutError()
        {
            using var dataSet = new DataSet();

            await AssertLogsCancellationAsync(
                (context, token) => context.FillDataSetAsync(Sql, dataSet, "T", cancellationToken: token));
        }

        [TestMethod]
        public async Task ScalarAsync_ProviderError_LogsError()
        {
            factory.WaitsForCancellation = false;
            var logger = CreateLogger();
            using var context = factory.CreateContext(logger.Object);

            await Assert.ThrowsExactlyAsync<DataAccessException>(() => context.ScalarAsync<int>(Sql));

            VerifyLog(logger, LogLevel.Error, Times.Once(), Sql);
        }

        #endregion La cancelación no se registra como error

        #region Extensiones sobre el contexto (dal-context-extensions)

        [TestMethod]
        public async Task GetPublishedServerNameAsync_CanceledDuringExecution_EndsCanceled()
            => await AssertCanceledDuringExecutionAsync(
                (context, token) => context.GetPublishedServerNameAsync(token));

        [TestMethod]
        public async Task GetServerDateTimeAsync_CanceledDuringExecution_EndsCanceled()
            => await AssertCanceledDuringExecutionAsync(
                (context, token) => context.GetServerDateTimeAsync(token));

        [TestMethod]
        public async Task SetSessionContextAsync_CanceledDuringExecution_EndsCanceled()
            => await AssertCanceledDuringExecutionAsync(
                (context, token) => context.SetSessionContextAsync(
                    new KeyValuePair<string, object>("Usuario", "jPerez"), token));

        #endregion Extensiones sobre el contexto (dal-context-extensions)

        private static async Task<SqlException> CaptureRefusedConnectionErrorAsync()
        {
            // El puerto 1 del bucle local no tiene ningún servicio a la escucha.
            await using var connection = new SqlConnection(
                "Server=tcp:127.0.0.1,1;Integrated Security=true;Connect Timeout=2;ConnectRetryCount=0;Pooling=false");
            var exception = await Assert.ThrowsExactlyAsync<SqlException>(() => connection.OpenAsync());

            Assert.IsTrue(exception.Errors.Cast<SqlError>().Any(error => error.Number != 0 && error.Class >= 11));
            return exception;
        }

        private async Task AssertLogsCancellationAsync(Func<DaoContext, CancellationToken, Task> operation)
        {
            var logger = CreateLogger();
            using var context = factory.CreateContext(logger.Object);
            using var source = new CancellationTokenSource();

            Task task = operation(context, source.Token);
            await CancelDuringExecutionAsync(task, source);
            await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => task);

            VerifyLog(logger, LogLevel.Debug, Times.Once(), "cancelada", Sql);
            VerifyLog(logger, LogLevel.Error, Times.Never());
        }

        private static Mock<ILogger<DaoContext>> CreateLogger()
        {
            var logger = new Mock<ILogger<DaoContext>>();
            logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
            return logger;
        }

        private static void VerifyLog(
            Mock<ILogger<DaoContext>> logger, LogLevel level, Times times, params string[] fragments)
            => logger.Verify(l => l.Log(
                level,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) => ContainsAll(state, fragments)),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()), times);

        private static bool ContainsAll(object? state, string[] fragments)
        {
            string message = state?.ToString() ?? string.Empty;
            return Array.TrueForAll(fragments, message.Contains);
        }

        private async Task AssertCanceledDuringExecutionAsync(
            Func<DaoContext, CancellationToken, Task> operation)
        {
            using var context = factory.CreateContext();
            using var source = new CancellationTokenSource();

            Task task = operation(context, source.Token);
            await CancelDuringExecutionAsync(task, source);

            await AssertCanceledAsync(task, source.Token);
        }

        // Cancela cuando el comando ya se está ejecutando, sin depender de temporizadores.
        private async Task CancelDuringExecutionAsync(Task task, CancellationTokenSource source)
        {
            await Task.WhenAny(factory.ExecutionStarted.Task, task);
            await source.CancelAsync();
        }

        private async Task AssertCanceledAsync(Task task, CancellationToken token)
        {
            // DataAccessException no deriva de OperationCanceledException: si la envolviera, falla.
            var exception = await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => task);

            Assert.IsTrue(task.IsCanceled);
            Assert.AreEqual(CanceledMessage, exception.Message);
            Assert.AreEqual(token, exception.CancellationToken);
            Assert.AreSame(factory.Error, exception.InnerException);
        }
    }
}
