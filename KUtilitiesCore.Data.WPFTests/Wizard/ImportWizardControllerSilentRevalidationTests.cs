using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.Wizard;
using KUtilitiesCore.Data.WPFTests.TestDoubles;
using System.Data;

namespace KUtilitiesCore.Data.WPFTests.Wizard;

[TestClass]
public class ImportWizardControllerSilentRevalidationTests
{
    private readonly InvalidOperationException _ruleFailure = new("Rule failure.");
    private readonly InvalidOperationException _subscriberFailure = new("Subscriber failure.");
    private readonly FakeDebounceTimer _timer = new();
    private bool _ruleThrows;

    [TestMethod]
    public void RevalidateSilently_ValidData_ReturnsTrueWithResultAndNotifies()
    {
        using var controller = Load(CreateTable(("Ana", "30"), ("Luis", "20")));
        var notifications = 0;
        controller.ErrorsChanged += (_, _) => notifications++;

        var isValid = controller.RevalidateSilently();

        Assert.IsTrue(isValid);
        Assert.IsNotNull(controller.ResultData);
        Assert.AreEqual(1, notifications);
        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    public void RevalidateSilently_RuleThrows_DoesNotPropagateAndReportsBackgroundFailure()
    {
        var table = CreateTable(("Ana", "30"), ("Luis", "20"));
        using var controller = Load(table);
        ValidationFailedEventArgs? reported = null;
        controller.ValidationFailed += (_, e) => reported = e;
        _ruleThrows = true;

        var isValid = controller.RevalidateSilently();

        Assert.IsFalse(isValid);
        Assert.IsNotNull(reported);
        Assert.AreSame(_ruleFailure, reported.Exception);
        Assert.IsTrue(reported.IsBackground);
        Assert.IsNull(controller.ResultData);
        Assert.IsFalse(table.HasErrors);
        Assert.IsFalse(controller.CanImport);
    }

    [TestMethod]
    public void RevalidateSilently_PendingDeferredRevalidation_IsCancelledAndValidatesOnce()
    {
        var table = CreateTable(("Ana", "30"), ("Luis", "20"), ("Eva", "40"));
        table.AcceptChanges();
        using var controller = Load(table);
        var notifications = 0;
        controller.ErrorsChanged += (_, _) => notifications++;
        table.Rows[0].Delete();
        Assert.IsTrue(_timer.IsRunning, "Precondición: hay una revalidación diferida pendiente.");

        controller.RevalidateSilently();

        Assert.IsFalse(_timer.IsRunning);
        Assert.AreEqual(1, notifications);
    }

    [TestMethod]
    public void RevalidateSilently_AllRowsDeleted_ReturnsFalseAndNotifies()
    {
        var table = CreateTable(("Ana", "30"), ("Luis", "20"));
        table.AcceptChanges();
        using var controller = Load(table);
        table.Rows[0].Delete();
        table.Rows[1].Delete();
        var notifications = 0;
        controller.ErrorsChanged += (_, _) => notifications++;

        var isValid = controller.RevalidateSilently();

        Assert.IsFalse(isValid);
        Assert.IsNull(controller.ResultData);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsFalse(controller.CanImport);
        Assert.AreEqual(1, notifications);
    }

    [TestMethod]
    public void RevalidateSilently_WithoutLoadedData_ReturnsFalseWithoutEvents()
    {
        using var controller = CreateController();
        var events = 0;
        controller.ErrorsChanged += (_, _) => events++;
        controller.ValidationFailed += (_, _) => events++;

        var isValid = controller.RevalidateSilently();

        Assert.IsFalse(isValid);
        Assert.AreEqual(0, events);
    }

    [TestMethod]
    public void RevalidateSilently_ErrorsSubscriberThrows_PropagatesToCaller()
    {
        using var controller = Load(CreateTable(("Ana", "30"), ("Luis", "20")));
        controller.ErrorsChanged += (_, _) => throw _subscriberFailure;

        Assert.AreSame(
            _subscriberFailure,
            Assert.ThrowsExactly<InvalidOperationException>(() => controller.RevalidateSilently()));
        Assert.IsNotNull(controller.ResultData);
        Assert.IsTrue(controller.CanImport);
    }

    private ImportWizardController Load(DataTable table)
    {
        var controller = CreateController();
        controller.Load(new FakeDataSourceReader(table));
        return controller;
    }

    private ImportWizardController CreateController()
    {
        var definitions = new FieldDefinitionCollection();
        definitions.Add("Nombre", displayName: "Nombre");
        definitions.Add("Edad", displayName: "Edad", fieldType: typeof(int));
        definitions["Edad"].WithRules(rules => rules.Must<int>(_ => _ruleThrows ? throw _ruleFailure : true));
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
