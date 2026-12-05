using KUtilitiesCore.Dal;
using Microsoft.Data.SqlClient;
using Moq;
using System.Data;
using System.Data.Common;

namespace KUtilitiesCore.Dal.Tests
{
    /// <summary>
    /// Pruebas de las extensiones asíncronas de <see cref="DaoContextExt"/> (spec
    /// dal-context-extensions) con dobles: el token de cancelación llega a la apertura y a la
    /// ejecución, y el contexto de sesión admite un valor nulo.
    /// </summary>
    [TestClass]
    public class DaoContextExtTests
    {
        private readonly Mock<DbConnection> connection = new();
        private readonly Mock<ISqlExecutorContext> context = new();
        private readonly List<CancellationToken> executionTokens = [];
        private IDaoParameterCollection? sessionParameters;

        [TestInitialize]
        public void Initialize()
        {
            connection.Setup(c => c.State).Returns(ConnectionState.Open);
            connection.Setup(c => c.OpenAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

            context.Setup(c => c.Connection).Returns(connection.Object);
            context.Setup(c => c.CreateParameterCollection())
                .Returns(() => new DaoParameterCollection(() => new SqlParameter()));

            context.Setup(c => c.ScalarAsync<string>(It.IsAny<string>(), It.IsAny<IDaoParameterCollection?>(),
                    It.IsAny<CommandType>(), It.IsAny<ITransaction?>(), It.IsAny<CancellationToken>()))
                .Callback((string _, IDaoParameterCollection? _, CommandType _, ITransaction? _,
                    CancellationToken token) => executionTokens.Add(token))
                .ReturnsAsync("server");
            context.Setup(c => c.ScalarAsync<DateTime>(It.IsAny<string>(), It.IsAny<IDaoParameterCollection?>(),
                    It.IsAny<CommandType>(), It.IsAny<ITransaction?>(), It.IsAny<CancellationToken>()))
                .Callback((string _, IDaoParameterCollection? _, CommandType _, ITransaction? _,
                    CancellationToken token) => executionTokens.Add(token))
                .ReturnsAsync(new DateTime(2026, 1, 15));
            context.Setup(c => c.ExecuteNonQueryAsync(It.IsAny<string>(), It.IsAny<IDaoParameterCollection?>(),
                    It.IsAny<CommandType>(), It.IsAny<ITransaction?>(), It.IsAny<CancellationToken>()))
                .Callback((string _, IDaoParameterCollection? parameters, CommandType _, ITransaction? _,
                    CancellationToken token) =>
                {
                    sessionParameters = parameters;
                    executionTokens.Add(token);
                })
                .ReturnsAsync(-1);
        }

        #region El token de cancelación llega a la ejecución

        [TestMethod]
        public async Task GetPublishedServerNameAsync_Token_ReachesQuery()
        {
            using var source = new CancellationTokenSource();

            string name = await context.Object.GetPublishedServerNameAsync(source.Token);

            Assert.AreEqual("server", name);
            CollectionAssert.AreEqual(new[] { source.Token }, executionTokens);
        }

        [TestMethod]
        public async Task GetServerDateTimeAsync_Token_ReachesQuery()
        {
            using var source = new CancellationTokenSource();

            DateTime date = await context.Object.GetServerDateTimeAsync(source.Token);

            Assert.AreEqual(new DateTime(2026, 1, 15), date);
            CollectionAssert.AreEqual(new[] { source.Token }, executionTokens);
        }

        [TestMethod]
        public async Task SetSessionContextAsync_Token_ReachesCommand()
        {
            using var source = new CancellationTokenSource();

            await context.Object.SetSessionContextAsync(
                new KeyValuePair<string, object>("Usuario", "jPerez"), source.Token);

            CollectionAssert.AreEqual(new[] { source.Token }, executionTokens);
        }

        [TestMethod]
        public async Task Extensions_ClosedConnection_OpenWithSameToken()
        {
            connection.Setup(c => c.State).Returns(ConnectionState.Closed);
            using var source = new CancellationTokenSource();

            await context.Object.GetPublishedServerNameAsync(source.Token);
            await context.Object.GetServerDateTimeAsync(source.Token);
            await context.Object.SetSessionContextAsync(
                new KeyValuePair<string, object>("Usuario", "jPerez"), source.Token);

            connection.Verify(c => c.OpenAsync(source.Token), Times.Exactly(3));
            CollectionAssert.AreEqual(new[] { source.Token, source.Token, source.Token }, executionTokens);
        }

        [TestMethod]
        public async Task Extensions_WithoutToken_ExecuteWithDefaultToken()
        {
            await context.Object.GetPublishedServerNameAsync();
            await context.Object.GetServerDateTimeAsync();
            await context.Object.SetSessionContextAsync(
                new KeyValuePair<string, object>("Usuario", "jPerez"));

            CollectionAssert.AreEqual(
                new[] { CancellationToken.None, CancellationToken.None, CancellationToken.None },
                executionTokens);
        }

        #endregion El token de cancelación llega a la ejecución

        #region Contexto de sesión con valor nulo

        [TestMethod]
        public async Task SetSessionContextAsync_NullValue_SendsDbNull()
        {
            await context.Object.SetSessionContextAsync(
                new KeyValuePair<string, object>("Usuario", null!));

            Assert.IsNotNull(sessionParameters);
            Assert.AreEqual(DBNull.Value, sessionParameters["value"].Value);
        }

        [TestMethod]
        public async Task SetSessionContextAsync_TextValue_SendsKeyAndValue()
        {
            await context.Object.SetSessionContextAsync(
                new KeyValuePair<string, object>("Usuario", "jPerez"));

            Assert.IsNotNull(sessionParameters);
            Assert.AreEqual("Usuario", sessionParameters["key"].Value);
            Assert.AreEqual("jPerez", sessionParameters["value"].Value);
        }

        #endregion Contexto de sesión con valor nulo
    }
}
