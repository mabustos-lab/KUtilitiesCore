using KUtilitiesCore.Dal;

namespace KUtilitiesCore.Dal.Tests
{
    /// <summary>
    /// Pruebas de integración opcionales de los parámetros y de la cancelación contra un SQL Server
    /// real (specs dal-parameters y dal-context-extensions). Requieren la variable
    /// <c>KUTILS_IT_SQL_CONNECTION</c>; sin ella quedan no concluyentes.
    /// </summary>
    [TestClass]
    public class DaoParameterIntegrationTests
    {
        // Tabla temporal de la sesión: desaparece al liberar el contexto (sin pool).
        private const string CreateTableSql = "CREATE TABLE #ParamIt (Texto nvarchar(max) NULL);";
        private const string InsertSql = "INSERT INTO #ParamIt (Texto) VALUES (@Texto);";

        [TestMethod]
        public void ExecuteNonQuery_LongStringWithoutSize_PersistsAllCharacters()
        {
            using var environment = SqlIntegrationEnvironment.Create();
            using var context = environment.CreateContext();
            context.ExecuteNonQuery(CreateTableSql);
            string text = new('a', 10_000);
            var parameters = context.CreateParameterCollection();
            parameters.Add<string>("Texto", text);

            context.ExecuteNonQuery(InsertSql, parameters);

            Assert.AreEqual(text, context.Scalar<string>("SELECT Texto FROM #ParamIt;"));
        }

        [TestMethod]
        public void ExecuteNonQuery_NullString_PersistsNull()
        {
            using var environment = SqlIntegrationEnvironment.Create();
            using var context = environment.CreateContext();
            context.ExecuteNonQuery(CreateTableSql);
            var parameters = context.CreateParameterCollection();
            parameters.Add<string>("Texto", (string)null!);

            context.ExecuteNonQuery(InsertSql, parameters);

            Assert.AreEqual(1, context.Scalar<int>("SELECT COUNT(*) FROM #ParamIt WHERE Texto IS NULL;"));
        }

        [TestMethod]
        public async Task GetServerDateTimeAsync_CanceledToken_EndsCanceled()
        {
            using var environment = SqlIntegrationEnvironment.Create();
            using var context = environment.CreateContext();
            _ = context.Connection;
            using var source = new CancellationTokenSource();
            await source.CancelAsync();

            // DataAccessException no deriva de OperationCanceledException: si la envolviera, falla.
            await Assert.ThrowsAsync<OperationCanceledException>(
                () => context.GetServerDateTimeAsync(source.Token));
        }
    }
}
