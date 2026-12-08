using KUtilitiesCore.Data.ImportDefinition;
using KUtilitiesCore.Data.Wizard;
using KUtilitiesCore.Data.WPFTests.TestDoubles;
using System.Data;
using System.Runtime.CompilerServices;

namespace KUtilitiesCore.Data.WPFTests.Wizard;

[TestClass]
public class ImportWizardControllerRowDeletionTests
{
    [TestMethod]
    public void Load_TableWithPendingDeletedRows_ValidatesOnlyRemainingRows()
    {
        var table = CreateTable(("Ana", "abc"), ("Luis", "30"));
        table.AcceptChanges();
        table.Rows[0].Delete();
        using var controller = new ImportWizardController(CreateDefinitions());
        Exception? failure = null;
        controller.ValidationFailed += (_, e) => failure = e.Exception;

        var loaded = controller.Load(new FakeDataSourceReader(table));

        Assert.IsTrue(loaded);
        Assert.IsNull(failure);
        Assert.AreEqual(1, controller.ActiveRowCount);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.AreEqual(1, controller.ResultData!.Rows.Count);
        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "Pending deletion")]
    [DataRow(false, DisplayName = "Removed from table")]
    public void RowDeleted_InvalidRow_RevalidatesOnceWithRemainingRows(bool acceptChanges)
    {
        var table = CreateTable(("Ana", "abc"), ("Luis", "30"));
        if (acceptChanges)
        {
            table.AcceptChanges();
        }

        var timer = new FakeDebounceTimer();
        using var controller = Load(table, timer);
        var notifications = 0;
        controller.ErrorsChanged += (_, _) => notifications++;

        table.Rows[0].Delete();
        timer.Fire();

        Assert.AreEqual(1, timer.FireCount);
        Assert.AreEqual(1, notifications);
        Assert.AreEqual(ImportWizardController.DefaultDebounceIntervalMilliseconds, timer.LastIntervalMilliseconds);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.AreEqual(1, controller.ResultData!.Rows.Count);
        Assert.IsTrue(controller.CanImport);
    }

    [TestMethod]
    public void RowDeleted_SeveralRows_CoalesceIntoOneRevalidation()
    {
        var table = CreateTable(("Ana", "30"), ("Luis", "20"), ("Eva", "40"));
        table.AcceptChanges();
        var timer = new FakeDebounceTimer();
        using var controller = Load(table, timer);
        var notifications = 0;
        controller.ErrorsChanged += (_, _) => notifications++;

        table.Rows[0].Delete();
        table.Rows[1].Delete();
        timer.Fire();

        Assert.AreEqual(1, timer.FireCount);
        Assert.AreEqual(1, notifications);
        Assert.AreEqual(1, controller.ResultData!.Rows.Count);
    }

    [TestMethod]
    public void RowDeleted_AfterReset_DoesNotScheduleRevalidation()
    {
        var table = CreateTable(("Ana", "30"), ("Luis", "20"));
        var timer = new FakeDebounceTimer();
        using var controller = Load(table, timer);

        controller.Reset();
        table.Rows[0].Delete();

        Assert.IsFalse(timer.IsRunning);
    }

    [TestMethod]
    public void RowDeleted_OnPreviousTable_DoesNotScheduleRevalidation()
    {
        var previous = CreateTable(("Ana", "30"), ("Luis", "20"));
        var timer = new FakeDebounceTimer();
        using var controller = Load(previous, timer);

        controller.Load(new FakeDataSourceReader(CreateTable(("Eva", "40"))));
        previous.Rows[0].Delete();

        Assert.IsFalse(timer.IsRunning);
    }

    [TestMethod]
    public void RowDeleted_AfterDispose_DoesNotScheduleRevalidation()
    {
        var table = CreateTable(("Ana", "30"), ("Luis", "20"));
        var timer = new FakeDebounceTimer();
        var controller = Load(table, timer);

        controller.Dispose();
        table.Rows[0].Delete();

        Assert.IsFalse(timer.IsRunning);
    }

    [TestMethod]
    public void RowDeleted_AfterResetAndReloadingTheSameTable_SchedulesOnlyOnce()
    {
        var table = CreateTable(("Ana", "30"), ("Luis", "20"));
        var timer = new FakeDebounceTimer();
        using var controller = Load(table, timer);
        controller.Reset();
        controller.Load(new FakeDataSourceReader(table));
        var startsBefore = timer.StartCallCount;

        table.Rows[0].Delete();

        Assert.AreEqual(startsBefore + 1, timer.StartCallCount, "The table must be observed only once.");
    }

    [TestMethod]
    public void Dispose_TableOutlivingTheController_DoesNotKeepItAlive()
    {
        var table = CreateTable(("Ana", "30"));
        var controller = LoadAndDispose(table);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(controller.IsAlive, "The caller's table must not retain the disposed controller.");
        GC.KeepAlive(table);
    }

    [TestMethod]
    public void Load_TableWithAllRowsPendingDeletion_DoesNotValidate()
    {
        var table = CreateTable(("Ana", "abc"), ("Luis", "30"));
        table.AcceptChanges();
        table.Rows[0].Delete();
        table.Rows[1].Delete();
        using var controller = new ImportWizardController(CreateDefinitions());
        var notifications = 0;
        controller.ErrorsChanged += (_, _) => notifications++;

        var loaded = controller.Load(new FakeDataSourceReader(table));

        Assert.IsTrue(loaded);
        Assert.AreEqual(0, controller.ActiveRowCount);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.AreEqual(0, notifications);
        Assert.IsNull(controller.ResultData);
        Assert.IsFalse(controller.CanImport);
    }

    [TestMethod]
    public void ActiveRowCount_WithoutData_IsZero()
    {
        using var controller = new ImportWizardController(CreateDefinitions());

        Assert.AreEqual(0, controller.ActiveRowCount);
    }

    [TestMethod]
    [DataRow(true, "30", DisplayName = "Pending deletion")]
    [DataRow(false, "30", DisplayName = "Removed from table")]
    [DataRow(true, "abc", DisplayName = "With previous errors")]
    public void Debounce_WithoutActiveRows_ClearsResultAndErrorsAndNotifies(bool acceptChanges, string age)
    {
        var table = CreateTable(("Ana", age), ("Luis", age));
        if (acceptChanges)
        {
            table.AcceptChanges();
        }

        var timer = new FakeDebounceTimer();
        using var controller = Load(table, timer);
        var notifications = 0;
        controller.ErrorsChanged += (_, _) => notifications++;

        table.Rows[1].Delete();
        table.Rows[0].Delete();
        Assert.IsFalse(controller.CanImport);
        timer.Fire();

        Assert.AreEqual(0, controller.ActiveRowCount);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsNull(controller.ResultData);
        Assert.IsFalse(controller.CanImport);
        Assert.AreEqual(1, notifications);
    }

    [TestMethod]
    public void RowDeleted_RowWithErrors_RetiresItsErrorsBeforeRevalidation()
    {
        var table = CreateTable(("Ana", "abc"), ("Luis", "30"));
        table.AcceptChanges();
        var timer = new FakeDebounceTimer();
        using var controller = Load(table, timer);
        Assert.IsTrue(table.HasErrors, "Precondición: la fila inválida lleva marcas.");

        table.Rows[0].Delete();

        Assert.IsFalse(table.HasErrors, "La fila borrada no debe conservar marcas antes de la revalidación diferida.");
        timer.Fire();
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.AreEqual(1, controller.ResultData!.Rows.Count);
    }

    [TestMethod]
    public void RowDeleted_WithoutTimer_RetiresItsErrors()
    {
        var table = CreateTable(("Ana", "abc"), ("Luis", "30"));
        table.AcceptChanges();
        using var controller = new ImportWizardController(CreateDefinitions());
        controller.Load(new FakeDataSourceReader(table));
        Assert.IsTrue(table.HasErrors, "Precondición: la fila inválida lleva marcas.");

        table.Rows[0].Delete();

        Assert.IsFalse(table.HasErrors, "Sin temporizador la fila borrada también debe perder sus marcas.");
    }

    [TestMethod]
    public void RowDeleted_LastRowWithErrors_RetiresItsErrors()
    {
        var table = CreateTable(("Ana", "abc"));
        table.AcceptChanges();
        var timer = new FakeDebounceTimer();
        using var controller = Load(table, timer);
        Assert.IsTrue(table.HasErrors, "Precondición: la única fila lleva marcas.");

        table.Rows[0].Delete();

        Assert.IsFalse(table.HasErrors, "Al borrar la última fila con marcas no deben quedar marcas en la tabla.");
        timer.Fire();
        Assert.AreEqual(0, controller.ActiveRowCount);
        Assert.AreEqual(0, controller.RowErrors.Count);
        Assert.IsNull(controller.ResultData);
    }

    /// <summary>Aislado para que la pila del llamador no conserve el orquestador.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference LoadAndDispose(DataTable table)
    {
        var controller = Load(table, new FakeDebounceTimer());
        controller.Dispose();
        return new WeakReference(controller);
    }

    private static ImportWizardController Load(DataTable table, FakeDebounceTimer timer)
    {
        var controller = new ImportWizardController(CreateDefinitions(), debounceTimer: timer);
        controller.Load(new FakeDataSourceReader(table));
        return controller;
    }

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
