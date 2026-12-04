using KUtilitiesCore.Dal;
using KUtilitiesCore.Dal.BulkInsert;
using System.Data;

namespace KUtilitiesCore.Dal.Tests
{
    /// <summary>
    /// Pruebas de integración opcionales de la carga masiva contra un SQL Server real (spec
    /// dal-transactions): ciclo de la transacción local y propiedad de la transacción externa.
    /// Requieren la variable <c>KUTILS_IT_SQL_CONNECTION</c>; sin ella quedan no concluyentes.
    /// </summary>
    [TestClass]
    public class BulkOperationsServiceIntegrationTests
    {
        private sealed record BulkRow(int Id, string? Name);

        private static readonly BulkRow[] ValidRows = [new(1, "uno"), new(2, "dos"), new(3, "tres")];

        // La última fila viola NOT NULL; con BatchSize = 1 las anteriores ya se enviaron al servidor.
        private static readonly BulkRow[] RowsFailingMidLoad = [new(1, "uno"), new(2, "dos"), new(3, null)];

        #region Sin transacción externa

        [TestMethod]
        public void BulkInsert_WithoutExternalTransaction_PersistsRows()
        {
            using var environment = SqlIntegrationEnvironment.Create();

            using (var context = environment.CreateContext())
            {
                CreateService(environment).BulkInsert(ValidRows, context);
            }

            Assert.AreEqual(ValidRows.Length, environment.CountRows());
        }

        [TestMethod]
        public void BulkCopy_DataTableWithoutExternalTransaction_PersistsRows()
        {
            using var environment = SqlIntegrationEnvironment.Create();
            using var table = CreateTable(ValidRows);

            using (var context = environment.CreateContext())
            {
                CreateService(environment).BulkCopy(table, context);
            }

            Assert.AreEqual(ValidRows.Length, environment.CountRows());
        }

        [TestMethod]
        public void BulkInsert_SuccessfulLoadWithoutExternalTransaction_LeavesConnectionFree()
        {
            using var environment = SqlIntegrationEnvironment.Create();

            using (var context = environment.CreateContext())
            {
                CreateService(environment).BulkInsert(ValidRows, context);

                InsertWithoutTransaction(environment, context);
            }

            Assert.AreEqual(ValidRows.Length + 1, environment.CountRows());
        }

        [TestMethod]
        public void BulkInsert_FailedLoadWithoutExternalTransaction_LeavesConnectionFree()
        {
            using var environment = SqlIntegrationEnvironment.Create();

            using (var context = environment.CreateContext())
            {
                var service = CreateService(environment, batchSize: 1);
                AssertNameColumnRejected(() => service.BulkInsert(RowsFailingMidLoad, context));

                InsertWithoutTransaction(environment, context);
            }

            Assert.AreEqual(1, environment.CountRows(),
                "Solo debe persistir la fila insertada en autocommit después de la carga fallida.");
        }

        [TestMethod]
        public void BulkInsert_DatabaseWithoutSnapshotIsolation_PersistsRows()
        {
            using var environment = SqlIntegrationEnvironment.Create();

            using (var context = environment.CreateContext())
            {
                int snapshotState = context.Scalar<int>(
                    "SELECT CAST(snapshot_isolation_state AS int) FROM sys.databases WHERE name = DB_NAME();");
                if (snapshotState != 0)
                {
                    Assert.Inconclusive(
                        "Prueba de integración omitida: la base de pruebas tiene activo el aislamiento snapshot.");
                }

                CreateService(environment).BulkInsert(ValidRows, context);
            }

            Assert.AreEqual(ValidRows.Length, environment.CountRows());
        }

        [TestMethod]
        public void BulkInsert_FailureMidLoadWithoutExternalTransaction_RollsBackEveryBatch()
        {
            using var environment = SqlIntegrationEnvironment.Create();

            using (var context = environment.CreateContext())
            {
                var service = CreateService(environment, batchSize: 1);

                AssertNameColumnRejected(() => service.BulkInsert(RowsFailingMidLoad, context));
            }

            Assert.AreEqual(0, environment.CountRows());
        }

        [TestMethod]
        public void BulkInsert_EmptyCollectionWithoutExternalTransaction_LeavesNoPendingTransaction()
        {
            using var environment = SqlIntegrationEnvironment.Create();

            using (var context = environment.CreateContext())
            {
                CreateService(environment).BulkInsert(Array.Empty<BulkRow>(), context);

                InsertWithoutTransaction(environment, context);
            }

            Assert.AreEqual(1, environment.CountRows());
        }

        [TestMethod]
        public void BulkCopy_EmptyDataTableWithoutExternalTransaction_LeavesNoPendingTransaction()
        {
            using var environment = SqlIntegrationEnvironment.Create();
            using var table = CreateTable([]);

            using (var context = environment.CreateContext())
            {
                CreateService(environment).BulkCopy(table, context);

                InsertWithoutTransaction(environment, context);
            }

            Assert.AreEqual(1, environment.CountRows());
        }

        #endregion Sin transacción externa

        #region Con transacción externa

        [TestMethod]
        public void BulkInsert_ExternalTransactionRolledBack_PersistsNothing()
        {
            using var environment = SqlIntegrationEnvironment.Create();

            using (var context = environment.CreateContext())
            {
                using var transaction = context.BeginTransaction(IsolationLevel.ReadCommitted);
                CreateService(environment).BulkInsert(ValidRows, context, transaction);

                AssertTransactionAlive(transaction);
                transaction.Rollback();
            }

            Assert.AreEqual(0, environment.CountRows());
        }

        [TestMethod]
        public void BulkInsert_ExternalTransactionCommitted_PersistsRows()
        {
            using var environment = SqlIntegrationEnvironment.Create();

            using (var context = environment.CreateContext())
            {
                using var transaction = context.BeginTransaction(IsolationLevel.ReadCommitted);
                CreateService(environment).BulkInsert(ValidRows, context, transaction);

                AssertTransactionAlive(transaction);
                transaction.Commit();
            }

            Assert.AreEqual(ValidRows.Length, environment.CountRows());
        }

        [TestMethod]
        public void BulkInsert_FailureWithExternalTransaction_LeavesTransactionToCaller()
        {
            using var environment = SqlIntegrationEnvironment.Create();

            using (var context = environment.CreateContext())
            {
                using var transaction = context.BeginTransaction(IsolationLevel.ReadCommitted);
                var service = CreateService(environment, batchSize: 1);

                AssertNameColumnRejected(() => service.BulkInsert(RowsFailingMidLoad, context, transaction));

                AssertTransactionAlive(transaction);
                Assert.AreEqual(2,
                    context.Scalar<int>($"SELECT COUNT(*) FROM {environment.TableName};", transaction: transaction),
                    "Los lotes anteriores al fallo deben seguir pendientes en la transacción del llamador.");
                transaction.Rollback();
            }

            Assert.AreEqual(0, environment.CountRows());
        }

        #endregion Con transacción externa

        private static BulkOperationsService CreateService(SqlIntegrationEnvironment environment, int batchSize = 1000)
            => new(new BulkOperationsConfig(environment.TableName) { BatchSize = batchSize });

        private static DataTable CreateTable(IEnumerable<BulkRow> rows)
        {
            var table = new DataTable();
            table.Columns.Add(nameof(BulkRow.Id), typeof(int));
            table.Columns.Add(nameof(BulkRow.Name), typeof(string));
            foreach (BulkRow row in rows)
            {
                table.Rows.Add(row.Id, row.Name);
            }

            return table;
        }

        private static void InsertWithoutTransaction(SqlIntegrationEnvironment environment, DaoContext context)
            => context.ExecuteNonQuery($"INSERT INTO {environment.TableName} (Id, Name) VALUES (100, N'posterior');");

        // SqlBulkCopy rechaza el valor nulo con InvalidOperationException; debe llegar sin envolver.
        private static void AssertNameColumnRejected(Action load)
        {
            var exception = Assert.ThrowsExactly<InvalidOperationException>(load);
            Assert.Contains(nameof(BulkRow.Name), exception.Message);
        }

        private static void AssertTransactionAlive(ITransaction transaction)
            => Assert.IsNotNull(((TransactionBase)transaction).GetTransactionObject(),
                "El servicio no debe confirmar, revertir ni liberar la transacción externa.");
    }
}
