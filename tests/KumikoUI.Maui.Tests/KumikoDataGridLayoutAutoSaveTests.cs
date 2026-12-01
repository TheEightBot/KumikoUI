using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// The MAUI grid's automatic layout save and restore (#411): the properties reach the Core logic, the layout is restored
/// when the handler connects and saved after the delay, on unload and on request, and a failing store is reported through
/// <see cref="KumikoDataGrid.LayoutStateError"/>. The debounce, the ordering and the failure rules are tested in
/// Core (<c>KumikoLayoutAutoSaveTests</c>); the timers here are the test dispatcher's, fired by hand.
/// </summary>
public class KumikoDataGridLayoutAutoSaveTests
{
    private sealed record Person(string Name, int Age);

    private sealed class DictionaryStore : IKumikoLayoutStore
    {
        public readonly Dictionary<string, string> Data = new();
        public readonly List<string> Loads = new();
        public int Saves;
        public Exception? SaveException;

        public ValueTask<string?> LoadAsync(string key, CancellationToken cancellationToken)
        {
            Loads.Add(key);
            return new ValueTask<string?>(Data.GetValueOrDefault(key));
        }

        public ValueTask SaveAsync(string key, string json, CancellationToken cancellationToken)
        {
            if (SaveException != null) throw SaveException;
            Saves++;
            Data[key] = json;
            return ValueTask.CompletedTask;
        }
    }

    // Each test uses its own delay, so the timer it fires is its own (the dispatcher's timers are shared by all tests)
    private static KumikoDataGrid NewGrid(IKumikoLayoutStore? store, int delayMilliseconds, out KumikoColumn name, out KumikoColumn age)
    {
        var grid = new KumikoDataGrid
        {
            ItemsSource = Enumerable.Range(0, 5).Select(i => new Person($"P{i}", 20 + i)).ToList(),
            AnnounceChanges = false, // the screen reader is not implemented on the plain net10.0 test host
            LayoutStateStore = store,
            LayoutSaveDelay = TimeSpan.FromMilliseconds(delayMilliseconds),
        };
        name = new KumikoColumn { Header = "Name", PropertyName = "Name" };
        age = new KumikoColumn { Header = "Age", PropertyName = "Age" };
        grid.Columns.Add(name);
        grid.Columns.Add(age);
        return grid;
    }

    private static bool SaveTimerRunning(int delayMilliseconds) =>
        TestDispatcher.Timers.Any(t => t.IsRunning && t.Interval == TimeSpan.FromMilliseconds(delayMilliseconds));

    // The user stopped changing the layout: the save timer runs out (a timer that finds the window was busy starts another)
    private static void FireSaveTimer(int delayMilliseconds)
    {
        Assert.True(SaveTimerRunning(delayMilliseconds));
        for (int turns = 0; SaveTimerRunning(delayMilliseconds); turns++)
        {
            Assert.True(turns < 5, "the save timer keeps re-arming");
            TestDispatcher.Timers.Single(t => t.IsRunning && t.Interval == TimeSpan.FromMilliseconds(delayMilliseconds)).Fire();
        }
    }

    private static string SavedLayout(Action<KumikoColumn, KumikoColumn> change)
    {
        var grid = NewGrid(null, 1, out var name, out var age);
        change(name, age);
        return grid.GetLayoutState().ToJson();
    }

    [Fact]
    public void Defaults_AreOff()
    {
        var grid = new KumikoDataGrid();

        Assert.Null(grid.LayoutStateKey);
        Assert.Null(grid.LayoutStateStore);
        Assert.Null(grid.LayoutStateOptions);
        Assert.Equal(TimeSpan.FromMilliseconds(500), grid.LayoutSaveDelay);
    }

    [Fact]
    public void ConnectingTheHandler_RestoresTheLayout_AndApplyingItSavesNothing()
    {
        var store = new DictionaryStore();
        store.Data["page"] = SavedLayout((_, age) => age.Width = 250);
        var grid = NewGrid(store, 701, out _, out var age);
        grid.LayoutStateKey = "page";
        Assert.Empty(store.Loads);                // nothing before the grid is attached

        grid.AttachLayoutAutoSave();              // OnHandlerChanged

        Assert.Equal(new[] { "page" }, store.Loads);
        Assert.Equal(250, age.Width);
        Assert.False(SaveTimerRunning(701));
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public void AChange_IsSavedOnceTheDelayHasPassed()
    {
        var store = new DictionaryStore();
        var grid = NewGrid(store, 702, out var name, out var age);
        grid.LayoutStateKey = "page";
        grid.AttachLayoutAutoSave();

        age.Width = 130;
        age.Width = 140;                          // a resize drag
        grid.DataSource.SetSort(name, KumikoSortDirection.Descending);
        Assert.Equal(0, store.Saves);

        FireSaveTimer(702);

        Assert.Equal(1, store.Saves);
        var saved = KumikoLayoutState.FromJson(store.Data["page"]);
        Assert.Equal(140, saved.Columns!.Single(c => c.Key == "Age").Width);
        Assert.Equal(KumikoSortDirection.Descending, saved.Columns!.Single(c => c.Key == "Name").SortDirection);
    }

    [Fact]
    public void RemovingTheGridFromThePage_FlushesWhatIsPending()
    {
        var store = new DictionaryStore();
        var grid = NewGrid(store, 703, out _, out var age);
        grid.LayoutStateKey = "page";
        grid.AttachLayoutAutoSave();
        age.Width = 140;

        grid.DetachLayoutAutoSave();              // OnHandlerChanging with the old handler

        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task SaveLayoutStateAsync_SavesAtOnce()
    {
        var store = new DictionaryStore();
        var grid = NewGrid(store, 704, out _, out var age);
        grid.LayoutStateKey = "page";
        grid.AttachLayoutAutoSave();
        age.Width = 140;

        await grid.SaveLayoutStateAsync();

        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task WithoutAKey_NothingIsLoadedOrSaved()
    {
        var store = new DictionaryStore();
        var grid = NewGrid(store, 705, out _, out var age);
        grid.AttachLayoutAutoSave();
        age.Width = 140;
        await grid.SaveLayoutStateAsync();

        Assert.Empty(store.Loads);
        Assert.Equal(0, store.Saves);
        Assert.False(SaveTimerRunning(705));
    }

    [Fact]
    public void ChangingTheKey_SavesTheOldOne_ThenRestoresTheNew()
    {
        var store = new DictionaryStore();
        store.Data["b"] = SavedLayout((_, age) => age.Width = 310);
        var grid = NewGrid(store, 706, out _, out var age);
        grid.LayoutStateKey = "a";
        grid.AttachLayoutAutoSave();
        age.Width = 140;

        grid.LayoutStateKey = "b";

        Assert.Equal(140, KumikoLayoutState.FromJson(store.Data["a"]).Columns!.Single(c => c.Key == "Age").Width);
        Assert.Equal(310, age.Width);
    }

    [Fact]
    public void ACorruptSavedLayout_IsReported_NotThrown_AndTheDefaultsStay()
    {
        var store = new DictionaryStore();
        store.Data["page"] = "{ not a layout";
        var grid = NewGrid(store, 707, out _, out var age);
        var errors = new List<KumikoLayoutStateErrorEventArgs>();
        grid.LayoutStateError += (_, e) => errors.Add(e);
        grid.LayoutStateKey = "page";

        grid.AttachLayoutAutoSave();

        var error = Assert.Single(errors);
        Assert.Equal(KumikoLayoutStateOperation.Restore, error.Operation);
        Assert.Equal(KumikoColumn.DefaultWidth, age.Width);
    }

    [Fact]
    public void AStoreThatThrowsWhileSaving_IsReported_NotThrown()
    {
        var store = new DictionaryStore { SaveException = new IOException("disk full") };
        var grid = NewGrid(store, 708, out _, out var age);
        var errors = new List<KumikoLayoutStateErrorEventArgs>();
        grid.LayoutStateError += (_, e) => errors.Add(e);
        grid.LayoutStateKey = "page";
        grid.AttachLayoutAutoSave();

        age.Width = 140;
        FireSaveTimer(708);

        var error = Assert.Single(errors);
        Assert.Equal(KumikoLayoutStateOperation.Save, error.Operation);
        Assert.IsType<IOException>(error.Exception);
    }

    [Fact]
    public void TheDefaultStore_FailingOnThisHost_IsReported_NotThrown()
    {
        // Preferences are not implemented on the plain net10.0 test host: the default store throws
        var grid = NewGrid(null, 709, out _, out _);
        var errors = new List<KumikoLayoutStateErrorEventArgs>();
        grid.LayoutStateError += (_, e) => errors.Add(e);
        grid.LayoutStateKey = "page";

        grid.AttachLayoutAutoSave();

        Assert.Equal(KumikoLayoutStateOperation.Load, Assert.Single(errors).Operation);
    }

    [Fact]
    public void SummaryRows_AreNoticedOnlyWhenTheLayoutHoldsThem()
    {
        var plain = NewGrid(new DictionaryStore(), 710, out _, out _);
        plain.LayoutStateKey = "page";
        plain.AttachLayoutAutoSave();
        plain.TableSummaryRows.Add(new TableSummaryRow("Totals") { Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) } });
        Assert.False(SaveTimerRunning(710));

        var store = new DictionaryStore();
        var full = NewGrid(store, 711, out _, out _);
        full.LayoutStateOptions = new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.Default | KumikoLayoutParts.Summaries };
        full.LayoutStateKey = "page";
        full.AttachLayoutAutoSave();
        full.TableSummaryRows.Add(new TableSummaryRow("Totals") { Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) } });
        FireSaveTimer(711);

        Assert.Single(KumikoLayoutState.FromJson(store.Data["page"]).TableSummaryRows!);
    }

    [Fact]
    public void RestoringTheLayout_MakesNoAnnouncement()
    {
        // The screen reader is not implemented on the plain net10.0 test host, so an announcement throws there
        var control = NewGrid(null, 712, out var controlName, out _);
        control.AnnounceChanges = true;
        Assert.ThrowsAny<Exception>(() => control.DataSource.SetSort(controlName, KumikoSortDirection.Descending));

        var store = new DictionaryStore();
        store.Data["page"] = SavedLayout((name, _) => name.SortDirection = KumikoSortDirection.Descending);
        var grid = NewGrid(store, 713, out var gridName, out _);
        grid.AnnounceChanges = true;
        grid.LayoutStateKey = "page";

        grid.AttachLayoutAutoSave();              // restores a sorted layout without announcing it

        Assert.Equal(KumikoSortDirection.Descending, gridName.SortDirection);
    }

    [Fact]
    public void GeneratedColumns_ThatArriveAfterTheAttach_ArePickedUpByTheRestore()
    {
        var store = new DictionaryStore();
        store.Data["page"] = SavedLayout((_, age) => age.Width = 250);
        var grid = new KumikoDataGrid
        {
            AnnounceChanges = false,
            AutoGenerateColumns = KumikoAutoGenerateColumnsMode.Auto,
            ItemsSource = new List<Person>(),
            LayoutStateStore = store,
            LayoutStateKey = "page",
        };
        grid.AttachLayoutAutoSave();              // no items, so no columns yet: the restore waits for them
        Assert.Empty(grid.Columns);

        grid.ItemsSource = new List<Person> { new("A", 1) };   // generates Name and Age

        Assert.Equal(250, grid.Columns.Single(c => c.PropertyName == "Age").Width);
    }
}
