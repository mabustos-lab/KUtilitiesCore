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
        private const string BackgroundFailure = "Error crítico en la importación. Haga clic o pulse Ctrl+D para ver el detalle.";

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

        [TestMethod]
        public async Task EditingWithAThrowingRule_ShowsStatusNoticeWithoutDialog()
        {
            var shouldThrow = false;
            var definitions = Definitions();
            definitions["Edad"].WithRules(rules => rules.Must<int>(
                _ => shouldThrow ? throw new InvalidOperationException("Rule failure.") : true));
            var table = Table(("Ana", "30"));
            var timer = new FakeDebounceTimer();
            var messages = new FakeMessageService();
            using var viewModel = CreateViewModel(new SwappableReader { Table = table }, definitions, timer, messages);
            await viewModel.LoadDataAsync();
            bool? lastNotified = null;
            viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ImportWizardViewModel.CanImport))
                    lastNotified = viewModel.CanImport;
            };
            shouldThrow = true;

            foreach (var age in new[] { "31", "32" })
            {
                table.Rows[0]["Edad"] = age;
                viewModel.ScheduleSilentRevalidation();
                timer.Fire();

                Assert.AreEqual(BackgroundFailure, viewModel.StatusMessage);
            }

            Assert.IsTrue(viewModel.HasErrorDetail);
            Assert.IsTrue(viewModel.ShowErrorDetailCommand.CanExecute(null));
            Assert.AreEqual(0, messages.ShowAsyncCalls, "A background failure must not open a dialog.");
            Assert.AreEqual(false, lastNotified);
            Assert.IsFalse(viewModel.ImportCommand.CanExecute(null));
        }

        [TestMethod]
        public async Task Revalidate_WithAThrowingRule_ShowsStatusNoticeWithoutDialog()
        {
            var shouldThrow = false;
            var definitions = Definitions();
            definitions["Edad"].WithRules(rules => rules.Must<int>(
                _ => shouldThrow ? throw new InvalidOperationException("Rule failure.") : true));
            var messages = new FakeMessageService();
            using var viewModel = CreateViewModel(
                new SwappableReader { Table = Table(("Ana", "30")) }, definitions, messages: messages);
            await viewModel.LoadDataAsync();
            shouldThrow = true;

            viewModel.Revalidate();

            Assert.AreEqual(0, messages.ShowAsyncCalls, "A silent revalidation must not open a dialog.");
            Assert.IsTrue(viewModel.HasErrorDetail);
            Assert.AreEqual(BackgroundFailure, viewModel.StatusMessage);
            Assert.IsFalse(viewModel.ImportCommand.CanExecute(null));
        }

        [TestMethod]
        public async Task Revalidate_WithAThrowingSubscriber_PropagatesWithoutCriticalNotice()
        {
            var table = Table(("Ana", "30"));
            var messages = new FakeMessageService();
            using var viewModel = await LoadAsync(table, messages: messages);
            table.Rows[0]["Edad"] = "abc";
            void Throw(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(ImportWizardViewModel.StatusMessage))
                    throw new NotSupportedException("Subscriber failure.");
            }

            viewModel.PropertyChanged += Throw;
            Assert.ThrowsExactly<NotSupportedException>(viewModel.Revalidate);
            viewModel.PropertyChanged -= Throw;

            Assert.AreEqual(0, messages.ShowAsyncCalls);
            Assert.IsFalse(viewModel.HasErrorDetail);
            Assert.AreEqual(OneError, viewModel.StatusMessage);
        }

        [TestMethod]
        [DataRow(true, DisplayName = "Excel: accepted rows")]
        [DataRow(false, DisplayName = "CSV: added rows")]
        public async Task DeletingTheRowWithErrors_EnablesImportWithoutThatRow(bool acceptChanges)
        {
            var table = Table(("Ana", "30"), ("Luis", "abc"));
            if (acceptChanges)
                table.AcceptChanges();

            var timer = new FakeDebounceTimer();
            using var viewModel = await LoadAsync(table, timer: timer);

            viewModel.LoadedDataView![1].Delete();
            timer.Fire();

            Assert.AreEqual(0, viewModel.RowErrors.Count);
            Assert.AreEqual(string.Empty, viewModel.StatusMessage);
            Assert.IsTrue(viewModel.ImportCommand.CanExecute(null));
            Assert.AreEqual(1, viewModel.ResultData!.Rows.Count);
        }

        [TestMethod]
        [DataRow(true, DisplayName = "Excel: accepted rows")]
        [DataRow(false, DisplayName = "CSV: added rows")]
        public async Task DeletingAllRows_ShowsNoRowsNoticeAndImportWarns(bool acceptChanges)
        {
            var table = Table(("Ana", "abc"));
            if (acceptChanges)
                table.AcceptChanges();

            var timer = new FakeDebounceTimer();
            var messages = new FakeMessageService();
            using var viewModel = await LoadAsync(table, timer: timer, messages: messages);

            viewModel.LoadedDataView![0].Delete();
            timer.Fire();

            Assert.AreEqual(Strings.ImportWizard_NoRowsMessage, viewModel.StatusMessage);
            Assert.IsFalse(viewModel.ImportCommand.CanExecute(null));

            viewModel.ImportData();

            Assert.AreEqual(Strings.ImportWizard_NoRowsMessage, messages.LastMessage?.Message);
            Assert.AreEqual(MessageType.Warning, messages.LastMessage?.MessageType);
        }

        [TestMethod]
        public async Task ShowErrorDetail_AfterSeveralBackgroundFailures_OpensTheLastOne()
        {
            var failure = string.Empty;
            var definitions = Definitions();
            definitions["Edad"].WithRules(rules => rules.Must<int>(
                _ => failure.Length > 0 ? throw new InvalidOperationException(failure) : true));
            var table = Table(("Ana", "30"));
            var timer = new FakeDebounceTimer();
            var messages = new FakeMessageService();
            using var viewModel = CreateViewModel(new SwappableReader { Table = table }, definitions, timer, messages);
            await viewModel.LoadDataAsync();
            foreach (var (age, message) in new[] { ("31", "First failure."), ("32", "Second failure.") })
            {
                failure = message;
                table.Rows[0]["Edad"] = age;
                viewModel.ScheduleSilentRevalidation();
                timer.Fire();
            }

            viewModel.ShowErrorDetailCommand.Execute(null);

            Assert.AreEqual(1, messages.ShowAsyncCalls);
            Assert.AreEqual("Second failure.", messages.LastMessage!.Message);
            Assert.AreEqual(Strings.ImportWizard_CriticalErrorCaption, messages.LastMessage.Caption);
            Assert.AreEqual(MessageType.Error, messages.LastMessage.MessageType);
            Assert.AreEqual(BackgroundFailure, viewModel.StatusMessage, "The notice stays after reading the detail.");
        }

        [TestMethod]
        [DataRow("recovery", DisplayName = "Successful revalidation")]
        [DataRow("reload", DisplayName = "Reload")]
        [DataRow("failed reload", DisplayName = "Reload that cannot be read")]
        [DataRow("failed load validation", DisplayName = "Reload whose validation throws")]
        [DataRow("cleared file", DisplayName = "File removed")]
        public async Task BackgroundFailureDetail_IsForgottenWhenAnotherStateReplacesTheNotice(string replacement)
        {
            var shouldThrow = false;
            var definitions = Definitions();
            definitions["Edad"].WithRules(rules => rules.Must<int>(
                _ => shouldThrow ? throw new InvalidOperationException("Rule failure.") : true));
            var table = Table(("Ana", "30"));
            var reader = new SwappableReader { Table = table };
            var timer = new FakeDebounceTimer();
            using var viewModel = CreateViewModel(reader, definitions, timer, new FakeMessageService());
            await viewModel.LoadDataAsync();
            shouldThrow = true;
            table.Rows[0]["Edad"] = "31";
            viewModel.ScheduleSilentRevalidation();
            timer.Fire();
            Assert.IsTrue(viewModel.HasErrorDetail);
            bool? notified = null;
            viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ImportWizardViewModel.HasErrorDetail))
                    notified = viewModel.HasErrorDetail;
            };

            switch (replacement)
            {
                case "recovery":
                    shouldThrow = false;
                    table.Rows[0]["Edad"] = "32";
                    viewModel.ScheduleSilentRevalidation();
                    timer.Fire();
                    break;
                case "reload":
                    shouldThrow = false;
                    reader.Table = Table(("Eva", "20"));
                    await viewModel.LoadDataAsync();
                    break;
                case "failed reload":
                    reader.Failure = new IOException("Cannot read.");
                    await viewModel.LoadDataAsync();
                    break;
                case "failed load validation":
                    reader.Table = Table(("Eva", "20"));
                    await viewModel.LoadDataAsync();
                    break;
                default:
                    viewModel.FileName = string.Empty;
                    break;
            }

            Assert.IsFalse(viewModel.HasErrorDetail);
            Assert.IsFalse(viewModel.ShowErrorDetailCommand.CanExecute(null));
            Assert.AreNotEqual(BackgroundFailure, viewModel.StatusMessage);
            Assert.AreEqual(false, notified);
        }

        [TestMethod]
        public async Task LoadDataAsync_WithAThrowingSubscriber_PropagatesInsteadOfReportingAReadError()
        {
            var messages = new FakeMessageService();
            using var viewModel = CreateViewModel(new SwappableReader { Table = Table(("Ana", "abc")) }, messages: messages);
            ThrowOnceOnStatusMessage(viewModel);

            await Assert.ThrowsExactlyAsync<NotSupportedException>(viewModel.LoadDataAsync);

            Assert.AreEqual(0, messages.ShowAsyncCalls);
            Assert.AreNotEqual(Strings.ImportWizard_ReadErrorMessage, viewModel.StatusMessage);
            Assert.IsTrue(viewModel.CanLoadData(), "No load must remain in progress.");
        }

        [TestMethod]
        public async Task LoadDataAsync_WhenTheReaderCannotBeCreated_ReportsAReadError()
        {
            var messages = new FakeMessageService();
            using var viewModel = new UnreadableViewModel(Definitions(), messages) { FileName = "datos.csv" };

            await viewModel.LoadDataAsync();

            Assert.AreEqual(1, messages.ShowAsyncCalls);
            Assert.AreEqual(Strings.ImportWizard_ReadErrorMessage, viewModel.StatusMessage);
            Assert.IsTrue(viewModel.CanLoadData(), "No load must remain in progress.");
        }

        [TestMethod]
        public void LoadDataCommand_WithAThrowingSubscriber_ReachesTheUiContext()
        {
            using var viewModel = CreateViewModel(new SwappableReader { Table = Table(("Ana", "abc")) });
            ThrowOnceOnStatusMessage(viewModel);
            var context = new CapturingContext();
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                viewModel.LoadDataCommand.Execute(null);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            Assert.IsInstanceOfType<NotSupportedException>(context.Failure);
        }

        private static void ThrowOnceOnStatusMessage(ImportWizardViewModel viewModel)
        {
            var thrown = false;
            viewModel.PropertyChanged += (_, e) =>
            {
                if (thrown || e.PropertyName != nameof(ImportWizardViewModel.StatusMessage))
                    return;

                thrown = true;
                throw new NotSupportedException("Subscriber failure.");
            };
        }

        private sealed class CapturingContext : SynchronizationContext
        {
            public Exception? Failure { get; private set; }

            public override void Post(SendOrPostCallback d, object? state)
            {
                try
                {
                    d(state);
                }
                catch (Exception ex)
                {
                    Failure = ex;
                }
            }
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

            public Exception? Failure { get; set; }

            public bool CanRead => true;

            public DataTable ReadData() => Failure is null ? Table : throw Failure;

            public Task<DataTable> ReadDataAsync()
                => Failure is null ? Task.FromResult(Table) : Task.FromException<DataTable>(Failure);
        }

        private sealed class UnreadableViewModel(FieldDefinitionCollection definitions, ISupportMessageService messages)
            : ImportWizardViewModel(definitions, messageService: messages)
        {
            protected override IDataSourceReader? CreateReader() => throw new IOException("Cannot open.");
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
