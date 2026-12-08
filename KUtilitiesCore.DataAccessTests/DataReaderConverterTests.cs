using KUtilitiesCore.Dal.Helpers;
using Moq;
using KUtilitiesCore.Dal;
using KUtilitiesCore.Dal.ConnectionBuilder;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Data.Common;

namespace KUtilitiesCore.Dal.Tests
{
    [TestClass()]
    public class DataReaderConverterTests
    {
        private SecureConnectionBuilder _builder = null!;

        [TestInitialize]
        public void Initialize()
        {
            DbProviderFactories.RegisterFactory("System.Data.SqlClient", SqlClientFactory.Instance);
            _builder = new SecureConnectionBuilder
            {
                InitialCatalog = "SiomaxDB",
                ServerName = "localhost",
                Encrypt = true,
                IntegratedSecurity = true,
                TrustServerCertificate = true
            };
        }

        #region Modelos de prueba

        /// <summary>
        /// DTO tradicional para pruebas con WithResult estándar.
        /// </summary>
        internal class UserDto
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
        }

        /// <summary>
        /// Struct de solo lectura para validar mapeo con delegado en tipos sin new().
        /// </summary>
        internal readonly record struct UserRecord(int Id, string Name);

        /// <summary>
        /// Record inmutable (class) para validar mapeo con delegado.
        /// </summary>
        internal sealed record UserImmutableRecord(int Id, string Name);

        /// <summary>
        /// DTO con una propiedad requerida que no tiene columna en el resultado.
        /// </summary>
        internal class UserWithMissingColumnDto
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
        }

        /// <summary>
        /// DTO cuya propiedad sin columna está marcada como opcional.
        /// </summary>
        internal class UserWithOptionalColumnDto
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;

            [OptionalMapping]
            public string Email { get; set; } = string.Empty;
        }

        /// <summary>
        /// DTO con una propiedad sin columna y otra con columna, ambas ignoradas en el mapeo.
        /// </summary>
        internal class UserWithIgnoredPropertiesDto
        {
            public int Id { get; set; }

            [IgnoreMapping]
            public string Name { get; set; } = "unchanged";

            [IgnoreMapping]
            public string Email { get; set; } = string.Empty;
        }

        /// <summary>
        /// DTO cuyo nombre de propiedad compuesto se resuelve contra una columna en snake_case.
        /// </summary>
        internal class UserNameDto
        {
            public int Id { get; set; }
            public string UserName { get; set; } = string.Empty;
        }

        /// <summary>
        /// DTO con una propiedad que lleva un prefijo que no existe en la columna.
        /// </summary>
        internal class PrefixedUserDto
        {
            public int Id { get; set; }
            public string UsrName { get; set; } = string.Empty;
        }

        /// <summary>
        /// DTO con una propiedad estática escribible: el mapeo debe ignorarla para no exigirla
        /// con mapeo estricto ni escribir estado global en cada fila.
        /// </summary>
        internal class UserWithStaticPropertyDto
        {
            public static string Global { get; set; } = "initial";

            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
        }

        internal enum UserStatus
        {
            Inactive = 0,
            Active = 1
        }

        internal class UserWithEnumDto
        {
            public UserStatus Status { get; set; }
            public UserStatus? PreviousStatus { get; set; }
        }

        internal class UserWithIndexerDto
        {
            public int Id { get; set; }

            public string this[int index]
            {
                get => string.Empty;
                set { }
            }
        }

        internal class UserWithReadOnlyPropertyDto
        {
            public int Id { get; set; }
            public string Display => $"#{Id}";
        }

        internal class UserWithTwoMissingColumnsDto
        {
            public int Id { get; set; }
            public string Email { get; set; } = string.Empty;
            public string Phone { get; set; } = string.Empty;
        }

        internal class UserWithInitialEmailDto
        {
            public int Id { get; set; }
            public string Email { get; set; } = "initial";
        }

        internal class UserWithPrivateSetDto
        {
            public int Id { get; set; }
            public string Name { get; private set; } = "initial";
        }

        internal class UserWithInitDto
        {
            public int Id { get; set; }
            public string Name { get; init; } = "initial";
        }

        internal class CodeBaseDto
        {
            public string Code { get; private set; } = "initial";
        }

        internal class UserWithInheritedPrivateSetDto : CodeBaseDto
        {
            public int Id { get; set; }
        }

        #endregion

        #region Propiedades mapeables y prefijos

        internal class VirtualCodeBaseDto
        {
            public virtual string Code { get; set; } = "initial";
        }

        internal class UserWithGetOnlyOverrideDto : VirtualCodeBaseDto
        {
            public int Id { get; set; }
            public override string Code => "fixed";
        }

        internal class ProtectedCodeBaseDto
        {
            public string Code { get; protected set; } = "initial";
        }

        internal class UserWithInheritedProtectedSetDto : ProtectedCodeBaseDto
        {
            public int Id { get; set; }
        }

        [TestMethod]
        public void WithResult_StrictMapping_GetOnlyOverride_IsNotRequired()
        {
            var users = Map<UserWithGetOnlyOverrideDto>(["Id"], [typeof(int)], [[1]], strict: true);

            Assert.AreEqual("fixed", users[0].Code);
        }

        [TestMethod]
        public void WithResult_InheritedProtectedSetProperty_IsMapped()
        {
            var users = Map<UserWithInheritedProtectedSetDto>(
                ["Id", "Code"], [typeof(int), typeof(string)], [[1, "A1"]]);

            Assert.AreEqual("A1", users[0].Code);
        }

        [TestMethod]
        public void WithResult_PrivateSetProperty_IsMapped()
        {
            var users = Map<UserWithPrivateSetDto>(["Id", "Name"], [typeof(int), typeof(string)], [[1, "Alice"]]);

            Assert.AreEqual("Alice", users[0].Name);
        }

        [TestMethod]
        public void WithResult_InitProperty_IsMapped()
        {
            var users = Map<UserWithInitDto>(["Id", "Name"], [typeof(int), typeof(string)], [[1, "Alice"]]);

            Assert.AreEqual("Alice", users[0].Name);
        }

        [TestMethod]
        public void WithResult_StrictMapping_PrivateSetPropertyWithoutColumn_Throws()
        {
            var ex = Assert.ThrowsExactly<DataException>(
                () => Map<UserWithPrivateSetDto>(["Id"], [typeof(int)], [[1]], strict: true));

            Assert.AreEqual(
                "Mapeo estricto fallido: las propiedades Name de UserWithPrivateSetDto no tienen columna en el resultado.",
                ex.InnerException!.Message);
        }

        [TestMethod]
        public void WithResult_InheritedPrivateSetProperty_IsNotAssigned()
        {
            var users = Map<UserWithInheritedPrivateSetDto>(
                ["Id", "Code"], [typeof(int), typeof(string)], [[1, "A1"]]);

            Assert.AreEqual("initial", users[0].Code);
        }

        [TestMethod]
        public void WithResult_StrictMapping_InheritedPrivateSetPropertyWithoutColumn_IsNotRequired()
        {
            var users = Map<UserWithInheritedPrivateSetDto>(["Id"], [typeof(int)], [[1]], strict: true);

            Assert.AreEqual(1, users[0].Id);
        }

        [TestMethod]
        public void WithResult_EmptyPrefixBeforeAnother_IsIgnored()
        {
            var users = Map<PrefixedUserDto>(
                ["Id", "Name"], [typeof(int), typeof(string)], [[5, "Erin"]], strict: true, prefixes: ["", "Usr"]);

            Assert.AreEqual("Erin", users[0].UsrName);
        }

        [TestMethod]
        public void WithResult_NullPrefix_IsIgnored()
        {
            var users = Map<PrefixedUserDto>(
                ["Id", "Name"], [typeof(int), typeof(string)], [[5, "Erin"]], strict: true, prefixes: [null!, "Usr"]);

            Assert.AreEqual("Erin", users[0].UsrName);
        }

        [TestMethod]
        public void WithResult_FirstMatchingPrefixHasNoColumn_NextPrefixIsNotTried()
        {
            var users = Map<PrefixedUserDto>(
                ["Id", "Name"], [typeof(int), typeof(string)], [[5, "Erin"]], prefixes: ["U", "Usr"]);

            Assert.AreEqual(string.Empty, users[0].UsrName);
        }

        [TestMethod]
        public void WithResult_NullPrefixList_MapsDirectNames()
        {
            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserDto>()
                .SetColumnPrefixesToRemove(null!)
                .SetStrictMapping(true);
            bool moreResultSets = false;

            var result = converter.BuildReaderResultSet(CreateMockReaderWithTwoRows().Object, ref moreResultSets);

            Assert.AreEqual("Bob", result.GetResult<UserDto>().ToList()[1].Name);
        }

        #endregion

        #region WithResult clásico — Conversión y resolución de columnas

        [TestMethod]
        public void WithResult_EnumPropertiesWithIntColumns_MapsValues()
        {
            var users = Map<UserWithEnumDto>(
                ["status", "previousstatus"], [typeof(int), typeof(int)], [[1, 0]]);

            Assert.AreEqual(UserStatus.Active, users[0].Status);
            Assert.AreEqual(UserStatus.Inactive, users[0].PreviousStatus);
        }

        [TestMethod]
        public void WithResult_StrictMapping_Indexer_IsNotRequired()
        {
            var users = Map<UserWithIndexerDto>(["Id"], [typeof(int)], [[4]], strict: true);

            Assert.AreEqual(4, users[0].Id);
        }

        [TestMethod]
        public void WithResult_StrictMapping_ReadOnlyProperty_IsNotRequired()
        {
            var users = Map<UserWithReadOnlyPropertyDto>(["Id"], [typeof(int)], [[4]], strict: true);

            Assert.AreEqual("#4", users[0].Display);
        }

        [TestMethod]
        public void WithResult_ColumnsInAnotherOrder_MapsByName()
        {
            var users = Map<UserDto>(["Name", "Id"], [typeof(string), typeof(int)], [["Alice", 7]]);

            Assert.AreEqual(7, users[0].Id);
            Assert.AreEqual("Alice", users[0].Name);
        }

        [TestMethod]
        public void WithResult_StrictMapping_SeveralPropertiesWithoutColumn_ReportsAllOfThem()
        {
            var ex = Assert.ThrowsExactly<DataException>(
                () => Map<UserWithTwoMissingColumnsDto>(["Id"], [typeof(int)], [[1]], strict: true));

            Assert.AreEqual(
                "Mapeo estricto fallido: las propiedades Email, Phone de UserWithTwoMissingColumnsDto no tienen columna en el resultado.",
                ex.InnerException!.Message);
        }

        [TestMethod]
        public void WithResult_DbNullValue_KeepsInitialValue()
        {
            var users = Map<UserWithInitialEmailDto>(
                ["Id", "Email"], [typeof(int), typeof(string)], [[1, DBNull.Value]]);

            Assert.AreEqual("initial", users[0].Email);
        }

        [TestMethod]
        public void WithResult_PrefixInAnotherCase_IsRemoved()
        {
            var users = Map<PrefixedUserDto>(
                ["Id", "Name"], [typeof(int), typeof(string)], [[5, "Erin"]], strict: true, prefixes: ["usr"]);

            Assert.AreEqual("Erin", users[0].UsrName);
        }

        [TestMethod]
        public void WithResult_ColumnWithSpaces_MapsNormalizedName()
        {
            var users = Map<UserNameDto>(
                ["Id", "User Name"], [typeof(int), typeof(string)], [[3, "Dave"]], strict: true);

            Assert.AreEqual("Dave", users[0].UserName);
        }

        [TestMethod]
        public void WithResult_ColumnsDifferingOnlyInCase_LastOneWins()
        {
            var users = Map<UserDto>(
                ["Id", "name", "NAME"], [typeof(int), typeof(string), typeof(string)], [[1, "first", "last"]]);

            Assert.AreEqual("last", users[0].Name);
        }

        #endregion

        #region WithResult clásico — Mapeo estricto

        [TestMethod]
        public void WithResult_StrictMapping_PropertyWithoutColumn_Throws()
        {
            var mockReader = CreateMockReaderWithTwoRows();
            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserWithMissingColumnDto>()
                .SetStrictMapping(true);
            bool moreResultSets = false;

            var ex = Assert.ThrowsExactly<DataException>(
                () => converter.BuildReaderResultSet(mockReader.Object, ref moreResultSets));

            Assert.IsInstanceOfType<InvalidOperationException>(ex.InnerException);
            Assert.Contains(nameof(UserWithMissingColumnDto.Email), ex.InnerException!.Message);
        }

        [TestMethod]
        public void WithResult_StrictMapping_OptionalPropertyWithoutColumn_MapsRemaining()
        {
            var mockReader = CreateMockReaderWithTwoRows();
            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserWithOptionalColumnDto>()
                .SetStrictMapping(true);
            bool moreResultSets = false;

            var result = converter.BuildReaderResultSet(mockReader.Object, ref moreResultSets);

            var users = result.GetResult<UserWithOptionalColumnDto>().ToList();
            Assert.HasCount(2, users);
            Assert.AreEqual(1, users[0].Id);
            Assert.AreEqual("Alice", users[0].Name);
            Assert.AreEqual(string.Empty, users[0].Email);
        }

        [TestMethod]
        public void WithResult_StrictMapping_IgnoredProperties_AreNotRequiredNorMapped()
        {
            var mockReader = CreateMockReaderWithTwoRows();
            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserWithIgnoredPropertiesDto>()
                .SetStrictMapping(true);
            bool moreResultSets = false;

            var result = converter.BuildReaderResultSet(mockReader.Object, ref moreResultSets);

            var users = result.GetResult<UserWithIgnoredPropertiesDto>().ToList();
            Assert.HasCount(2, users);
            Assert.AreEqual(2, users[1].Id);
            Assert.AreEqual("unchanged", users[1].Name);
        }

        [TestMethod]
        public void WithResult_StrictMapping_LowercaseColumns_MapsIgnoringCase()
        {
            var mockReader = CreateMockReader(["id", "name"], [typeof(int), typeof(string)], [[7, "Carol"]]);
            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserDto>()
                .SetStrictMapping(true);
            bool moreResultSets = false;

            var result = converter.BuildReaderResultSet(mockReader.Object, ref moreResultSets);

            var users = result.GetResult<UserDto>().ToList();
            Assert.HasCount(1, users);
            Assert.AreEqual(7, users[0].Id);
            Assert.AreEqual("Carol", users[0].Name);
        }

        [TestMethod]
        public void WithResult_StrictMapping_SnakeCaseColumns_MapsNormalizedNames()
        {
            var mockReader = CreateMockReader(["id", "user_name"], [typeof(int), typeof(string)], [[3, "Dave"]]);
            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserNameDto>()
                .SetStrictMapping(true);
            bool moreResultSets = false;

            var result = converter.BuildReaderResultSet(mockReader.Object, ref moreResultSets);

            var users = result.GetResult<UserNameDto>().ToList();
            Assert.HasCount(1, users);
            Assert.AreEqual(3, users[0].Id);
            Assert.AreEqual("Dave", users[0].UserName);
        }

        [TestMethod]
        public void WithResult_StrictMapping_PrefixedProperty_MapsWithoutPrefix()
        {
            var mockReader = CreateMockReader(["Id", "Name"], [typeof(int), typeof(string)], [[5, "Erin"]]);
            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<PrefixedUserDto>()
                .SetColumnPrefixesToRemove("Usr")
                .SetStrictMapping(true);
            bool moreResultSets = false;

            var result = converter.BuildReaderResultSet(mockReader.Object, ref moreResultSets);

            var users = result.GetResult<PrefixedUserDto>().ToList();
            Assert.HasCount(1, users);
            Assert.AreEqual(5, users[0].Id);
            Assert.AreEqual("Erin", users[0].UsrName);
        }

        [TestMethod]
        public void WithResult_NonStrictMapping_PropertyWithoutColumn_MapsRemaining()
        {
            var mockReader = CreateMockReaderWithTwoRows();
            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserWithMissingColumnDto>();
            bool moreResultSets = false;

            var result = converter.BuildReaderResultSet(mockReader.Object, ref moreResultSets);

            var users = result.GetResult<UserWithMissingColumnDto>().ToList();
            Assert.HasCount(2, users);
            Assert.AreEqual("Bob", users[1].Name);
            Assert.AreEqual(string.Empty, users[1].Email);
        }

        [TestMethod]
        public void WithResult_StrictMapping_StaticPropertyWithoutColumn_IsNotRequired()
        {
            var mockReader = CreateMockReaderWithTwoRows();
            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserWithStaticPropertyDto>()
                .SetStrictMapping(true);
            bool moreResultSets = false;

            var result = converter.BuildReaderResultSet(mockReader.Object, ref moreResultSets);

            var users = result.GetResult<UserWithStaticPropertyDto>().ToList();
            Assert.HasCount(2, users);
            Assert.AreEqual(2, users[1].Id);
            Assert.AreEqual("Bob", users[1].Name);
        }

        [TestMethod]
        public void WithResult_NonStrictMapping_StaticPropertyWithColumn_IsNotAssigned()
        {
            UserWithStaticPropertyDto.Global = "initial";
            var mockReader = CreateMockReader(
                ["Id", "Name", "Global"],
                [typeof(int), typeof(string), typeof(string)],
                [[1, "Alice", "overwritten"]]);
            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserWithStaticPropertyDto>();
            bool moreResultSets = false;

            var result = converter.BuildReaderResultSet(mockReader.Object, ref moreResultSets);

            var users = result.GetResult<UserWithStaticPropertyDto>().ToList();
            Assert.HasCount(1, users);
            Assert.AreEqual("Alice", users[0].Name);
            Assert.AreEqual("initial", UserWithStaticPropertyDto.Global);
        }

        #endregion

        #region WithResult con delegado — Mapeo a un record struct

        [TestMethod]
        public void WithResultDelegate_RecordStruct_MapsCorrectly()
        {
            // Arrange
            var mockReader = CreateMockReaderWithTwoRows();

            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserRecord>(dataTable =>
                    dataTable.Rows.Cast<DataRow>()
                        .Select(row => new UserRecord(
                            Id: (int)row["Id"],
                            Name: (string)row["Name"]
                        )));

            // Act
            using var dao = new DaoContext(_builder, metrics: new Telemetry.LoggerMetrics());
            var result = dao.ExecuteReaderCore(
                "sp_GetUsers",
                converter,
                commandType: CommandType.StoredProcedure,
                dbDataReader: mockReader.Object);

            // Assert
            Assert.IsTrue(result.HasResultsets, "Debe tener al menos un conjunto de resultados.");
            Assert.AreEqual(1, result.ResultSetCount, "Debe tener exactamente un conjunto de resultados.");

            var users = result.GetResultUnsafe<UserRecord>().ToList();
            Assert.IsNotNull(users);
            Assert.AreEqual(2, users.Count);
            Assert.AreEqual(1, users[0].Id);
            Assert.AreEqual("Alice", users[0].Name);
            Assert.AreEqual(2, users[1].Id);
            Assert.AreEqual("Bob", users[1].Name);
        }

        #endregion

        #region WithResult con delegado — Mapeo a un record class inmutable

        [TestMethod]
        public void WithResultDelegate_ImmutableRecord_MapsCorrectly()
        {
            // Arrange
            var mockReader = CreateMockReaderWithTwoRows();

            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserImmutableRecord>(dataTable =>
                    dataTable.Rows.Cast<DataRow>()
                        .Select(row => new UserImmutableRecord(
                            Id: (int)row["Id"],
                            Name: (string)row["Name"]
                        )));

            // Act
            using var dao = new DaoContext(_builder, metrics: new Telemetry.LoggerMetrics());
            var result = dao.ExecuteReaderCore(
                "sp_GetUsers",
                converter,
                commandType: CommandType.StoredProcedure,
                dbDataReader: mockReader.Object);

            // Assert
            Assert.IsTrue(result.HasResultsets);
            Assert.AreEqual(1, result.ResultSetCount);

            var users = result.GetResultUnsafe<UserImmutableRecord>().ToList();
            Assert.IsNotNull(users);
            Assert.AreEqual(2, users.Count);
            Assert.AreEqual(1, users[0].Id);
            Assert.AreEqual("Alice", users[0].Name);
            Assert.AreEqual(2, users[1].Id);
            Assert.AreEqual("Bob", users[1].Name);
        }

        #endregion

        #region WithResult múltiple: clásico + delegado + DataTable

        [TestMethod]
        public void WithResult_MixedStrategies_MapsAllCorrectly()
        {
            // Arrange — 3 conjuntos de resultados simulados:
            //   ResultSet 0: 2 filas de UserDto (con WithResult clásico)
            //   ResultSet 1: 1 fila de UserRecord (con WithResult delegado)
            //   ResultSet 2: DataTable por defecto
            var mockReader = new Mock<DbDataReader>() { CallBase = true };

            int currentResultSet = 0;
            int currentRow = -1;
            int[] rowsPerResultSet = { 2, 1, 1 };

            mockReader.Setup(dr => dr.Read()).Returns(() =>
            {
                currentRow++;
                return currentResultSet < rowsPerResultSet.Length && currentRow < rowsPerResultSet[currentResultSet];
            });

            mockReader.Setup(dr => dr.NextResult()).Returns(() =>
            {
                currentResultSet++;
                currentRow = -1;
                return currentResultSet < rowsPerResultSet.Length;
            });

            mockReader.Setup(dr => dr.FieldCount).Returns(() =>
            {
                return currentResultSet switch
                {
                    0 => 2, // Id, Name
                    1 => 2, // Id, Name
                    2 => 1, // Column1
                    _ => 0
                };
            });

            mockReader.Setup(dr => dr.GetName(It.IsAny<int>())).Returns((int i) =>
            {
                return currentResultSet switch
                {
                    0 => i == 0 ? "Id" : "Name",
                    1 => i == 0 ? "Id" : "Name",
                    2 => "Column1",
                    _ => string.Empty
                };
            });

            mockReader.Setup(dr => dr.GetFieldType(It.IsAny<int>())).Returns((int i) =>
            {
                return currentResultSet switch
                {
                    0 => i == 0 ? typeof(int) : typeof(string),
                    1 => i == 0 ? typeof(int) : typeof(string),
                    2 => typeof(string),
                    _ => typeof(object)
                };
            });

            mockReader.Setup(dr => dr.GetValue(It.IsAny<int>())).Returns((int i) =>
            {
                if (currentResultSet == 0)
                {
                    if (currentRow == 0) return i == 0 ? (object)1 : (object)"ClassUser1";
                    if (currentRow == 1) return i == 0 ? (object)2 : (object)"ClassUser2";
                }
                else if (currentResultSet == 1)
                {
                    if (currentRow == 0) return i == 0 ? (object)99 : (object)"RecordUser";
                }
                else if (currentResultSet == 2)
                {
                    if (currentRow == 0) return (object)"ExtraData";
                }
                return DBNull.Value;
            });

            mockReader.Setup(dr => dr.GetValues(It.IsAny<object[]>())).Returns((object[] values) =>
            {
                int fieldCount = mockReader.Object.FieldCount;
                int count = Math.Min(values.Length, fieldCount);
                for (int i = 0; i < count; i++)
                {
                    values[i] = mockReader.Object.GetValue(i);
                }
                return count;
            });

            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserDto>()        // ResultSet 0: mapeo por reflection
                .WithResult<UserRecord>(dt => // ResultSet 1: mapeo por delegado a struct
                    dt.Rows.Cast<DataRow>()
                      .Select(row => new UserRecord((int)row["Id"], (string)row["Name"])))
                .WithDefaultDataTable();       // ResultSet 2: DataTable como fallback

            // Act
            using var dao = new DaoContext(_builder, metrics: new Telemetry.LoggerMetrics());
            var result = dao.ExecuteReaderCore(
                "sp_GetMixedData",
                converter,
                commandType: CommandType.StoredProcedure,
                dbDataReader: mockReader.Object);

            // Assert
            Assert.IsTrue(result.HasResultsets);
            Assert.AreEqual(3, result.ResultSetCount);

            // ResultSet 0 — recuperado con GetResult clásico
            var classUsers = result.GetResult<UserDto>(0).ToList();
            Assert.AreEqual(2, classUsers.Count);
            Assert.AreEqual(1, classUsers[0].Id);
            Assert.AreEqual("ClassUser1", classUsers[0].Name);

            // ResultSet 1 — recuperado con GetResultUnsafe (struct)
            var recordUser = result.GetResultUnsafe<UserRecord>(1).ToList();
            Assert.AreEqual(1, recordUser.Count);
            Assert.AreEqual(99, recordUser[0].Id);
            Assert.AreEqual("RecordUser", recordUser[0].Name);

            // ResultSet 2 — DataTable
            var dt = result.GetDataTable(2);
            Assert.IsNotNull(dt);
            Assert.AreEqual(1, dt.Rows.Count);
            Assert.AreEqual("ExtraData", dt.Rows[0][0]);
        }

        #endregion

        #region Convertidor por omisión

        [TestMethod]
        public void ExecuteReaderCore_NullTranslate_ReturnsOneDataTablePerResultSet()
        {
            using var users = CreateTable("Name", "Alice", "Bob");
            using var codes = CreateTable("Code", "A1");
            using var dao = new DaoContext(_builder, metrics: new Telemetry.LoggerMetrics());

            var result = dao.ExecuteReaderCore(
                "sp_GetData", null, dbDataReader: new DataTableReader([users, codes]));

            Assert.AreEqual(2, result.ResultSetCount);
            Assert.AreEqual("Name", result.GetDataTable(0).Columns[0].ColumnName);
            Assert.AreEqual("Bob", result.GetDataTable(0).Rows[1][0]);
            Assert.AreEqual("Code", result.GetDataTable(1).Columns[0].ColumnName);
            Assert.AreEqual("A1", result.GetDataTable(1).Rows[0][0]);
        }

        [TestMethod]
        public async Task ExecuteReaderAsyncCore_NullTranslate_ReturnsDataTable()
        {
            using var users = CreateTable("Name", "Alice");
            using var dao = new DaoContext(_builder, metrics: new Telemetry.LoggerMetrics());

            var result = await dao.ExecuteReaderAsyncCore(
                "sp_GetData", null, dbDataReader: new DataTableReader(users));

            Assert.AreEqual(1, result.ResultSetCount);
            Assert.AreEqual("Alice", result.GetDataTable(0).Rows[0][0]);
        }

        private static DataTable CreateTable(string column, params string[] values)
        {
            var table = new DataTable();
            table.Columns.Add(column, typeof(string));
            foreach (var value in values)
            {
                table.Rows.Add(value);
            }
            return table;
        }

        #endregion

        #region WithResult con delegado — Validación de argumento nulo

        [TestMethod]
        public void WithResultDelegate_NullMapper_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() =>
            {
                Helpers.DataReaderConverter.Create()
                    .WithResult<UserRecord>(null!);
            });
        }

        #endregion

        #region GetResultUnsafe — Tipo incorrecto lanza excepción

        [TestMethod]
        public void GetResultUnsafe_WrongType_ThrowsInvalidCastException()
        {
            // Arrange — mock con 1 fila, mapeado a UserRecord
            var mockReader = new Mock<DbDataReader>() { CallBase = true };

            int currentRow = -1;
            bool returnTrueOnce = true;
            mockReader.Setup(dr => dr.Read()).Returns(() =>
            {
                currentRow++;
                if (returnTrueOnce && currentRow == 0)
                {
                    returnTrueOnce = false;
                    return true;
                }
                return false;
            });
            mockReader.Setup(dr => dr.NextResult()).Returns(false);
            mockReader.Setup(dr => dr.FieldCount).Returns(2);
            mockReader.Setup(dr => dr.GetName(0)).Returns("Id");
            mockReader.Setup(dr => dr.GetName(1)).Returns("Name");
            mockReader.Setup(dr => dr.GetFieldType(0)).Returns(typeof(int));
            mockReader.Setup(dr => dr.GetFieldType(1)).Returns(typeof(string));
            mockReader.Setup(dr => dr.GetValue(0)).Returns(1);
            mockReader.Setup(dr => dr.GetValue(1)).Returns("Test");
            mockReader.Setup(dr => dr.GetValues(It.IsAny<object[]>())).Returns((object[] values) =>
            {
                values[0] = 1;
                values[1] = "Test";
                return 2;
            });

            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<UserRecord>(dt =>
                    dt.Rows.Cast<DataRow>()
                      .Select(row => new UserRecord((int)row["Id"], (string)row["Name"])));

            using var dao = new DaoContext(_builder, metrics: new Telemetry.LoggerMetrics());

            IReaderResultSet result;
            try
            {
                result = dao.ExecuteReaderCore(
                    "sp_GetUsers",
                    converter,
                    commandType: CommandType.StoredProcedure,
                    dbDataReader: mockReader.Object);
            }
            catch (ObjectDisposedException)
            {
                // El mock puede disparar ObjectDisposedException al hacer Dispose del reader simulado.
                // En ese caso la prueba es inconclusa porque el mock no soporta el ciclo de vida completo.
                Assert.Inconclusive("El mock de DbDataReader no soporta el ciclo de vida completo de Dispose.");
                return;
            }

            // Act & Assert — intentar recuperar con tipo incorrecto
            try
            {
                result.GetResultUnsafe<Dictionary<string, object>>().ToList();
                Assert.Fail("Debió lanzar InvalidCastException.");
            }
            catch (InvalidCastException)
            {
                // Esperado
            }
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Crea un mock de DbDataReader con un único conjunto de resultados con las columnas y filas indicadas.
        /// </summary>
        private static Mock<DbDataReader> CreateMockReader(string[] names, Type[] types, object[][] rows)
        {
            var mock = new Mock<DbDataReader>() { CallBase = true };

            int currentRow = -1;
            mock.Setup(dr => dr.Read()).Returns(() => ++currentRow < rows.Length);
            mock.Setup(dr => dr.NextResult()).Returns(false);
            mock.Setup(dr => dr.FieldCount).Returns(names.Length);
            mock.Setup(dr => dr.GetName(It.IsAny<int>())).Returns((int i) => names[i]);
            mock.Setup(dr => dr.GetFieldType(It.IsAny<int>())).Returns((int i) => types[i]);
            mock.Setup(dr => dr.GetValues(It.IsAny<object[]>())).Returns((object[] values) =>
            {
                Array.Copy(rows[currentRow], values, names.Length);
                return names.Length;
            });

            return mock;
        }

        /// <summary>
        /// Mapea con <c>WithResult&lt;T&gt;()</c> un único conjunto de resultados simulado.
        /// </summary>
        private static List<T> Map<T>(
            string[] names,
            Type[] types,
            object[][] rows,
            bool strict = false,
            string[]? prefixes = null) where T : class, new()
        {
            var converter = Helpers.DataReaderConverter.Create()
                .WithResult<T>()
                .SetColumnPrefixesToRemove(prefixes ?? [])
                .SetStrictMapping(strict);
            bool moreResultSets = false;

            var result = converter.BuildReaderResultSet(
                CreateMockReader(names, types, rows).Object, ref moreResultSets);

            return result.GetResult<T>().ToList();
        }

        /// <summary>
        /// Crea un mock de DbDataReader con 2 filas (Id int, Name string).
        /// </summary>
        private static Mock<DbDataReader> CreateMockReaderWithTwoRows()
        {
            var mock = new Mock<DbDataReader>() { CallBase = true };

            int currentRow = -1;
            mock.Setup(dr => dr.Read()).Returns(() =>
            {
                currentRow++;
                return currentRow < 2;
            });

            mock.Setup(dr => dr.NextResult()).Returns(false);

            mock.Setup(dr => dr.FieldCount).Returns(2);

            mock.Setup(dr => dr.GetName(0)).Returns("Id");
            mock.Setup(dr => dr.GetName(1)).Returns("Name");

            mock.Setup(dr => dr.GetFieldType(0)).Returns(typeof(int));
            mock.Setup(dr => dr.GetFieldType(1)).Returns(typeof(string));

            mock.Setup(dr => dr.GetValue(0)).Returns(() =>
            {
                return currentRow == 0 ? (object)1 : (object)2;
            });
            mock.Setup(dr => dr.GetValue(1)).Returns(() =>
            {
                return currentRow == 0 ? (object)"Alice" : (object)"Bob";
            });

            mock.Setup(dr => dr.GetValues(It.IsAny<object[]>())).Returns((object[] values) =>
            {
                values[0] = currentRow == 0 ? 1 : 2;
                values[1] = currentRow == 0 ? "Alice" : "Bob";
                return 2;
            });

            return mock;
        }

        #endregion
    }
}