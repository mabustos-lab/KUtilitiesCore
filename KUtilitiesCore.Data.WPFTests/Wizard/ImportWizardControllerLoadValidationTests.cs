using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.Wizard;
using System.Data;

namespace KUtilitiesCore.Data.WPFTests.Wizard;

[TestClass]
public class ImportWizardControllerLoadValidationTests
{
    [TestMethod]
    public void Load_NonConvertibleValue_ExposesErrorsWithoutResult()
    {
        var table = CreateTable(("Ana", "abc"));
        using var controller = new ImportWizardController(CreateDefinitions());

        var loaded = controller.Load(Reader(table));

        Assert.IsTrue(loaded);
        Assert.AreEqual(1, controller.RowErrors.Count);
        Assert.IsTrue(table.Rows[0].HasErrors);
        Assert.AreEqual(true, table.Rows[0][ImportWizardController.HasErrorColumnName]);
        Assert.IsNull(controller.ResultData);
        Assert.IsFalse(controller.CanImport);
    }

    [TestMethod]
    public async Task LoadAsync_NonConvertibleValue_ExposesErrors()
    {
        using var controller = new ImportWizardController(CreateDefinitions());

        var loaded = await controller.LoadAsync(Reader(CreateTable(("Ana", "abc"))));

        Assert.IsTrue(loaded);
        Assert.AreEqual(1, controller.RowErrors.Count);
        Assert.IsFalse(controller.CanImport);
    }

    [TestMethod]
    public void Load_ValidData_MaterializesResultAndEnablesImport()
    {
        using var controller = new ImportWizardController(CreateDefinitions());

        controller.Load(Reader(CreateTable(("Ana", "30"))));

        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsNotNull(controller.ResultData);
        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    public void Load_UsesMappingBuiltWhenLoadCompletedIsRaised()
    {
        var table = CreateTable(("Ana", "30"));
        table.Columns["Edad"]!.ColumnName = "Anios";
        FieldDefinitionCollection? mapping = null;
        using var controller = new ImportWizardController(CreateDefinitions());
        controller.ActiveDefinitionsResolver = () => mapping ?? CreateDefinitions();
        controller.LoadCompleted += (_, _) =>
        {
            mapping = CreateDefinitions();
            mapping["Edad"].SourceColumnName = "Anios";
        };

        controller.Load(Reader(table));

        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    public void Load_ZeroRowsAfterErrors_ClearsErrorsWithoutValidating()
    {
        using var controller = new ImportWizardController(CreateDefinitions());
        controller.Load(Reader(CreateTable(("Ana", "abc"))));
        Assert.AreEqual(1, controller.RowErrors.Count);

        controller.Load(Reader(CreateTable()));

        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsNull(controller.ResultData);
        Assert.IsFalse(controller.CanImport);
    }

    [TestMethod]
    public void Debounce_OnZeroRowTable_DoesNotAddErrors()
    {
        var timer = new TestDoubles.FakeDebounceTimer();
        using var controller = new ImportWizardController(CreateDefinitions(), debounceTimer: timer);
        controller.Load(Reader(CreateTable()));

        controller.ScheduleSilentRevalidation();
        timer.Fire();

        Assert.AreEqual(0, controller.RowErrors.Count);
    }

    [TestMethod]
    public void Load_HundredThousandRows_ExposesOneErrorPerFailure()
    {
        var rows = Enumerable.Range(0, 100_000)
            .Select(i => ($"Nombre {i}", i % 10 == 0 ? "abc" : "30"))
            .ToArray();
        var loadThread = Environment.CurrentManagedThreadId;
        var validationThread = 0;
        using var controller = new ImportWizardController(CreateDefinitions());
        controller.ErrorsChanged += (_, _) => validationThread = Environment.CurrentManagedThreadId;

        controller.Load(Reader(CreateTable(rows)));

        Assert.AreEqual(10_000, controller.RowErrors.Count);
        Assert.AreEqual(loadThread, validationThread);
    }

    [TestMethod]
    public void Load_RequestedDuringInitialValidation_IsRejected()
    {
        using var controller = new ImportWizardController(CreateDefinitions());
        var secondReader = Reader(CreateTable(("Luis", "20")));
        bool? secondResult = null;
        var wasLoading = false;
        controller.ErrorsChanged += (_, _) =>
        {
            wasLoading = controller.IsLoading;
            secondResult = controller.Load(secondReader);
        };

        controller.Load(Reader(CreateTable(("Ana", "abc"))));

        Assert.IsTrue(wasLoading);
        Assert.IsFalse(secondResult);
        Assert.AreEqual(0, secondReader.ReadCalls);
        Assert.IsFalse(controller.IsLoading);
    }

    [TestMethod]
    public void CanImport_FollowsCorrectionOfTheLastError()
    {
        var table = CreateTable(("Ana", "abc"));
        using var controller = new ImportWizardController(CreateDefinitions());
        controller.Load(Reader(table));
        Assert.IsFalse(controller.CanImport);

        table.Rows[0]["Edad"] = "31";
        controller.Revalidate();

        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    public void CanImport_StaysFalse_WhenStaleDataRevalidatesWithoutErrors()
    {
        using var controller = new ImportWizardController(CreateDefinitions());
        controller.Load(Reader(CreateTable(("Ana", "30"))));
        controller.InvalidateData();

        controller.Revalidate();

        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsFalse(controller.CanImport);
    }

    [TestMethod]
    public void Load_RuleThrows_RaisesValidationFailedAndDisablesImport()
    {
        var failure = new InvalidOperationException("Rule failure.");
        var definitions = CreateDefinitions();
        definitions["Edad"].WithRules(rules => rules.Must<int>(_ => throw failure));
        using var controller = new ImportWizardController(definitions);
        Exception? reported = null;
        var loadFailed = false;
        controller.ValidationFailed += (_, e) => reported = e.Exception;
        controller.LoadFailed += (_, _) => loadFailed = true;

        var loaded = controller.Load(Reader(CreateTable(("Ana", "30"))));

        Assert.IsTrue(loaded);
        Assert.AreSame(failure, reported);
        Assert.IsFalse(loadFailed);
        Assert.IsNull(controller.ResultData);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsFalse(controller.CanImport);
        Assert.IsFalse(controller.IsLoading);
    }

    [TestMethod]
    public async Task LoadAsync_AfterValidationFailure_RecoversOnReload()
    {
        var shouldThrow = true;
        var definitions = CreateDefinitions();
        definitions["Edad"].WithRules(rules => rules.Must<int>(
            _ => shouldThrow ? throw new InvalidOperationException("Rule failure.") : true));
        using var controller = new ImportWizardController(definitions);
        await controller.LoadAsync(Reader(CreateTable(("Ana", "30"))));
        Assert.IsFalse(controller.CanImport);

        shouldThrow = false;
        await controller.LoadAsync(Reader(CreateTable(("Ana", "30"))));

        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    public void Load_CanImportIsFalseUntilTheDataIsValidated()
    {
        using var controller = new ImportWizardController(CreateDefinitions());
        bool? duringLoadCompleted = null;
        controller.LoadCompleted += (_, _) => duringLoadCompleted = controller.CanImport;

        controller.Load(Reader(CreateTable(("Ana", "30"))));

        Assert.AreEqual(false, duringLoadCompleted);
        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    public void Load_ValidationThrows_LeavesNoPartialMarks()
    {
        var definitions = CreateDefinitions();
        definitions["Edad"].WithRules(rules => rules.Must<int>(
            _ => throw new InvalidOperationException("Rule failure.")));
        var table = CreateTable(("Ana", "abc"), ("Luis", "30"));
        using var controller = new ImportWizardController(definitions);

        controller.Load(Reader(table));

        Assert.IsFalse(table.HasErrors);
        Assert.AreEqual(0, ImportWizardController.CreateErrorsOnlyView(table).Count);
    }

    [TestMethod]
    public void Revalidate_AfterValidationFailure_ReenablesImport()
    {
        var shouldThrow = true;
        var definitions = CreateDefinitions();
        definitions["Edad"].WithRules(rules => rules.Must<int>(
            _ => shouldThrow ? throw new InvalidOperationException("Rule failure.") : true));
        using var controller = new ImportWizardController(definitions);
        controller.Load(Reader(CreateTable(("Ana", "30"))));
        Assert.IsFalse(controller.CanImport);

        shouldThrow = false;
        controller.Revalidate();

        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    public void Load_OptionalFieldWithoutColumn_IsNotAnError()
    {
        var definitions = CreateDefinitions();
        definitions.Add("Nota", displayName: "Nota", allowNull: true);
        var table = CreateTable(("Ana", "30"));
        using var controller = new ImportWizardController(definitions);

        controller.Load(Reader(table));

        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsFalse(table.HasErrors);
        Assert.IsTrue(controller.CanImport);
    }

    private static TestDoubles.FakeDataSourceReader Reader(DataTable table) => new(table);

    private static FieldDefinitionCollection CreateDefinitions()
    {
        var definitions = new FieldDefinitionCollection();
        definitions.Add("Nombre", displayName: "Nombre");
        definitions.Add("Edad", displayName: "Edad", fieldType: typeof(int));
        return definitions;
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
