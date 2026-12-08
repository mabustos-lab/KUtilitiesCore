using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.WPF.Importer;
using KUtilitiesCore.Data.WPF.MessageService;
using KUtilitiesCore.Data.WPF.Properties;
using KUtilitiesCore.MVVM.MessageService;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Xml.Linq;

namespace KUtilitiesCore.Data.WPFTests.Localization
{
    /// <summary>
    /// Pruebas de las vistas: su XAML no contiene literales con palabras y, al
    /// instanciarlas, las etiquetas muestran el valor del recurso.
    /// </summary>
    [TestClass]
    public sealed class ViewTextsTests
    {
        private static readonly string[] TextAttributes = ["Title", "Header", "Content", "Text", "ToolTip"];

        [TestMethod]
        public void Xaml_VisibleTextAttributes_HaveNoWordLiterals()
        {
            var projectFolder = Path.Combine(FindRepositoryRoot(), "KUtilitiesCore.Data.WPF");
            var files = Directory.GetFiles(projectFolder, "*.xaml", SearchOption.AllDirectories);

            var literals = (
                from file in files
                from attribute in XDocument.Load(file).Descendants().Attributes()
                where TextAttributes.Contains(attribute.Name.LocalName)
                let value = attribute.Value
                where Regex.IsMatch(value, @"\p{L}{2,}")
                    && (!value.StartsWith('{') || value.Contains("StringFormat='"))
                select $"{Path.GetFileName(file)}: {attribute.Name.LocalName}=\"{value}\"").ToList();

            Assert.AreNotEqual(0, files.Length, "No se encontraron archivos XAML.");
            Assert.AreEqual(0, literals.Count, string.Join(Environment.NewLine, literals));
        }

        [TestMethod]
        public void CsvConfigControl_Labels_ComeFromResources() => RunOnSta(() =>
        {
            var texts = VisibleTexts(new CsvConfigControl());

            CollectionAssert.IsSubsetOf(
                new[]
                {
                    Strings.CsvConfig_DelimiterLabel, Strings.Common_HasHeaderCheckBox,
                    Strings.CsvConfig_TrimValuesCheckBox, Strings.CsvConfig_IgnoreEmptyLinesCheckBox
                },
                texts);
        });

        [TestMethod]
        public void ExcelConfigControl_Labels_ComeFromResources() => RunOnSta(() =>
        {
            var texts = VisibleTexts(new ExcelConfigControl());

            CollectionAssert.IsSubsetOf(
                new[]
                {
                    Strings.ExcelConfig_SheetLabel, Strings.Common_HasHeaderCheckBox,
                    Strings.ExcelConfig_StartRowLabel, Strings.ExcelConfig_EndRowLabel
                },
                texts);
        });

        [TestMethod]
        public void ImportWizardWindow_Labels_ComeFromResources() => RunOnSta(() =>
        {
            var definitions = new FieldDefinitionCollection();
            definitions.Add("Nombre", displayName: "Nombre");
            var window = new ImportWizardWindow(definitions);
            try
            {
                var texts = VisibleTexts(window);

                Assert.AreEqual(Strings.ImportWizard_WindowTitle, window.Title);
                CollectionAssert.IsSubsetOf(
                    new[]
                    {
                        Strings.ImportWizard_FileLabel, Strings.ImportWizard_LoadButton,
                        Strings.ImportWizard_MappingGroupHeader, Strings.ImportWizard_TargetFieldColumn,
                        Strings.ImportWizard_SourceColumnColumn, Strings.ImportWizard_PreviewTabHeader,
                        Strings.ImportWizard_ErrorsOnlyCheckBox, Strings.ImportWizard_ErrorsTabHeader,
                        Strings.ImportWizard_ImportButton, Strings.Common_CancelButton
                    },
                    texts);
                var footer = Descendants(window).OfType<TextBlock>()
                    .Select(t => BindingOperations.GetBinding(t, TextBlock.TextProperty))
                    .Single(b => b?.Path.Path == "LoadedRowCount")!;
                Assert.AreEqual(Strings.ImportWizard_LoadedRowsFormat, footer.StringFormat);
            }
            finally
            {
                window.Close();
            }
        });

        [TestMethod]
        public void MessageDialogWindow_Labels_ComeFromResources() => RunOnSta(() =>
        {
            var window = new MessageDialogWindow(MessageDialogModel.FromArgs(new MessageArgs { Message = "x" }));
            try
            {
                Assert.AreEqual(Strings.MessageDialog_DefaultTitle, window.Title);
                CollectionAssert.IsSubsetOf(
                    new[]
                    {
                        Strings.MessageDialog_DetailsHeader, Strings.Common_NoButton,
                        Strings.Common_YesButton, Strings.Common_AcceptButton
                    },
                    VisibleTexts(window));
            }
            finally
            {
                window.Close();
            }
        });

        private static List<string> VisibleTexts(DependencyObject root)
        {
            var texts = new List<string?>();
            foreach (var element in Descendants(root))
            {
                switch (element)
                {
                    case TextBlock textBlock:
                        texts.Add(textBlock.Text);
                        break;
                    case HeaderedContentControl headered:
                        texts.Add(headered.Header as string);
                        break;
                    case ContentControl content:
                        texts.Add(content.Content as string);
                        break;
                    case DataGrid grid:
                        texts.AddRange(grid.Columns.Select(c => c.Header as string));
                        break;
                }
            }

            return texts.OfType<string>().ToList();
        }

        private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                yield return child;
                foreach (var descendant in Descendants(child))
                    yield return descendant;
            }
        }

        private static string FindRepositoryRoot()
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "KUtilitiesCore.sln")))
                folder = folder.Parent;

            return folder?.FullName
                ?? throw new InvalidOperationException("No se encontro KUtilitiesCore.sln sobre la carpeta de pruebas.");
        }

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
