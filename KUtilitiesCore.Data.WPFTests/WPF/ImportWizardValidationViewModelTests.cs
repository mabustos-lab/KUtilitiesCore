using KUtilitiesCore.Data.DataImporter.Interfaces;
using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.Wizard;
using KUtilitiesCore.Data.WPF.Importer;
using KUtilitiesCore.Data.WPF.Properties;
using KUtilitiesCore.Data.WPFTests.TestDoubles;
using KUtilitiesCore.MVVM.MessageService;
using System.Data;

namespace KUtilitiesCore.Data.WPFTests.WPF
{
    /// <summary>
    /// Pruebas del ViewModel para la validación al cargar: disponibilidad del comando de
    /// importar y aviso de la barra de estado.
    /// </summary>
    [TestClass]
    public sealed class ImportWizardValidationViewModelTests
    {
        private const string OneError = "Los datos contienen 1 error; corrija las celdas o el mapeo.";
        private const string Stale = "La configuración de análisis cambió: recargue los datos.";
        private const string Critical = "Error crítico en la importación, favor de verificar.";

        [TestMethod]
        public async Task Load_InvalidData_DisablesImportAndShowsSingularNotice()
        {
            var messages = new FakeMessageService();
            using var viewModel = await LoadAsync(Table(("Ana", "abc")), messages: messages);

            Assert.IsFalse(viewModel.ImportCommand.CanExecute(null));
            Assert.AreEqual(OneError, viewModel.StatusMessage);
            Assert.AreEqual(0, messages.ShowAsyncCalls, "Data errors must not open a dialog.");
        }

        [TestMethod]
        public async Task Load_SeveralErrors_ShowsPluralNotice()
        {
            using var viewModel = await LoadAsync(Table(("Ana", "a"), ("Luis", "b"), ("Eva", "c")));

            Assert.AreEqual("Los datos contienen 3 errores; corrija las celdas o el mapeo.", viewModel.StatusMessage);
        }

        [TestMethod]
        public async Task CorrectingTheCell_ReenablesImportAndClearsNotice()
        {
            var table = Table(("Ana", "abc"));
            using var viewModel = await LoadAsync(table);

            table.Rows[0]["Edad"] = "30";
            viewModel.Revalidate();

            Assert.IsTrue(viewModel.ImportCommand.CanExecute(null));
            Assert.AreEqual(string.Empty, viewModel.StatusMessage);
        }

        [TestMethod]
        public async Task CorrectingTheMapping_ReenablesImport()
        {
            var table = Table(("Ana", "30"));
            table.Columns["Edad"]!.ColumnName = "Anios";
            var timer = new FakeDebounceTimer();
            using var viewModel = await LoadAsync(table, timer: timer);
            Assert.IsFalse(viewModel.ImportCommand.CanExecute(null), "The required field is ignored after loading.");

            viewModel.Mapping.Single(m => m.FieldName == "Edad").SelectedSourceColumn = "Anios";
            timer.Fire();

            Assert.IsTrue(viewModel.ImportCommand.CanExecute(null));
            Assert.AreEqual(string.Empty, viewModel.StatusMessage);
        }

        [TestMethod]
        public async Task StaleData_KeepsReloadNoticeAfterRevalidating()
        {
            var table = Table(("Ana", "30"));
            using var viewModel = await LoadAsync(table);
            var csv = (CsvConfigViewModel)viewModel.CurrentConfig!;
            csv.TrimValues = !csv.TrimValues;
            Assert.AreEqual(Stale, viewModel.StatusMessage);

            table.Rows[0]["Edad"] = "abc";
            viewModel.Revalidate();

            Assert.AreEqual(Stale, viewModel.StatusMessage);
        }

        [TestMethod]
        public async Task Load_ZeroRowsAfterErrors_ShowsNoRowsNotice()
        {
            var reader = new SwappableReader { Table = Table(("Ana", "abc")) };
            using var viewModel = CreateViewModel(reader);
            await viewModel.LoadDataAsync();

            reader.Table = Table();
            await viewModel.LoadDataAsync();

            Assert.AreEqual(Strings.ImportWizard_NoRowsMessage, viewModel.StatusMessage);
            Assert.AreEqual(0, viewModel.RowErrors.Count);
            Assert.IsFalse(viewModel.ImportCommand.CanExecute(null));
        }

        [TestMethod]
        public async Task Load_ValidationThrows_NotifiesDetailAndKeepsCriticalNotice()
        {
            var definitions = Definitions();
            definitions["Edad"].WithRules(rules => rules.Must<int>(_ => throw new InvalidOperationException("Rule failure.")));
            var table = Table(("Ana", "30"));
            var messages = new FakeMessageService();
            using var viewModel = CreateViewModel(new SwappableReader { Table = table }, definitions, messages: messages);

            await viewModel.LoadDataAsync();

            Assert.AreEqual(Critical, viewModel.StatusMessage);
            Assert.AreEqual("Rule failure.", messages.LastMessage?.Message);
            Assert.AreEqual(MessageType.Error, messages.LastMessage?.MessageType);
            Assert.IsFalse(viewModel.ImportCommand.CanExecute(null));
        }

        [TestMethod]
        public async Task Load_ValidData_NotifiesThatImportBecameAvailable()
        {
            using var viewModel = CreateViewModel(new SwappableReader { Table = Table(("Ana", "30")) });
            bool? lastNotified = null;
            viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ImportWizardViewModel.CanImport))
                    lastNotified = viewModel.CanImport;
            };

            await viewModel.LoadDataAsync();

            Assert.AreEqual(true, lastNotified);
        }

        [TestMethod]
        public async Task Load_ValidationThrows_NotifiesCanImportAfterTheFailure()
        {
            var definitions = Definitions();
            definitions["Edad"].WithRules(rules => rules.Must<int>(_ => throw new InvalidOperationException("Rule failure.")));
            using var viewModel = CreateViewModel(new SwappableReader { Table = Table(("Ana", "30")) }, definitions);
            var notifications = 0;
            viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ImportWizardViewModel.CanImport) && viewModel.StatusMessage == Critical)
                    notifications++;
            };

            await viewModel.LoadDataAsync();

            Assert.AreNotEqual(0, notifications);
        }

        private static async Task<ImportWizardViewModel> LoadAsync(
            DataTable table,
            FakeDebounceTimer? timer = null,
            FakeMessageService? messages = null)
        {
            var viewModel = CreateViewModel(new SwappableReader { Table = table }, timer: timer, messages: messages);
            await viewModel.LoadDataAsync();
            return viewModel;
        }

        private static ImportWizardViewModel CreateViewModel(
            SwappableReader reader,
            FieldDefinitionCollection? definitions = null,
            FakeDebounceTimer? timer = null,
            FakeMessageService? messages = null)
        {
            var viewModel = new ReaderViewModel(definitions ?? Definitions(), timer, messages, reader);
            viewModel.FileName = "datos.csv";
            return viewModel;
        }

        private static FieldDefinitionCollection Definitions()
        {
            var definitions = new FieldDefinitionCollection();
            definitions.Add("Nombre", displayName: "Nombre");
            definitions.Add("Edad", displayName: "Edad", fieldType: typeof(int));
            return definitions;
        }

        private static DataTable Table(params (string Name, string Age)[] rows)
        {
            var table = new DataTable();
            table.Columns.Add("Nombre", typeof(string));
            table.Columns.Add("Edad", typeof(string));
            foreach (var (name, age) in rows)
                table.Rows.Add(name, age);

            return table;
        }

        private sealed class SwappableReader : IDataSourceReader
        {
            public DataTable Table { get; set; } = new();

            public bool CanRead => true;

            public DataTable ReadData() => Table;

            public Task<DataTable> ReadDataAsync() => Task.FromResult(Table);
        }

        private sealed class ReaderViewModel(
            FieldDefinitionCollection definitions,
            IWizardDebounceTimer? timer,
            ISupportMessageService? messages,
            IDataSourceReader reader)
            : ImportWizardViewModel(definitions, debounceTimer: timer, messageService: messages)
        {
            protected override IDataSourceReader? CreateReader() => reader;
        }
    }
}
