using KUtilitiesCore.Dal;
using KUtilitiesCore.Dal.UOW;
using KUtilitiesCore.DataAccess.UOW.Interfaces;
using Microsoft.Data.SqlClient;
using Moq;
using System.Data;

namespace KUtilitiesCore.Dal.Tests
{
    /// <summary>
    /// Pruebas del contrato de <see cref="DaoParameterCollection"/> (spec dal-parameters): tamaño de
    /// las cadenas sin tamaño explícito, envío de <c>null</c> como <c>NULL</c> y lectura de valores
    /// <c>NULL</c>. Usan <see cref="SqlParameter"/> real, sin servidor.
    /// </summary>
    [TestClass]
    public class DaoParameterCollectionTests
    {
        private sealed class Person
        {
            public string? LastName { get; set; }
        }

        private static DaoParameterCollection CreateCollection() => new(() => new SqlParameter());

        #region Cadenas de entrada sin tamaño explícito

        [TestMethod]
        public void Add_ShortStringWithoutSize_DeclaresSize4000()
        {
            var parameters = CreateCollection();

            parameters.Add<string>("name", "abc");

            Assert.AreEqual(DbType.String, parameters["name"].DbType);
            Assert.AreEqual(4000, parameters["name"].Size);
            Assert.AreEqual("abc", parameters["name"].Value);
        }

        [TestMethod]
        public void Add_StringAtBoundaryWithoutSize_DeclaresSize4000()
        {
            var parameters = CreateCollection();

            parameters.Add<string>("text", new string('a', 4000));

            Assert.AreEqual(4000, parameters["text"].Size);
        }

        [TestMethod]
        [DataRow(4001)]
        [DataRow(10000)]
        public void Add_LongStringWithoutSize_DeclaresMaxSizeAndKeepsValue(int length)
        {
            var parameters = CreateCollection();
            string text = new('a', length);

            parameters.Add<string>("text", text);

            Assert.AreEqual(-1, parameters["text"].Size);
            Assert.AreEqual(text, parameters["text"].Value);
        }

        [TestMethod]
        public void Add_LongCharArrayWithoutSize_DeclaresMaxSize()
        {
            var parameters = CreateCollection();

            parameters.Add("text", new string('a', 4001).ToCharArray(), DbType.String, 0, 0, 0);

            Assert.AreEqual(-1, parameters["text"].Size);
        }

        [TestMethod]
        public void Add_ExplicitZeroSize_IsTreatedAsNotSpecified()
        {
            var parameters = CreateCollection();

            parameters.Add("p", new string('a', 600), DbType.String, 0, 0, 0);

            Assert.AreEqual(4000, parameters["p"].Size);
        }

        #endregion Cadenas de entrada sin tamaño explícito

        #region Cadenas de salida sin tamaño explícito

        [TestMethod]
        public void Add_OutputStringWithoutSize_DeclaresMaxSize()
        {
            var parameters = CreateCollection();

            parameters.Add<string>("result", ParameterDirection.Output);

            Assert.AreEqual(-1, parameters["result"].Size);
        }

        [TestMethod]
        public void Add_InputOutputStringWithoutSize_DeclaresMaxSize()
        {
            var parameters = CreateCollection();

            parameters.Add<string>("data", "abc", ParameterDirection.InputOutput);

            Assert.AreEqual(-1, parameters["data"].Size);
        }

        #endregion Cadenas de salida sin tamaño explícito

        #region Tamaño explícito respetado

        [TestMethod]
        public void Add_ExplicitStringSize_IsPreserved()
        {
            var parameters = CreateCollection();

            parameters.Add("code", "ABC", 10, 0, 0);
            parameters.Add("otherCode", "ABC", DbType.String, 10, 0, 0);

            Assert.AreEqual(10, parameters["code"].Size);
            Assert.AreEqual(10, parameters["otherCode"].Size);
        }

        [TestMethod]
        public void Add_ExplicitMaxSize_IsPreserved()
        {
            var parameters = CreateCollection();

            parameters.Add("code", "ABC", -1, 0, 0);

            Assert.AreEqual(-1, parameters["code"].Size);
        }

        [TestMethod]
        public void Add_NonStringTypes_DoNotApplyStringSizeRule()
        {
            var parameters = CreateCollection();

            parameters.Add<int>("id", 5);
            parameters.Add<DateTime>("date", new DateTime(2026, 1, 15));

            Assert.AreEqual(0, parameters["id"].Size);
            Assert.AreEqual(0, parameters["date"].Size);
        }

        #endregion Tamaño explícito respetado

        #region Un valor nulo de entrada se envía como NULL

        [TestMethod]
        public void Add_NullTypedString_SendsDbNull()
        {
            var parameters = CreateCollection();

            parameters.Add<string>("comment", (string)null!);

            Assert.AreEqual(DBNull.Value, parameters["comment"].Value);
            Assert.AreEqual(DbType.String, parameters["comment"].DbType);
            Assert.AreEqual(4000, parameters["comment"].Size);
        }

        [TestMethod]
        public void Add_NullNullableValueType_SendsDbNull()
        {
            var parameters = CreateCollection();

            parameters.Add<int?>("parentId", (int?)null);

            Assert.AreEqual(DBNull.Value, parameters["parentId"].Value);
            Assert.AreEqual(DbType.Int32, parameters["parentId"].DbType);
        }

        [TestMethod]
        public void Add_NullWithExplicitDbType_SendsDbNull()
        {
            var parameters = CreateCollection();

            parameters.Add("date", null!, DbType.DateTime2, 0, 0, 0);

            Assert.AreEqual(DBNull.Value, parameters["date"].Value);
            Assert.AreEqual(DbType.DateTime2, parameters["date"].DbType);
        }

        [TestMethod]
        public void Add_NullObjectProperty_SendsDbNull()
        {
            var parameters = CreateCollection();
            var person = new Person();

            parameters.Add(person, p => p.LastName);

            Assert.AreEqual(DBNull.Value, parameters[nameof(Person.LastName)].Value);
        }

        [TestMethod]
        public void Add_InputWithoutInitialValue_SendsDbNull()
        {
            var parameters = CreateCollection();

            parameters.Add<int>("id");
            parameters.Add("otherId", DbType.Int32);

            Assert.AreEqual(DBNull.Value, parameters["id"].Value);
            Assert.AreEqual(DBNull.Value, parameters["otherId"].Value);
        }

        [TestMethod]
        public void Add_NullInputOutput_SendsDbNullWithMaxSize()
        {
            var parameters = CreateCollection();

            parameters.Add<string>("data", (string)null!, ParameterDirection.InputOutput);

            Assert.AreEqual(DBNull.Value, parameters["data"].Value);
            Assert.AreEqual(-1, parameters["data"].Size);
        }

        [TestMethod]
        public void Add_OutputWithoutValue_LeavesValueNull()
        {
            var parameters = CreateCollection();

            parameters.Add<int>("total", ParameterDirection.Output);

            Assert.IsNull(parameters["total"].Value);
        }

        #endregion Un valor nulo de entrada se envía como NULL

        #region Valor nulo sin tipo conocido

        [TestMethod]
        public void Add_NullObject_SendsDbNull()
        {
            var parameters = CreateCollection();

            parameters.Add<object>("value", (object)null!);

            Assert.AreEqual(DBNull.Value, parameters["value"].Value);
            Assert.AreEqual(new SqlParameter().DbType, parameters["value"].DbType);
        }

        [TestMethod]
        public void Add_NullObjectWithExplicitSize_SendsDbNullAndKeepsSize()
        {
            var parameters = CreateCollection();

            parameters.Add<object>("value", null!, 10, 0, 0);

            Assert.AreEqual(DBNull.Value, parameters["value"].Value);
            Assert.AreEqual(10, parameters["value"].Size);
        }

        [TestMethod]
        public void Add_ObjectWithValue_InfersDbTypeFromRuntimeType()
        {
            var parameters = CreateCollection();

            parameters.Add<object>("value", 42);

            Assert.AreEqual(DbType.Int32, parameters["value"].DbType);
            Assert.AreEqual(42, parameters["value"].Value);
        }

        [TestMethod]
        public void Add_UnsupportedObjectValue_ThrowsNotSupportedException()
        {
            var parameters = CreateCollection();

            var exception = Assert.ThrowsExactly<NotSupportedException>(
                () => parameters.Add<object>("value", new Uri("http://x")));

            Assert.AreEqual("Tipo 'Uri' no soportado.", exception.Message);
        }

        [TestMethod]
        public void MapParameters_SpecificationWithNullValue_SendsDbNull()
        {
            var context = new Mock<IDaoContext>();
            context.Setup(c => c.CreateParameterCollection()).Returns(CreateCollection);
            var uowContext = new Mock<IDaoUowContext>();
            uowContext.Setup(u => u.Context).Returns(context.Object);
            var repository = new ParameterMappingRepository(uowContext.Object);

            var parameters = repository.Map(new Dictionary<string, object> { ["name"] = null! });

            Assert.AreEqual(DBNull.Value, parameters["name"].Value);
        }

        #endregion Valor nulo sin tipo conocido

        #region Lectura de un valor NULL

        [TestMethod]
        public void GetParamValue_DbNull_ReturnsNullForNullableTypes()
        {
            var parameters = CreateOutputParameter(DBNull.Value);

            Assert.IsNull(parameters.GetParamValue<string>("result"));
            Assert.IsNull(parameters.GetParamValue<int?>("result"));
        }

        [TestMethod]
        public void GetParamValue_DbNull_ReturnsDefaultForValueType()
        {
            var parameters = CreateOutputParameter(DBNull.Value);

            Assert.AreEqual(0, parameters.GetParamValue<int>("result"));
        }

        [TestMethod]
        public void GetParamValue_PresentValue_ReturnsValue()
        {
            var parameters = CreateOutputParameter(7);

            Assert.AreEqual(7, parameters.GetParamValue<int>("result"));
        }

        [TestMethod]
        public void GetParamValue_UnknownParameter_ReturnsNull()
        {
            var parameters = CreateCollection();

            Assert.IsNull(parameters.GetParamValue<string>("missing"));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        public void GetParamValue_EmptyName_ThrowsArgumentNullException(string? name)
        {
            var parameters = CreateCollection();

            Assert.ThrowsExactly<ArgumentNullException>(() => parameters.GetParamValue<string>(name!));
        }

        private static DaoParameterCollection CreateOutputParameter(object value)
        {
            var parameters = CreateCollection();
            parameters.Add("result", DbType.Int32, ParameterDirection.Output);
            parameters["result"].Value = value;
            return parameters;
        }

        #endregion Lectura de un valor NULL

        private sealed class ParameterMappingRepository(IDaoUowContext context) : DaoRepositoryReadOnly<Person>(context)
        {
            public IDaoParameterCollection Map(IDictionary<string, object> specParameters)
                => MapParameters(specParameters);

            public override int Count(ISpecification<Person> spec) => throw new NotSupportedException();

            public override Task<int> CountAsync(ISpecification<Person> spec) => throw new NotSupportedException();

            public override IEnumerable<Person> GetEntities(ISpecification<Person> spec)
                => throw new NotSupportedException();

            public override Task<IEnumerable<Person>> GetEntitiesAsync(ISpecification<Person> spec)
                => throw new NotSupportedException();

            public override Person GetFirstOrDefault(ISpecification<Person> spec)
                => throw new NotSupportedException();

            public override Task<Person> GetFirstOrDefaultAsync(ISpecification<Person> spec)
                => throw new NotSupportedException();
        }
    }
}
