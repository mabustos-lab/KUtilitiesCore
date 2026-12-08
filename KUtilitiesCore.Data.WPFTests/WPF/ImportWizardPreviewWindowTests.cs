using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.WPF.Importer;
using KUtilitiesCore.Data.WPFTests.TestDoubles;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace KUtilitiesCore.Data.WPFTests.WPF
{
    /// <summary>
    /// Pruebas de la ventana mostrada fuera de pantalla: señalización de la vista previa
    /// tras la carga (celda, número e icono de fila) e indicador de espera.
    /// </summary>
    [TestClass]
    public sealed class ImportWizardPreviewWindowTests
    {
        [TestMethod]
        public void Load_MarksCellsAndShowsRowNumberWithErrorIcon() => RunWithWindow((window, preview) =>
        {
            var valid = Row(preview, 0);
            var invalid = Row(preview, 1);

            CollectionAssert.AreEqual(new[] { "1" }, HeaderTexts(valid));
            CollectionAssert.AreEqual(new[] { "2", "⚠" }, HeaderTexts(invalid));
            var icon = ((Panel)invalid.Header).Children.OfType<TextBlock>().Last();
            StringAssert.StartsWith((string)icon.ToolTip, "Edad: ");
            var cell = (DataGridCell)preview.Columns[1].GetCellContent(invalid)!.Parent;
            Assert.AreEqual(Brushes.Red, cell.BorderBrush);
        });

        [TestMethod]
        public void ErrorsOnlyFilter_KeepsTheOriginalRowNumber() => RunWithWindow((window, preview) =>
        {
            window.ViewModel.ShowErrorsOnly = true;
            Pump();

            Assert.AreEqual(1, preview.Items.Count);
            CollectionAssert.AreEqual(new[] { "2", "⚠" }, HeaderTexts(Row(preview, 0)));
        });

        [TestMethod]
        public void Correction_RemovesTheIconAndKeepsTheNumber() => RunWithWindow((window, preview) =>
        {
            window.ViewModel.LoadedDataView!.Table!.Rows[1]["Edad"] = "30";
            window.ViewModel.Revalidate();
            Pump();

            CollectionAssert.AreEqual(new[] { "2" }, HeaderTexts(Row(preview, 1)));
        });

        [TestMethod]
        public void WaitCursor_IsSetWhileLoadingAndRemovedAfterwards()
        {
            Cursor? duringLoad = null;
            Cursor? afterLoad = Cursors.Wait;
            RunWithWindow(
                (window, _) => afterLoad = window.Cursor,
                window => window.ViewModel.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(ImportWizardViewModel.RowErrors))
                        duringLoad = window.Cursor;
                });

            Assert.AreEqual(Cursors.Wait, duringLoad);
            Assert.IsNull(afterLoad);
        }

        [TestMethod]
        public void MappingSelection_RevalidatesWithoutLeavingTheRow() => RunWithWindow(
            (window, _) =>
            {
                Assert.IsFalse(window.ViewModel.CanImport, "El campo sin columna debe impedir importar.");
                var combo = Descendants<ComboBox>(window)
                    .Single(c => c.DataContext is FieldMappingItem { FieldName: "Edad" });

                combo.SelectedItem = "Anios";
                PumpFor(TimeSpan.FromSeconds(1));

                Assert.AreEqual(0, window.ViewModel.RowErrors.Count);
                Assert.IsTrue(window.ViewModel.CanImport);
            },
            content: "Nombre,Anios\r\nAna,30\r\nLuis,25\r\n");

        [TestMethod]
        public void ErrorList_NumbersRowsFromOneAndDashesGeneralFailures() => RunWithWindow(
            (window, preview) =>
            {
                Descendants<TabControl>(window).Single().SelectedIndex = 1;
                Pump();
                var errors = Descendants<DataGrid>(window)
                    .Single(g => ReferenceEquals(g.ItemsSource, window.ViewModel.RowErrors));

                var numbers = errors.Items.Cast<object>()
                    .Select(item => ((TextBlock)errors.Columns[0].GetCellContent(item)!).Text)
                    .ToArray();

                CollectionAssert.AreEquivalent(new[] { "-", "1", "2" }, numbers);
            },
            content: "Nombre,Anios\r\nAna,30\r\nLuis,25\r\n");

        [TestMethod]
        public void WaitCursor_IsRemovedBeforeShowingAFailedLoad()
        {
            var messages = new FakeMessageService();
            Cursor? whileShowing = Cursors.Wait;
            var shown = false;

            RunWithWindow(
                (window, _) => Assert.IsNull(window.Cursor),
                window =>
                {
                    messages.OnShow = () =>
                    {
                        shown = true;
                        whileShowing = window.Cursor;
                    };
                    window.FileName = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.csv");
                },
                messages: messages);

            Assert.IsTrue(shown, "The failed load must be reported.");
            Assert.IsNull(whileShowing);
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Full preview")]
        [DataRow(true, DisplayName = "Errors only")]
        public void DeleteCommand_RemovesTheInvalidRowAndRevalidates(bool errorsOnly) => RunWithWindow((window, preview) =>
        {
            window.ViewModel.ShowErrorsOnly = errorsOnly;
            Pump();
            preview.SelectedIndex = errorsOnly ? 0 : 1;

            DataGrid.DeleteCommand.Execute(null, preview);
            PumpFor(TimeSpan.FromSeconds(1));

            Assert.AreEqual(0, window.ViewModel.RowErrors.Count);
            Assert.IsTrue(window.ViewModel.CanImport);
            Assert.AreEqual(errorsOnly ? 0 : 1, preview.Items.Count);
            Assert.AreEqual(1, window.ViewModel.ResultData!.Rows.Count);
        });

        [TestMethod]
        public void StatusNotice_BecomesALinkOnlyAfterABackgroundFailure()
        {
            var shouldThrow = false;
            var messages = new FakeMessageService();

            RunWithWindow(
                (window, _) =>
                {
                    var link = (Hyperlink)window.FindName("lnkStatus");
                    var linkText = (TextBlock)window.FindName("txtStatusLink");
                    var plainText = (TextBlock)window.FindName("txtStatus");
                    Assert.AreEqual(Visibility.Collapsed, linkText.Visibility);
                    Assert.AreEqual(Visibility.Visible, plainText.Visibility);
                    shouldThrow = true;

                    window.ViewModel.LoadedDataView!.Table!.Rows[0]["Edad"] = "31";
                    window.ViewModel.ScheduleSilentRevalidation();
                    PumpFor(TimeSpan.FromSeconds(1));

                    Assert.AreEqual(Visibility.Visible, linkText.Visibility);
                    Assert.AreEqual(Visibility.Collapsed, plainText.Visibility);
                    Assert.AreEqual(window.ViewModel.StatusMessage, ((Run)link.Inlines.FirstInline).Text);
                    Assert.AreSame(window.ViewModel.ShowErrorDetailCommand, link.Command);
                    Assert.AreEqual(0, messages.ShowAsyncCalls);

                    link.DoClick();
                    Pump();

                    Assert.AreEqual("Rule failure.", messages.LastMessage?.Message);
                },
                content: "Nombre,Edad\r\nAna,30\r\n",
                messages: messages,
                configure: definitions => definitions["Edad"].WithRules(rules => rules.Must<int>(
                    _ => shouldThrow ? throw new InvalidOperationException("Rule failure.") : true)));
        }

        [TestMethod]
        public void ControlD_IsBoundToTheErrorDetailCommand() => RunWithWindow((window, _) =>
        {
            var binding = window.InputBindings.OfType<KeyBinding>()
                .Single(b => b.Key == Key.D && b.Modifiers == ModifierKeys.Control);

            Assert.AreSame(window.ViewModel.ShowErrorDetailCommand, binding.Command);
            Assert.IsFalse(binding.Command.CanExecute(null), "Without a background failure the key does nothing.");
        });

        private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T match)
                    yield return match;
                foreach (var nested in Descendants<T>(child))
                    yield return nested;
            }
        }

        private static void PumpFor(TimeSpan duration)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = duration };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                frame.Continue = false;
            };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static DataGridRow Row(DataGrid grid, int index)
            => (DataGridRow)grid.ItemContainerGenerator.ContainerFromIndex(index);

        private static string[] HeaderTexts(DataGridRow row)
            => ((Panel)row.Header).Children.OfType<TextBlock>().Select(t => t.Text).ToArray();

        private static void Pump()
            => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

        private static void RunWithWindow(
            Action<ImportWizardWindow, DataGrid> assert,
            Action<ImportWizardWindow>? beforeLoad = null,
            string content = "Nombre,Edad\r\nAna,30\r\nLuis,abc\r\n",
            FakeMessageService? messages = null,
            Action<FieldDefinitionCollection>? configure = null) => RunOnSta(() =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            var path = Path.Combine(Path.GetTempPath(), $"wizard-{Guid.NewGuid():N}.csv");
            File.WriteAllText(path, content);
            var definitions = new FieldDefinitionCollection();
            definitions.Add("Nombre", displayName: "Nombre");
            definitions.Add("Edad", displayName: "Edad", fieldType: typeof(int));
            configure?.Invoke(definitions);
            var window = new ImportWizardWindow(definitions, messageService: messages ?? new FakeMessageService())
            {
                Left = -10000,
                Top = -10000,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            try
            {
                window.Show();
                window.FileName = path;
                beforeLoad?.Invoke(window);

                var load = window.ViewModel.LoadDataAsync();
                var frame = new DispatcherFrame();
                load.ContinueWith(_ => frame.Continue = false, TaskScheduler.FromCurrentSynchronizationContext());
                Dispatcher.PushFrame(frame);
                load.GetAwaiter().GetResult();
                Pump();

                assert(window, (DataGrid)window.FindName("dgvPreview"));
            }
            finally
            {
                window.Close();
                File.Delete(path);
            }
        });

        private static void RunOnSta(Action action)
        {
            ExceptionDispatchInfo? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    failure = ExceptionDispatchInfo.Capture(ex);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            failure?.Throw();
        }
    }
}
