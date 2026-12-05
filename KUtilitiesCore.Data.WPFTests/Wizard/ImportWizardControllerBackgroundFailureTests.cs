using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.Wizard;
using KUtilitiesCore.Data.WPFTests.TestDoubles;
using System.Data;

namespace KUtilitiesCore.Data.WPFTests.Wizard;

[TestClass]
public class ImportWizardControllerBackgroundFailureTests
{
    private readonly InvalidOperationException _failure = new("Rule failure.");
    private readonly FakeDebounceTimer _timer = new();
    private readonly DataTable _table = CreateTable(("Ana", "abc"), ("Luis", "30"), ("Eva", "40"));
    private bool _shouldThrow;

    [TestMethod]
    public void Debounce_RuleThrows_ReportsBackgroundFailureWithoutPropagating()
    {
        _table.AcceptChanges();
        _table.Rows[2].Delete();
        using var controller = Load();
        var reported = new List<ValidationFailedEventArgs>();
        controller.ValidationFailed += (_, e) => reported.Add(e);

        FailInBackground(controller);

        Assert.AreEqual(1, reported.Count);
        Assert.AreSame(_failure, reported[0].Exception);
        Assert.IsTrue(reported[0].IsBackground);
        Assert.IsNull(controller.ResultData);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsFalse(_table.HasErrors);
        Assert.AreEqual(0, ImportWizardController.CreateErrorsOnlyView(_table).Count);
        Assert.IsFalse(controller.CanImport);
    }

    [TestMethod]
    public void Debounce_RuleThrowsAfterValidData_DisablesImport()
    {
        _table.Rows[0]["Edad"] = "20";
        using var controller = Load();
        Assert.IsTrue(controller.CanImport);

        FailInBackground(controller);

        Assert.IsNull(controller.ResultData);
        Assert.IsFalse(controller.CanImport);
    }

    [TestMethod]
    public void Debounce_AfterFailureIsFixed_ReenablesImport()
    {
        _table.Rows[0]["Edad"] = "20";
        using var controller = Load();
        FailInBackground(controller);

        _shouldThrow = false;
        controller.ScheduleSilentRevalidation();
        _timer.Fire();

        Assert.IsTrue(controller.CanImport);
        Assert.IsNotNull(controller.ResultData);
    }

    [TestMethod]
    public void Load_RuleThrows_ReportsFailureWithoutBackgroundMark()
    {
        _shouldThrow = true;
        bool? isBackground = null;
        using var controller = CreateController();
        controller.ValidationFailed += (_, e) => isBackground = e.IsBackground;

        controller.Load(new FakeDataSourceReader(_table));

        Assert.AreEqual(false, isBackground);
    }

    [TestMethod]
    public void ExplicitCalls_RuleThrows_PropagateToCaller()
    {
        using var controller = Load();
        var notified = false;
        controller.ValidationFailed += (_, _) => notified = true;
        _shouldThrow = true;

        Assert.AreSame(_failure, Assert.ThrowsExactly<InvalidOperationException>(() => controller.Revalidate()));
        Assert.AreSame(_failure, Assert.ThrowsExactly<InvalidOperationException>(() => controller.Import()));
        Assert.IsFalse(notified);
    }

    private ImportWizardController Load()
    {
        var controller = CreateController();
        controller.Load(new FakeDataSourceReader(_table));
        return controller;
    }

    private void FailInBackground(ImportWizardController controller)
    {
        _shouldThrow = true;
        controller.ScheduleSilentRevalidation();
        _timer.Fire();
    }

    private ImportWizardController CreateController()
    {
        var definitions = new FieldDefinitionCollection();
        definitions.Add("Nombre", displayName: "Nombre");
        definitions.Add("Edad", displayName: "Edad", fieldType: typeof(int));
        definitions["Edad"].WithRules(rules => rules.Must<int>(_ => _shouldThrow ? throw _failure : true));
        return new ImportWizardController(definitions, debounceTimer: _timer);
    }

    private static DataTable CreateTable(params (string Name, string Age)[] rows)
    {
        var table = new DataTable();
        table.Columns.Add("Nombre");
        table.Columns.Add("Edad");
        foreach (var (name, age) in rows)
        {
            table.Rows.Add(name, age);
        }

        return table;
    }
}
