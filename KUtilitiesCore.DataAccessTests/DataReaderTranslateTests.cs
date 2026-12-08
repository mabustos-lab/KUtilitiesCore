using KUtilitiesCore.Dal.Helpers;
using System.Data;

namespace KUtilitiesCore.Dal.Tests
{
    /// <summary>
    /// Pruebas de <see cref="DataReaderExtensions.Translate{T}(IDataReader, TranslateOptions)"/>:
    /// la ruta de mapeo de <c>IDataReader</c> que comparte la resolución de columnas con
    /// <c>DataReaderConverter.WithResult&lt;T&gt;()</c>. Usan un <see cref="DataTableReader"/> real
    /// para no depender de un mock del reader.
    /// </summary>
    [TestClass]
    public class DataReaderTranslateTests
    {
        #region Modelos de prueba

        internal class UserDto
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
        }

        internal class UserWithMissingColumnDto
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
            public string Email { get; set; } = "initial";
        }

        internal class UserWithTwoMissingColumnsDto
        {
            public int Id { get; set; }
            public string Email { get; set; } = string.Empty;
            public string Phone { get; set; } = string.Empty;
        }

        internal class UserWithOptionalColumnDto
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;

            [OptionalMapping]
            public string Email { get; set; } = "initial";
        }

        internal class UserWithIgnoredPropertiesDto
        {
            public int Id { get; set; }

            [IgnoreMapping]
            public string Name { get; set; } = "unchanged";

            [IgnoreMapping]
            public string Email { get; set; } = string.Empty;
        }

        internal class UserNameDto
        {
            public int Id { get; set; }
            public string UserName { get; set; } = string.Empty;
        }

        internal class UserWithStaticPropertyDto
        {
            public static string Global { get; set; } = "initial";

            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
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

        internal class UserWithReadOnlyPropertyDto
        {
            public int Id { get; set; }
            public string Display => $"#{Id}";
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

        #region Propiedades mapeables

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
        public void Translate_StrictMapping_GetOnlyOverride_IsNotRequired()
        {
            using var reader = CreateReader(["Id"], [typeof(int)], [[1]]);

            var users = reader.Translate<UserWithGetOnlyOverrideDto>(new TranslateOptions { StrictMapping = true }).ToList();

            Assert.AreEqual("fixed", users[0].Code);
        }

        [TestMethod]
        public void Translate_InheritedProtectedSetProperty_IsMapped()
        {
            using var reader = CreateReader(["Id", "Code"], [typeof(int), typeof(string)], [[1, "A1"]]);

            var users = reader.Translate<UserWithInheritedProtectedSetDto>().ToList();

            Assert.AreEqual("A1", users[0].Code);
        }

        [TestMethod]
        public void Translate_PrivateSetProperty_IsMapped()
        {
            using var reader = CreateReader(["Id", "Name"], [typeof(int), typeof(string)], [[1, "Alice"]]);

            var users = reader.Translate<UserWithPrivateSetDto>().ToList();

            Assert.AreEqual("Alice", users[0].Name);
        }

        [TestMethod]
        public void Translate_InitProperty_IsMapped()
        {
            using var reader = CreateReader(["Id", "Name"], [typeof(int), typeof(string)], [[1, "Alice"]]);

            var users = reader.Translate<UserWithInitDto>().ToList();

            Assert.AreEqual("Alice", users[0].Name);
        }

        [TestMethod]
        public void Translate_StrictMapping_PrivateSetPropertyWithoutColumn_Throws()
        {
            using var reader = CreateReader(["Id"], [typeof(int)], [[1]]);

            var ex = Assert.ThrowsExactly<InvalidOperationException>(
                () => reader.Translate<UserWithPrivateSetDto>(new TranslateOptions { StrictMapping = true }).ToList());

            Assert.AreEqual("Property 'Name' not found in the data reader.", ex.Message);
        }

        [TestMethod]
        public void Translate_StrictMapping_ReadOnlyProperty_IsNotRequired()
        {
            using var reader = CreateReader(["Id"], [typeof(int)], [[4]]);

            var users = reader.Translate<UserWithReadOnlyPropertyDto>(new TranslateOptions { StrictMapping = true }).ToList();

            Assert.AreEqual("#4", users[0].Display);
        }

        [TestMethod]
        public void Translate_InheritedPrivateSetProperty_IsNotAssigned()
        {
            using var reader = CreateReader(["Id", "Code"], [typeof(int), typeof(string)], [[1, "A1"]]);

            var users = reader.Translate<UserWithInheritedPrivateSetDto>().ToList();

            Assert.AreEqual("initial", users[0].Code);
        }

        [TestMethod]
        public void Translate_StrictMapping_InheritedPrivateSetPropertyWithoutColumn_IsNotRequired()
        {
            using var reader = CreateReader(["Id"], [typeof(int)], [[1]]);

            var users = reader.Translate<UserWithInheritedPrivateSetDto>(new TranslateOptions { StrictMapping = true }).ToList();

            Assert.AreEqual(1, users[0].Id);
        }

        #endregion

        #region Mapeo estricto

        [TestMethod]
        public void Translate_StrictMapping_Indexer_IsNotRequired()
        {
            using var reader = CreateReader(["Id"], [typeof(int)], [[4]]);

            var users = reader.Translate<UserWithIndexerDto>(new TranslateOptions { StrictMapping = true }).ToList();

            Assert.AreEqual(4, users[0].Id);
        }

        [TestMethod]
        public void Translate_StrictMapping_PropertyWithoutColumn_Throws()
        {
            using var reader = CreateReader(["Id", "Name"], [typeof(int), typeof(string)], [[1, "Alice"]]);

            var ex = Assert.ThrowsExactly<InvalidOperationException>(
                () => reader.Translate<UserWithMissingColumnDto>(new TranslateOptions { StrictMapping = true }).ToList());

            Assert.AreEqual("Property 'Email' not found in the data reader.", ex.Message);
        }

        [TestMethod]
        public void Translate_StrictMapping_SeveralPropertiesWithoutColumn_ReportsTheFirstInDeclarationOrder()
        {
            using var reader = CreateReader(["Id"], [typeof(int)], [[1]]);

            var ex = Assert.ThrowsExactly<InvalidOperationException>(
                () => reader.Translate<UserWithTwoMissingColumnsDto>(new TranslateOptions { StrictMapping = true }).ToList());

            Assert.AreEqual("Property 'Email' not found in the data reader.", ex.Message);
        }

        [TestMethod]
        public void Translate_StrictMapping_OptionalPropertyWithoutColumn_MapsRemaining()
        {
            using var reader = CreateReader(["Id", "Name"], [typeof(int), typeof(string)], [[1, "Alice"], [2, "Bob"]]);

            var users = reader.Translate<UserWithOptionalColumnDto>(new TranslateOptions { StrictMapping = true }).ToList();

            Assert.HasCount(2, users);
            Assert.AreEqual(2, users[1].Id);
            Assert.AreEqual("Bob", users[1].Name);
            Assert.AreEqual("initial", users[1].Email);
        }

        [TestMethod]
        public void Translate_StrictMapping_IgnoredProperties_AreNotRequiredNorMapped()
        {
            // Name tiene columna y Email no: ninguna de las dos se exige ni se asigna.
            using var reader = CreateReader(["Id", "Name"], [typeof(int), typeof(string)], [[1, "Alice"]]);

            var users = reader.Translate<UserWithIgnoredPropertiesDto>(new TranslateOptions { StrictMapping = true }).ToList();

            Assert.HasCount(1, users);
            Assert.AreEqual(1, users[0].Id);
            Assert.AreEqual("unchanged", users[0].Name);
            Assert.AreEqual(string.Empty, users[0].Email);
        }

        [TestMethod]
        public void Translate_StrictMapping_StaticPropertyWithoutColumn_IsNotRequired()
        {
            using var reader = CreateReader(["Id", "Name"], [typeof(int), typeof(string)], [[1, "Alice"]]);

            var users = reader.Translate<UserWithStaticPropertyDto>(new TranslateOptions { StrictMapping = true }).ToList();

            Assert.HasCount(1, users);
            Assert.AreEqual("Alice", users[0].Name);
        }

        [TestMethod]
        public void Translate_NonStrictMapping_PropertyWithoutColumn_MapsRemaining()
        {
            using var reader = CreateReader(["Id", "Name"], [typeof(int), typeof(string)], [[1, "Alice"]]);

            var users = reader.Translate<UserWithMissingColumnDto>().ToList();

            Assert.HasCount(1, users);
            Assert.AreEqual(1, users[0].Id);
            Assert.AreEqual("Alice", users[0].Name);
            Assert.AreEqual("initial", users[0].Email);
        }

        [TestMethod]
        public void Translate_NonStrictMapping_StaticPropertyWithColumn_IsNotAssigned()
        {
            UserWithStaticPropertyDto.Global = "initial";
            using var reader = CreateReader(
                ["Id", "Name", "Global"],
                [typeof(int), typeof(string), typeof(string)],
                [[1, "Alice", "overwritten"]]);

            var users = reader.Translate<UserWithStaticPropertyDto>().ToList();

            Assert.HasCount(1, users);
            Assert.AreEqual("Alice", users[0].Name);
            Assert.AreEqual("initial", UserWithStaticPropertyDto.Global);
        }

        #endregion

        #region Resolución de columnas

        [TestMethod]
        public void Translate_LowercaseColumns_MapsIgnoringCase()
        {
            using var reader = CreateReader(["id", "name"], [typeof(int), typeof(string)], [[7, "Carol"]]);

            var users = reader.Translate<UserDto>(new TranslateOptions { StrictMapping = true }).ToList();

            Assert.HasCount(1, users);
            Assert.AreEqual(7, users[0].Id);
            Assert.AreEqual("Carol", users[0].Name);
        }

        [TestMethod]
        public void Translate_SnakeCaseColumn_MapsNormalizedName()
        {
            using var reader = CreateReader(["id", "user_name"], [typeof(int), typeof(string)], [[3, "Dave"]]);

            var users = reader.Translate<UserNameDto>(new TranslateOptions { StrictMapping = true }).ToList();

            Assert.HasCount(1, users);
            Assert.AreEqual(3, users[0].Id);
            Assert.AreEqual("Dave", users[0].UserName);
        }

        [TestMethod]
        public void Translate_DirectAndNormalizedColumns_DirectMatchWins()
        {
            // user_name aparece primero: si la coincidencia directa no tuviera prioridad,
            // la búsqueda normalizada la tomaría antes que username.
            using var reader = CreateReader(
                ["id", "user_name", "username"],
                [typeof(int), typeof(string), typeof(string)],
                [[3, "normalized", "direct"]]);

            var users = reader.Translate<UserNameDto>().ToList();

            Assert.HasCount(1, users);
            Assert.AreEqual("direct", users[0].UserName);
        }

        [TestMethod]
        public void Translate_DbNullValue_KeepsInitialValue()
        {
            using var reader = CreateReader(
                ["Id", "Name", "Email"],
                [typeof(int), typeof(string), typeof(string)],
                [[1, "Alice", DBNull.Value]]);

            var users = reader.Translate<UserWithMissingColumnDto>().ToList();

            Assert.HasCount(1, users);
            Assert.AreEqual("Alice", users[0].Name);
            Assert.AreEqual("initial", users[0].Email);
        }

        [TestMethod]
        public void Translate_EmptyResult_StrictMappingWithAllColumns_ReturnsEmpty()
        {
            using var reader = CreateReader(["Id", "Name"], [typeof(int), typeof(string)], []);

            var users = reader.Translate<UserDto>(new TranslateOptions { StrictMapping = true }).ToList();

            Assert.IsEmpty(users);
        }

        #endregion

        #region Prefijos

        internal class PrefixedUserDto
        {
            public int Id { get; set; }
            public string UsrName { get; set; } = string.Empty;
        }

        [TestMethod]
        [DataRow("")]
        [DataRow(null)]
        public void Translate_NullOrEmptyPrefix_IsIgnored(string? ignored)
        {
            using var reader = CreateReader(["Id", "Name"], [typeof(int), typeof(string)], [[5, "Erin"]]);
            var options = new TranslateOptions { StrictMapping = true, ColumnPrefixesToRemove = [ignored!, "Usr"] };

            var users = reader.Translate<PrefixedUserDto>(options).ToList();

            Assert.AreEqual("Erin", users[0].UsrName);
        }

        [TestMethod]
        public void Translate_FirstMatchingPrefixHasNoColumn_NextPrefixIsNotTried()
        {
            using var reader = CreateReader(["Id", "Name"], [typeof(int), typeof(string)], [[5, "Erin"]]);
            var options = new TranslateOptions { ColumnPrefixesToRemove = ["U", "Usr"] };

            var users = reader.Translate<PrefixedUserDto>(options).ToList();

            Assert.AreEqual(string.Empty, users[0].UsrName);
        }

        [TestMethod]
        public void Translate_NullPrefixList_MapsDirectNames()
        {
            using var reader = CreateReader(["Id", "Name"], [typeof(int), typeof(string)], [[7, "Carol"]]);
            var options = new TranslateOptions { StrictMapping = true, ColumnPrefixesToRemove = null! };

            var users = reader.Translate<UserDto>(options).ToList();

            Assert.AreEqual("Carol", users[0].Name);
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Crea un <see cref="DataTableReader"/> con las columnas y filas indicadas.
        /// </summary>
        private static DataTableReader CreateReader(string[] names, Type[] types, object[][] rows)
        {
            var table = new DataTable();
            for (int i = 0; i < names.Length; i++)
            {
                table.Columns.Add(names[i], types[i]);
            }
            foreach (var row in rows)
            {
                table.Rows.Add(row);
            }
            return table.CreateDataReader();
        }

        #endregion
    }
}
