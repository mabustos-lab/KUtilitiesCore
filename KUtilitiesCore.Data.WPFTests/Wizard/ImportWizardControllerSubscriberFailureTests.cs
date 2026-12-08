using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.Wizard;
using KUtilitiesCore.Data.WPFTests.TestDoubles;
using System.Data;

namespace KUtilitiesCore.Data.WPFTests.Wizard;

[TestClass]
public class ImportWizardControllerSubscriberFailureTests
{
    private readonly InvalidOperationException _subscriberFailure = new("Subscriber failure.");
    private readonly InvalidOperationException _ruleFailure = new("Rule failure.");
    private readonly FakeDebounceTimer _timer = new();
    private bool _ruleThrows;

    [TestMethod]
    public void Debounce_ErrorsSubscriberThrows_PropagatesFromTimerWithCompletedState()
    {
        var table = CreateTable(("Ana", "30"), ("Luis", "20"), ("Eva", "40"));
        table.AcceptChanges();
        using var controller = Load(table);
        var validationFailures = 0;
        controller.ValidationFailed += (_, _) => validationFailures++;
        controller.ErrorsChanged += (_, _) => throw _subscriberFailure;
        table.Rows[2].Delete();

        Assert.AreSame(_subscriberFailure, Assert.ThrowsExactly<InvalidOperationException>(() => _timer.Fire()));
        Assert.AreEqual(0, validationFailures, "Un suscriptor que lanza no es un fallo de validación.");
        Assert.IsNotNull(controller.ResultData);
        Assert.AreEqual(2, controller.ResultData.Rows.Count);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    public void Load_ErrorsSubscriberThrows_PropagatesFromLoadWithCompletedState()
    {
        using var controller = CreateController();
        controller.ErrorsChanged += (_, _) => throw _subscriberFailure;
        var loadFailures = 0;
        var validationFailures = 0;
        controller.LoadFailed += (_, _) => loadFailures++;
        controller.ValidationFailed += (_, _) => validationFailures++;

        Assert.AreSame(
            _subscriberFailure,
            Assert.ThrowsExactly<InvalidOperationException>(
                () => controller.Load(new FakeDataSourceReader(CreateTable(("Ana", "30"), ("Luis", "20"))))));

        Assert.AreEqual(0, loadFailures);
        Assert.AreEqual(0, validationFailures);
        Assert.IsFalse(controller.IsLoading);
        Assert.IsNotNull(controller.ResultData);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    public void Debounce_RuleThrowsAndFailureSubscriberThrows_PropagatesWithFailedState()
    {
        var table = CreateTable(("Ana", "20"), ("Luis", "30"), ("Eva", "40"));
        table.AcceptChanges();
        using var controller = Load(table);
        controller.ValidationFailed += (_, _) => throw _subscriberFailure;
        _ruleThrows = true;
        table.Rows[2].Delete();

        Assert.AreSame(_subscriberFailure, Assert.ThrowsExactly<InvalidOperationException>(() => _timer.Fire()));
        Assert.IsNull(controller.ResultData);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsFalse(table.HasErrors);
        Assert.IsFalse(controller.CanImport);
    }

    [TestMethod]
    public void Load_LoadCompletedSubscriberThrows_PropagatesWithoutLoadFailed()
    {
        using var controller = CreateController();
        controller.LoadCompleted += (_, _) => throw _subscriberFailure;
        var loadFailures = 0;
        controller.LoadFailed += (_, _) => loadFailures++;

        Assert.AreSame(
            _subscriberFailure,
            Assert.ThrowsExactly<InvalidOperationException>(
                () => controller.Load(new FakeDataSourceReader(CreateTable(("Ana", "30"))))));

        Assert.AreEqual(0, loadFailures);
        Assert.IsFalse(controller.IsLoading);
    }

    [TestMethod]
    public void Reload_WithPreviousErrorsAndThrowingSubscriber_PropagatesWithCompletedState()
    {
        using var controller = Load(CreateTable(("Ana", "abc")));
        var loadCompletions = 0;
        controller.LoadCompleted += (_, _) => loadCompletions++;
        controller.ErrorsChanged += (_, _) => throw _subscriberFailure;
        var table = CreateTable(("Ana", "30"), ("Luis", "20"));

        Assert.AreSame(
            _subscriberFailure,
            Assert.ThrowsExactly<InvalidOperationException>(() => controller.Load(new FakeDataSourceReader(table))));

        Assert.AreEqual(1, loadCompletions);
        Assert.AreSame(table, controller.LoadedDataView?.Table);
        Assert.IsNotNull(controller.ResultData);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    public async Task ReloadAsync_WithPreviousErrorsAndThrowingSubscriber_PropagatesWithCompletedState()
    {
        using var controller = Load(CreateTable(("Ana", "abc")));
        var loadCompletions = 0;
        controller.LoadCompleted += (_, _) => loadCompletions++;
        controller.ErrorsChanged += (_, _) => throw _subscriberFailure;
        var table = CreateTable(("Ana", "30"), ("Luis", "20"));

        Assert.AreSame(
            _subscriberFailure,
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => controller.LoadAsync(new FakeDataSourceReader(table))));

        Assert.AreEqual(1, loadCompletions);
        Assert.IsFalse(controller.IsLoading);
        Assert.IsNotNull(controller.ResultData);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Reload_WithPreviousErrorsAndNoCompletedValidation_NotifiesTheClearedErrorsOnce(bool ruleThrows)
    {
        using var controller = Load(CreateTable(("Ana", "abc")));
        var notifications = 0;
        controller.ErrorsChanged += (_, _) => notifications++;
        _ruleThrows = ruleThrows;
        var table = ruleThrows ? CreateTable(("Ana", "30")) : CreateTable();

        controller.Load(new FakeDataSourceReader(table));

        Assert.AreEqual(1, notifications);
        Assert.AreEqual(0, controller.RowErrors.Count);
    }

    [TestMethod]
    public void Revalidate_ErrorsSubscriberThrows_PropagatesToCallerWithCompletedState()
    {
        using var controller = Load(CreateTable(("Ana", "30"), ("Luis", "20")));
        controller.ErrorsChanged += (_, _) => throw _subscriberFailure;

        Assert.AreSame(_subscriberFailure, Assert.ThrowsExactly<InvalidOperationException>(() => controller.Revalidate()));
        Assert.IsNotNull(controller.ResultData);
        Assert.AreEqual(0, controller.RowErrors.Count);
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
