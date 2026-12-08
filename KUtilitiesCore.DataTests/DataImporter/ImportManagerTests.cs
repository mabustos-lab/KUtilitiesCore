using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.Validation.Core;
using KUtilitiesCore.DataTests.DataImporter;
using KUtilitiesCore.Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KUtilitiesCore.Data.DataImporter.Tests
{
    [TestClass()]
    public class ImportManagerTests
    {
        private readonly TestContext _testContext;

        public ImportManagerTests(TestContext testContext)
        {
            _testContext = testContext;
        }

        [TestInitialize]
        public void InitializeFiles()
        {
            Assert.IsNotNull(_testContext.TestRunDirectory);
            CsvSourceReaderDatagenerator.RootPath = _testContext.TestRunDirectory;
            CsvSourceReaderDatagenerator.CreateDataTest();
        }

        [TestCleanup]
        public void Cleanup() { CsvSourceReaderDatagenerator.ClearFilesTest(); }
        [TestMethod]
        public void ImportManagerBasicLoadTest()
        {
            var manager = new ImportManager();
            manager.SetMapping(GetBasicMapping());
            var csvReader = new CsvSourceReader(CsvSourceReaderDatagenerator.BasicDataPath);
            manager.LoadData(csvReader);
            Assert.IsTrue(ValidateImport(manager));
        }
        [TestMethod]
        public void ImportManagerBasicLoadExcelTest()
        {
            var manager = new ImportManager();
            manager.SetMapping(GetBasicMapping());
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string filePath = Path.Combine(baseDir, "TestData", "datos_test.xlsx");
            using (var xlsxReader = ExcelSourceReaderFactory.Create(filePath, "TestData"))
            {
                xlsxReader.SheetName = "datos_basicos";
                manager.LoadData(xlsxReader);
                Assert.IsTrue(ValidateImport(manager));
            }            
        }
        [TestMethod]
        public void ImportManager_EmptyLoad_IsValid_Test()
        {
            var manager = new ImportManager();
            manager.SetMapping(GetBasicMapping());
            var csvReader = new CsvSourceReader(CsvSourceReaderDatagenerator.EmptyDataPath);
            manager.LoadData(csvReader);
            Assert.IsFalse(ValidateImport(manager));
        }
        [TestMethod]
        public void ImportManagerMappingLoadTest()
        {
            var manager = new ImportManager();
            var mapping = GetBasicMapping();
            manager.SetMapping(GetBasicMapping());
            // Cargamos una columna requerida Apellido, fuente Apellidos
            var csvReader = new CsvSourceReader(CsvSourceReaderDatagenerator.MappingDataPath);
            manager.LoadData(csvReader);
            if (!ValidateImport(manager))
            {
                //Emulamos correcion de mapeo
                manager.ColumnDefinitions["SecondName"].SourceColumnName = "Apellidos";
                manager.LoadData(csvReader);
            }
            Assert.IsTrue(ValidateImport(manager));
        }

        [TestMethod]
        public void ReadData_PaintsColumnErrors_OnProvidedTable()
        {
            var raw = new DataTable();
            raw.Columns.Add("Nombre", typeof(string));
            raw.Columns.Add("Edad", typeof(string));
            raw.Rows.Add("Juan Perez", "30");
            raw.Rows.Add("Ana Gomez", "25x");

            var manager = new ImportManager();
            manager.SetMapping(GetSimpleMapping());
            manager.ReadData(raw);
            manager.ValidateDataTypes();

            Assert.IsFalse(raw.Rows[0].HasErrors, "La fila valida no debe quedar con errores.");
            Assert.IsTrue(raw.Rows[1].HasErrors,
                "La fila con valor no convertible debe quedar marcada con error en la tabla provista por el llamador.");
        }

        [TestMethod]
        public void ValidateDataTypes_AppliesDefaultValue_OnProvidedTable()
        {
            var raw = new DataTable();
            raw.Columns.Add("Nombre", typeof(string));
            raw.Columns.Add("Edad", typeof(string));
            raw.Rows.Add("Juan Perez", string.Empty);

            var manager = new ImportManager();
            var mapping = GetSimpleMapping();
            mapping["Age"].DefaultValue = 0;
            manager.SetMapping(mapping);
            manager.ReadData(raw);
            manager.ValidateDataTypes();

            Assert.AreEqual("0", raw.Rows[0]["Edad"],
                "El valor por defecto debe aplicarse sobre la tabla provista por el llamador.");
        }

        [TestMethod]
        public void ValidateDataTypes_EmptyTable_ReturnsFalse()
        {
            var raw = new DataTable();
            raw.Columns.Add("Nombre", typeof(string));
            raw.Columns.Add("Edad", typeof(string));

            var manager = new ImportManager();
            manager.SetMapping(GetSimpleMapping());
            manager.ReadData(raw);

            bool result = manager.ValidateDataTypes();

            Assert.IsFalse(result,
                "Una tabla sin filas no es un conjunto de datos importable: el retorno debe ser false.");
            Assert.IsFalse(manager.ValidationErrors.IsValid,
                "El estado de errores debe ser coherente con el retorno: con cero filas IsValid debe ser false.");
        }

        [TestMethod]
        public void CreateResultTable_ReturnsTypedTable_WithoutControlColumns()
        {
            var raw = new DataTable();
            raw.Columns.Add("Nombre", typeof(string));
            raw.Columns.Add("Edad", typeof(string));
            raw.Rows.Add("Juan Perez", "30");
            raw.Rows.Add("Ana Gomez", string.Empty);
            raw.Rows.Add(DBNull.Value, "40");

            var manager = new ImportManager();
            var mapping = GetSimpleMapping();
            mapping["Age"].DefaultValue = 0;
            manager.SetMapping(mapping);
            manager.ReadData(raw);

            var result = manager.CreateResultTable();

            Assert.IsFalse(result.Columns.Contains("_RowIndex"),
                "La tabla resultado no debe exponer columnas de control del proceso.");
            Assert.IsFalse(result.Columns.Contains("_IsValid"),
                "La tabla resultado no debe exponer columnas de control del proceso.");
            var ageColumn = result.Columns["Age"];
            Assert.IsNotNull(ageColumn, "La tabla resultado debe incluir la columna Age.");
            Assert.AreEqual(typeof(int), ageColumn.DataType,
                "La columna Age debe quedar tipada con el tipo destino de su definicion.");
            Assert.AreEqual(30, result.Rows[0]["Age"],
                "El valor string debe convertirse al tipo destino.");
            Assert.AreEqual(0, result.Rows[1]["Age"],
                "La celda vacia con DefaultValue debe resolverse al valor por defecto.");
            Assert.AreEqual(DBNull.Value, result.Rows[2]["Name"],
                "La celda vacia sin DefaultValue debe quedar en DBNull.");
        }

        [TestMethod]
        public void ValidateDataTypes_BrokenBusinessRule_MarksCellRowAndInvalidatesRow()
        {
            var raw = CreateRawTable(("Eva", "15"));
            var manager = CreateManager(raw, GetAdultMapping());

            bool result = manager.ValidateDataTypes();

            Assert.IsFalse(result);
            Assert.IsTrue(raw.Rows[0].HasErrors, "The provided row must be marked.");
            Assert.AreEqual(AdultMessage, raw.Rows[0].GetColumnError("Edad"), "The source cell must carry the rule message.");
            Assert.AreEqual(AdultMessage, manager.DataSource.Rows[0].GetColumnError("Age"), "The mapped cell must carry the rule message.");
            Assert.AreEqual(0, manager.GetValidRows().Count(), "A row that breaks a rule is not valid.");
            Assert.AreEqual(1, manager.GetInvalidRows().Count());
        }

        [TestMethod]
        public void ValidateDataTypes_TwoBrokenRulesOnSameCell_ConcatenatesMessages()
        {
            var raw = CreateRawTable(("Eva", "15"));
            var mapping = GetAdultMapping();
            mapping["Age"].WithRules(rules => rules.GreaterThan(100, "Debe superar 100."));
            var manager = CreateManager(raw, mapping);

            manager.ValidateDataTypes();

            Assert.AreEqual(2, manager.ValidationErrors.Errors.Count);
            Assert.AreEqual(AdultMessage + Environment.NewLine + "Debe superar 100.", raw.Rows[0].GetColumnError("Edad"));
        }

        [TestMethod]
        public void ValidateDataTypes_CorrectedValue_ClearsCellAndRowErrors()
        {
            var raw = CreateRawTable(("Eva", "15"));
            var manager = CreateManager(raw, GetAdultMapping());
            manager.ValidateDataTypes();

            raw.Rows[0]["Edad"] = "20";
            manager.ReadData(raw);
            bool result = manager.ValidateDataTypes();

            Assert.IsTrue(result);
            Assert.IsFalse(raw.Rows[0].HasErrors);
            Assert.AreEqual(string.Empty, raw.Rows[0].RowError);
            Assert.AreEqual(1, manager.GetValidRows().Count());
        }

        [TestMethod]
        public void ValidateDataTypes_SeveralFailingFields_SummarizesThemInRowError()
        {
            var raw = CreateRawTable((string.Empty, "15"), ("Ana", "30"));
            var manager = CreateManager(raw, GetAdultMapping());

            manager.ValidateDataTypes();

            var expected = "Nombre: El campo 'Nombre' es requerido." + Environment.NewLine + "Edad: " + AdultMessage;
            Assert.AreEqual(expected, raw.Rows[0].RowError);
            Assert.AreEqual(expected, manager.DataSource.Rows[0].RowError);
            Assert.AreEqual(string.Empty, raw.Rows[1].RowError, "A valid row has no summary.");
        }

        [TestMethod]
        public void ValidateDataTypes_RequiredFieldWithoutSourceColumn_SetsRowError()
        {
            var raw = new DataTable();
            raw.Columns.Add("Nombre", typeof(string));
            raw.Rows.Add("Juan");
            raw.Rows.Add("Ana");
            var manager = CreateManager(raw, GetSimpleMapping());

            manager.ValidateDataTypes();

            foreach (DataRow row in raw.Rows)
            {
                Assert.IsTrue(row.HasErrors);
                Assert.AreEqual("Edad: El campo 'Edad' es requerido.", row.RowError);
            }
        }

        [TestMethod]
        public void ValidateDataTypes_RevalidationAfterMapping_ClearsRowError()
        {
            var raw = new DataTable();
            raw.Columns.Add("Nombre", typeof(string));
            raw.Columns.Add("Anios", typeof(string));
            raw.Rows.Add("Juan", "30");
            var manager = CreateManager(raw, GetSimpleMapping());
            manager.ValidateDataTypes();
            Assert.IsTrue(raw.Rows[0].HasErrors);

            var mapping = GetSimpleMapping();
            mapping["Age"].SourceColumnName = "Anios";
            manager.SetMapping(mapping);
            manager.ReadData(raw);
            bool result = manager.ValidateDataTypes();

            Assert.IsTrue(result);
            Assert.IsFalse(raw.Rows[0].HasErrors);
        }

        [TestMethod]
        public void ReadData_AcceptedThenDeletedRow_IsExcludedFromResult()
        {
            var raw = CreateRawTable(("Eva", "20"), ("Ana", "30"), ("Luis", "40"));
            raw.AcceptChanges();
            var manager = CreateManager(raw, GetSimpleMapping());
            manager.ValidateDataTypes();
            raw.Rows[1].Delete();

            manager.ReadData(raw);
            bool result = manager.ValidateDataTypes();

            Assert.IsTrue(result);
            var names = manager.CreateResultTable().Rows.Cast<DataRow>().Select(row => (string)row["Name"]).ToArray();
            CollectionAssert.AreEqual(new[] { "Eva", "Luis" }, names);
        }

        [TestMethod]
        [DataRow(true, DisplayName = "Pending deletion")]
        [DataRow(false, DisplayName = "Removed from table")]
        public void ReadData_DeletedInvalidRow_ValidationSucceeds(bool acceptChanges)
        {
            var raw = CreateRawTable(("Eva", "20"), ("Ana", "x"));
            if (acceptChanges)
            {
                raw.AcceptChanges();
            }

            var manager = CreateManager(raw, GetSimpleMapping());
            Assert.IsFalse(manager.ValidateDataTypes());
            raw.Rows[1].Delete();

            manager.ReadData(raw);

            Assert.IsTrue(manager.ValidateDataTypes());
            Assert.AreEqual(0, manager.ValidationErrors.Errors.Count);
            Assert.AreEqual(1, manager.CreateResultTable().Rows.Count);
        }

        [TestMethod]
        public void ReadData_DeletedRowBeforeInvalidRow_ErrorIndexCountsDeletedRow()
        {
            var raw = CreateRawTable(("Eva", "20"), ("Ana", "30"), ("Luis", "x"));
            raw.AcceptChanges();
            raw.Rows[0].Delete();
            var manager = CreateManager(raw, GetSimpleMapping());

            manager.ValidateDataTypes();

            var failure = Assert.IsInstanceOfType<ValidationFailure>(manager.ValidationErrors.Errors.Single());
            Assert.AreEqual(2, failure.IndexRow, "The index is the position in the provided table.");
            Assert.IsTrue(raw.Rows[2].HasErrors);
        }

        [TestMethod]
        public void ValidateDataTypes_AllRowsDeleted_ReturnsFalseLikeEmptyTable()
        {
            var raw = CreateRawTable(("Eva", "20"), ("Ana", "30"));
            raw.AcceptChanges();
            raw.Rows[0].Delete();
            raw.Rows[1].Delete();
            var manager = CreateManager(raw, GetSimpleMapping());

            bool result = manager.ValidateDataTypes();

            Assert.IsFalse(result);
            Assert.AreEqual("No hay datos para validar.", manager.ValidationErrors.Errors.Single().ErrorMessage);
        }

        [TestMethod]
        public void ReadData_LargeTableWithDeletedRows_ResultContainsRemainingRows()
        {
            var raw = new DataTable();
            raw.Columns.Add("Nombre", typeof(string));
            raw.Columns.Add("Edad", typeof(string));
            for (int i = 0; i < 100_000; i++)
            {
                raw.Rows.Add("Name" + i, "30");
            }

            raw.AcceptChanges();
            for (int i = 0; i < raw.Rows.Count; i += 10)
            {
                raw.Rows[i].Delete();
            }

            var manager = CreateManager(raw, GetSimpleMapping());

            Assert.IsTrue(manager.ValidateDataTypes());
            Assert.AreEqual(90_000, manager.CreateResultTable().Rows.Count);
        }

        [TestMethod]
        public void ReadData_DeletedRowWithErrors_ClearsItsErrorsOnRawTable()
        {
            var raw = CreateRawTable(("Eva", "20"), ("Ana", "x"));
            raw.AcceptChanges();
            var manager = CreateManager(raw, GetSimpleMapping());
            Assert.IsFalse(manager.ValidateDataTypes());
            Assert.IsTrue(raw.HasErrors, "Precondición: la fila inválida lleva marcas en la tabla provista.");
            raw.Rows[1].Delete();

            manager.ReadData(raw);

            Assert.IsFalse(raw.HasErrors, "Una fila borrada no debe conservar marcas de error.");
            Assert.IsTrue(manager.ValidateDataTypes());
            Assert.AreEqual(1, manager.CreateResultTable().Rows.Count);
        }

        [TestMethod]
        public void ReadData_LargeTableWithDeletedErrorRows_ClearsAllTheirErrors()
        {
            var raw = new DataTable();
            raw.Columns.Add("Nombre", typeof(string));
            raw.Columns.Add("Edad", typeof(string));
            for (int i = 0; i < 100_000; i++)
            {
                raw.Rows.Add("Name" + i, i % 10 == 0 ? "x" : "30");
            }

            raw.AcceptChanges();
            var manager = CreateManager(raw, GetSimpleMapping());
            Assert.IsFalse(manager.ValidateDataTypes());
            for (int i = 0; i < raw.Rows.Count; i += 10)
            {
                raw.Rows[i].Delete();
            }

            manager.ReadData(raw);

            Assert.IsFalse(raw.HasErrors, "Ninguna fila borrada debe conservar marcas de error.");
            Assert.IsTrue(manager.ValidateDataTypes());
            Assert.AreEqual(90_000, manager.CreateResultTable().Rows.Count);
        }

        private const string AdultMessage = "Debe ser mayor o igual a 18.";

        private static DataTable CreateRawTable(params (string Name, string Age)[] rows)
        {
            var raw = new DataTable();
            raw.Columns.Add("Nombre", typeof(string));
            raw.Columns.Add("Edad", typeof(string));
            foreach (var (name, age) in rows)
            {
                raw.Rows.Add(name, age);
            }

            return raw;
        }

        private static ImportManager CreateManager(DataTable raw, FieldDefinitionCollection mapping)
        {
            var manager = new ImportManager();
            manager.SetMapping(mapping);
            manager.ReadData(raw);
            return manager;
        }

        private static FieldDefinitionCollection GetAdultMapping()
        {
            var mapping = GetSimpleMapping();
            mapping["Age"].WithRules(rules => rules.GreaterThanOrEqualTo(18, AdultMessage));
            return mapping;
        }

        private bool ValidateImport(ImportManager manager)
        {
            bool isValid = manager.ValidateDataTypes();
            if (!isValid)
            {
                Debug.WriteLine("--Datos no válidos--");
                if (manager.ValidationErrors.Errors.Any())
                {
                    Debug.WriteLine("--Mensajes--");
                    Debug.WriteLine(string.Join("\n", manager
                        .ValidationErrors.Errors.Select(x => x.ToString())));
                    
                }

            }
            Debug.WriteLine("--Datos importados--");

            manager.DataSource.PrintPretty(true);
            return isValid;
        }

        private static FieldDefinitionCollection GetSimpleMapping()
        {
            FieldDefinitionCollection result = new FieldDefinitionCollection();
            result.AddRange(
                new FieldDefinitionItem[]
                {
                    new FieldDefinitionItem("Name", "Nombre"),
                    new FieldDefinitionItem("Age", "Edad", fieldType: typeof(int))
                });
            return result;
        }

        private static FieldDefinitionCollection GetBasicMapping()
        {
            FieldDefinitionCollection result = new FieldDefinitionCollection();
            result.AddRange(
                new FieldDefinitionItem[]
                {
                    new FieldDefinitionItem("Name", "Nombre"),
                    new FieldDefinitionItem("SecondName", "Apellido"),
                    new FieldDefinitionItem("Edad", "Edad", fieldType: typeof(int)),
                    new FieldDefinitionItem("City", "Ciudad"),
                    new FieldDefinitionItem("Profession", "Profesion")
                });
            return result;
        }
    }
}