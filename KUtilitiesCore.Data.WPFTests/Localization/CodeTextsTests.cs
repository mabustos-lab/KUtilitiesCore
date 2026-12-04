using KUtilitiesCore.Data.DataImporter.Interfaces;
using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.WPF;
using KUtilitiesCore.Data.WPF.Importer;
using KUtilitiesCore.Data.WPF.Properties;
using KUtilitiesCore.Data.WPFTests.TestDoubles;
using System.Data;
using System.Reflection;

namespace KUtilitiesCore.Data.WPFTests.Localization
{
    /// <summary>
    /// Pruebas de los textos que el codigo de <c>Data.WPF</c> compone: deben ser identicos
    /// a los anteriores a la migracion a recursos.
    /// </summary>
    [TestClass]
    public sealed class CodeTextsTests
    {
        [TestMethod]
        public async Task ImportData_InvalidRows_WarnsWithErrorCount()
        {
            var definitions = new FieldDefinitionCollection();
            definitions.Add("Edad", displayName: "Edad", fieldType: typeof(int));
            var table = new DataTable();
            table.Columns.Add("Edad", typeof(string));
            table.Rows.Add("a");
            table.Rows.Add("b");
            table.Rows.Add("c");
            var messages = new FakeMessageService();
            using var viewModel = new ReaderViewModel(definitions, messages, new FakeDataSourceReader(table));
            viewModel.FileName = "datos.csv";
            await viewModel.LoadDataAsync();

            viewModel.ImportData();

            Assert.AreEqual("Se encontraron 3 errores de validación.", messages.LastMessage?.Message);
            // Requisito «Mensaje de estado de la validación»: el aviso indica el conteo.
            Assert.AreEqual("Los datos contienen 3 errores; corrija las celdas o el mapeo.", viewModel.StatusMessage);
        }

        [TestMethod]
        public void DefaultDelimiterOptions_Labels_ComeFromResources()
        {
            CollectionAssert.AreEqual(
                new[]
                {
                    Strings.CsvConfig_CommaDelimiter, Strings.CsvConfig_SemicolonDelimiter,
                    Strings.CsvConfig_PipeDelimiter, Strings.CsvConfig_TabDelimiter
                },
                CsvConfigViewModel.DefaultDelimiterOptions.Select(o => o.Label).ToArray());
        }

        [TestMethod]
        public void OpenFileFilter_KeepsDescriptionsAndPatterns()
        {
            var field = typeof(ImportWizardWindow).GetField("OpenFileFilter", BindingFlags.NonPublic | BindingFlags.Static)!;

            Assert.AreEqual(
                "Todos los archivos soportados|*.csv;*.tsv;*.psv;*.txt;*.xlsx;*.xls|Archivos de Texto (*.csv, *.tsv;*.psv;*.txt)|*.csv;*.tsv;*.psv;*.txt|Excel (*.xlsx, *.xls)|*.xlsx;*.xls",
                (string?)field.GetValue(null));
        }

        [TestMethod]
        public void ShowExportDataDialog_TitleDefaultsToNullAndResource()
        {
            var parameter = typeof(Exporter).GetMethod(nameof(Exporter.ShowExportDataDialog))!
                .GetParameters()
                .Single(p => p.Name == "titleDialog");

            Assert.IsNull(parameter.DefaultValue);
            Assert.AreEqual("Guardar exportación de datos.", Strings.Export_DialogTitle);
        }

        private sealed class ReaderViewModel(
            FieldDefinitionCollection definitions,
            FakeMessageService messages,
            IDataSourceReader reader)
            : ImportWizardViewModel(definitions, messageService: messages)
        {
            protected override IDataSourceReader? CreateReader() => reader;
        }
    }
}
