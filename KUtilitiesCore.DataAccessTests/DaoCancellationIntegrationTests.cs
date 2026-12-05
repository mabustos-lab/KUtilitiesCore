using KUtilitiesCore.Dal.Exceptions;
using KUtilitiesCore.Dal.Helpers;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Diagnostics;

namespace KUtilitiesCore.Dal.Tests
{
    /// <summary>
    /// Pruebas de integración opcionales de la cancelación durante la ejecución contra un SQL Server
    /// real (spec dal-async-cancellation). Requieren la variable <c>KUTILS_IT_SQL_CONNECTION</c>;
    /// sin ella quedan no concluyentes.
    /// </summary>
    [TestClass]
    public class DaoCancellationIntegrationTests
    {
        private const string WaitSql = "WAITFOR DELAY '00:00:30'";
        private const string ThrowSql = "THROW 50000, N'Fallo controlado.', 1";
        private static readonly TimeSpan CancelDelay = TimeSpan.FromMilliseconds(200);

        public TestContext TestContext { get; set; } = null!;

        [TestMethod]
        public async Task SqlCommand_CanceledDuringExecution_ReportsNoServerError()
        {
            using var environment = SqlIntegrationEnvironment.Create();
            using var context = environment.CreateContext();
            _ = context.Connection;
            using var command = context.CreateCommand(WaitSql);
            using var source = new CancellationTokenSource(CancelDelay);

            var exception = await Assert.ThrowsExactlyAsync<SqlException>(
                () => command.ExecuteNonQueryAsync(source.Token));

            foreach (SqlError error in exception.Errors)
            {
                TestContext.WriteLine($"Number={error.Number} Class={error.Class} Message={error.Message}");
            }

            Assert.IsFalse(exception.Errors.Cast<SqlError>().Any(error => error.Number != 0 && error.Class >= 11));
        }

        [TestMethod]
        public async Task ExecuteNonQueryAsync_CanceledDuringExecution_EndsCanceled()
            => await AssertCanceledAsync(
                (context, token) => context.ExecuteNonQueryAsync(WaitSql, cancellationToken: token));

        [TestMethod]
        public async Task ScalarAsync_CanceledDuringExecution_EndsCanceled()
            => await AssertCanceledAsync(
                (context, token) => context.ScalarAsync<int>($"{WaitSql}; SELECT 1", cancellationToken: token));

        [TestMethod]
        public async Task ExecuteReaderAsync_CanceledBeforeFirstResult_EndsCanceled()
            => await AssertCanceledAsync(
                (context, token) => context.ExecuteReaderAsync(
                    $"{WaitSql}; SELECT 1", DataReaderConverter.GetDefault(), cancellationToken: token));

        [TestMethod]
        public async Task FillDataSetAsync_CanceledDuringExecution_EndsCanceledWithoutTables()
        {
            using var dataSet = new DataSet();

            await AssertCanceledAsync(
                (context, token) => context.FillDataSetAsync(
                    $"{WaitSql}; SELECT 1 AS Uno", dataSet, "T", cancellationToken: token));

            Assert.IsEmpty(dataSet.Tables);
        }

        [TestMethod]
        public async Task ExecuteNonQueryAsync_ServerErrorWithCanceledToken_ThrowsDataAccessException()
        {
            using var environment = SqlIntegrationEnvironment.Create();
            using var context = environment.CreateContext();
            _ = context.Connection;
            var serverError = Assert.ThrowsExactly<DataAccessException>(
                () => context.ExecuteNonQuery(ThrowSql)).InnerException as SqlException;
            Assert.IsNotNull(serverError);
            // La excepción real se relanza desde el proveedor simulado con el token ya cancelado,
            // sin depender de una carrera entre el error y la cancelación.
            using var source = new CancellationTokenSource();
            using var factory = new CancellationFakeProviderFactory
            {
                Error = serverError,
                WaitsForCancellation = false,
                BeforeThrow = source.Cancel,
            };
            using var fakeContext = factory.CreateContext();

            var exception = await Assert.ThrowsExactlyAsync<DataAccessException>(
                () => fakeContext.ExecuteNonQueryAsync(ThrowSql, cancellationToken: source.Token));

            Assert.IsTrue(source.IsCancellationRequested);
            Assert.AreSame(serverError, exception.InnerException);
        }

        [TestMethod]
        public async Task ExecuteNonQueryAsync_ServerErrorWithoutCancellation_ThrowsDataAccessException()
        {
            using var environment = SqlIntegrationEnvironment.Create();
            using var context = environment.CreateContext();
            _ = context.Connection;
            using var source = new CancellationTokenSource();

            var exception = await Assert.ThrowsExactlyAsync<DataAccessException>(
                () => context.ExecuteNonQueryAsync(ThrowSql, cancellationToken: source.Token));

            Assert.AreEqual("Error al ejecutar comando no query asíncrono", exception.Message);
            Assert.IsInstanceOfType<SqlException>(exception.InnerException);
        }

        [TestMethod]
        public async Task ExecuteNonQueryAsync_CanceledInTransaction_LeavesTransactionToCaller()
        {
            using var environment = SqlIntegrationEnvironment.Create();
            using var context = environment.CreateContext();
            _ = context.Connection;
            context.ExecuteNonQuery("CREATE TABLE #CancelIt (Id int NOT NULL);");

            using (var transaction = context.BeginTransaction(IsolationLevel.ReadCommitted))
            {
                context.ExecuteNonQuery("INSERT INTO #CancelIt (Id) VALUES (1);", transaction: transaction);
                using var source = new CancellationTokenSource(CancelDelay);

                await Assert.ThrowsExactlyAsync<OperationCanceledException>(
                    () => context.ExecuteNonQueryAsync(WaitSql, transaction: transaction,
                        cancellationToken: source.Token));

                // La transacción sigue abierta: el contexto no la confirmó, revirtió ni liberó.
                Assert.AreEqual(1, context.Scalar<int>("SELECT @@TRANCOUNT;", transaction: transaction));
                Assert.AreEqual(1, context.Scalar<int>("SELECT COUNT(*) FROM #CancelIt;", transaction: transaction));
            }

            Assert.AreEqual(0, context.Scalar<int>("SELECT COUNT(*) FROM #CancelIt;"));
        }

        [TestMethod]
        public async Task ScalarAsync_AfterCancellation_ContextRemainsUsable()
        {
            using var environment = SqlIntegrationEnvironment.Create();
            using var context = environment.CreateContext();
            _ = context.Connection;
            using var source = new CancellationTokenSource(CancelDelay);
            await Assert.ThrowsExactlyAsync<OperationCanceledException>(
                () => context.ExecuteNonQueryAsync(WaitSql, cancellationToken: source.Token));

            Assert.AreEqual(1, await context.ScalarAsync<int>("SELECT 1"));
        }

        private static async Task AssertCanceledAsync(Func<DaoContext, CancellationToken, Task> operation)
        {
            using var environment = SqlIntegrationEnvironment.Create();
            using var context = environment.CreateContext();
            _ = context.Connection;
            using var source = new CancellationTokenSource(CancelDelay);
            var stopwatch = Stopwatch.StartNew();

            Task task = operation(context, source.Token);
            var exception = await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => task);

            Assert.IsTrue(task.IsCanceled);
            Assert.AreEqual(source.Token, exception.CancellationToken);
            Assert.IsInstanceOfType<SqlException>(exception.InnerException);
            Assert.IsLessThan(TimeSpan.FromSeconds(10), stopwatch.Elapsed);
        }
    }
}
