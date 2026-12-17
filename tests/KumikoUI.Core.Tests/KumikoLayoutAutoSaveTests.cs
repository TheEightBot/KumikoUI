using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests;

/// <summary>
/// The automatic layout save and restore behind the hosts' <c>LayoutStateKey</c> (#411): one restore when the grid is
/// attached, one debounced save per burst of changes, and every store failure caught. Time, timers, the way back onto
/// the UI thread and the store are all fakes, so nothing here waits or races.
/// </summary>
public class KumikoLayoutAutoSaveTests
{
    private sealed class Row
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public string City { get; set; } = "";
    }

    private static readonly List<Row> Rows = Enumerable.Range(0, 12).Select(i => new Row
    {
        Name = $"N{i:D2}",
        Age = 20 + i % 5,
        City = i % 2 == 0 ? "Oslo" : "Rome",
    }).ToList();

    /// <summary>A store in a dictionary. Calls can be made to fail or to stay pending until the test completes them.</summary>
    private sealed class FakeStore : IKumikoLayoutStore
    {
        public readonly Dictionary<string, string> Data = new();
        public readonly List<(string Key, string Json)> Saves = new();
        public readonly List<string> Loads = new();
        public bool PendingLoads;
        public bool PendingSaves;
        public Exception? LoadException;
        public Exception? SaveException;
        public bool ThrowSynchronously;
        public readonly List<TaskCompletionSource<string?>> PendingLoadSources = new();
        public readonly List<TaskCompletionSource> PendingSaveSources = new();
        public CancellationToken LastSaveToken;

        public ValueTask<string?> LoadAsync(string key, CancellationToken cancellationToken)
        {
            Loads.Add(key);
            if (ThrowSynchronously && LoadException != null) throw LoadException;
            if (PendingLoads)
            {
                var source = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
                PendingLoadSources.Add(source);
                return new ValueTask<string?>(source.Task);
            }
            if (LoadException != null) return ValueTask.FromException<string?>(LoadException);
            return new ValueTask<string?>(Data.GetValueOrDefault(key));
        }

        public ValueTask SaveAsync(string key, string json, CancellationToken cancellationToken)
        {
            if (ThrowSynchronously && SaveException != null) throw SaveException;
            Saves.Add((key, json));
            LastSaveToken = cancellationToken;
            if (PendingSaves)
            {
                var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                PendingSaveSources.Add(source);
                return new ValueTask(source.Task);
            }
            if (SaveException != null) return ValueTask.FromException(SaveException);
            Data[key] = json;
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>One grid's worth of Core objects, a manual clock with timers, and a queue standing in for the UI thread.</summary>
    private sealed class Harness : IDisposable
    {
        private readonly List<(TimeSpan Due, Action Action, bool[] Canceled)> _timers = new();
        private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _posted = new();
        private TimeSpan _now;

        public readonly KumikoSource Source = new();
        public readonly KumikoSelectionModel Selection;
        public readonly ScrollState Scroll = new();
        public readonly KumikoStyle Style = new();
        public readonly FakeStore Store = new();
        public readonly KumikoLayoutAutoSave AutoSave;
        public readonly List<KumikoLayoutStateErrorEventArgs> Errors = new();
        public int TimersStarted;

        public Harness(bool withColumns = true, IKumikoLayoutStore? defaultStore = null)
        {
            if (withColumns) AddColumns();
            Source.SetItems(Rows);
            Selection = new KumikoSelectionModel(Source);
            AutoSave = new KumikoLayoutAutoSave(
                Source, Selection, Scroll, StartTimer, _posted.Enqueue,
                options => KumikoLayoutState.Capture(Source, Selection, Scroll, Style, options),
                (state, options) => state.ApplyTo(Source, Selection, options),
                () => defaultStore ?? Store);
            AutoSave.Store = defaultStore == null ? Store : null;
            AutoSave.Error += (_, e) => Errors.Add(e);
        }

        public KumikoColumn Name => Source.Columns.Single(c => c.PropertyName == "Name");
        public KumikoColumn Age => Source.Columns.Single(c => c.PropertyName == "Age");
        public KumikoColumn City => Source.Columns.Single(c => c.PropertyName == "City");

        public void AddColumns() => Source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Name", PropertyName = "Name" },
            new KumikoColumn { Header = "Age", PropertyName = "Age", ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "City", PropertyName = "City" },
        });

        private Action StartTimer(TimeSpan delay, Action action)
        {
            TimersStarted++;
            var canceled = new[] { false };
            _timers.Add((_now + delay, action, canceled));
            return () => canceled[0] = true;
        }

        /// <summary>Moves the clock forward, firing the timers that fall due on the way, in order.</summary>
        public void Advance(TimeSpan by)
        {
            var target = _now + by;
            while (true)
            {
                int next = -1;
                for (int i = 0; i < _timers.Count; i++)
                    if (!_timers[i].Canceled[0] && _timers[i].Due <= target && (next < 0 || _timers[i].Due < _timers[next].Due))
                        next = i;
                if (next < 0) break;
                var timer = _timers[next];
                _timers.RemoveAt(next);
                _now = timer.Due;
                timer.Action();
            }
            _now = target;
        }

        public void Advance(int milliseconds) => Advance(TimeSpan.FromMilliseconds(milliseconds));

        /// <summary>Runs what was posted to the UI thread, including what that posts in turn.</summary>
        public void PumpUi()
        {
            while (_posted.TryDequeue(out var action)) action();
        }

        /// <summary>Work posted to the UI thread that has not run yet.</summary>
        public int PostedCount => _posted.Count;

        /// <summary>Runs posted work until <paramref name="done"/>; a store completing on a pool thread posts it a moment later.</summary>
        public void PumpUntil(Func<bool> done)
        {
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
            while (!done())
            {
                PumpUi();
                Thread.Yield();
                Assert.True(DateTime.UtcNow < deadline, "timed out waiting for the store");
            }
        }

        /// <summary>
        /// Waits for <paramref name="done"/> without running posted work: a wait for work to be posted would run it
        /// as soon as it arrives and never see it.
        /// </summary>
        public void WaitUntil(Func<bool> done)
        {
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
            while (!done())
            {
                Thread.Yield();
                Assert.True(DateTime.UtcNow < deadline, "timed out waiting for the store");
            }
        }

        public void Dispose() => AutoSave.Dispose();
    }

    private static string LayoutWith(Action<Harness> change)
    {
        using var other = new Harness();
        change(other);
        return KumikoLayoutState.Capture(other.Source).ToJson();
    }

    // ── Restore ──────────────────────────────────────────────────

    [Fact]
    public void Attach_WithAKey_RestoresTheSavedLayoutAtOnce()
    {
        using var h = new Harness();
        h.Store.Data["grid"] = LayoutWith(o => o.Age.Width = 250);

        h.AutoSave.Key = "grid";
        Assert.Empty(h.Store.Loads);              // not attached yet: nothing is read
        h.AutoSave.Attach();

        Assert.Equal(new[] { "grid" }, h.Store.Loads);
        Assert.Equal(250, h.Age.Width);           // a synchronous store: back before the first frame
        Assert.True(h.AutoSave.IsTracking);
        Assert.False(h.AutoSave.IsDirty);
    }

    [Fact]
    public void Attach_WithoutAKey_DoesNothing_AndASetKeyLoadsOnce()
    {
        using var h = new Harness();
        h.Store.Data["grid"] = LayoutWith(o => o.Age.Width = 250);

        h.AutoSave.Attach();
        Assert.Empty(h.Store.Loads);
        Assert.False(h.AutoSave.IsTracking);
        h.Age.Width = 90;
        h.Advance(5000);
        Assert.Empty(h.Store.Saves);              // no key: off

        h.AutoSave.Key = "grid";
        Assert.Equal(250, h.Age.Width);
        Assert.Single(h.Store.Loads);
    }

    [Fact]
    public void Restore_HappensOncePerKey_NotOnEveryAttach()
    {
        using var h = new Harness();
        h.Store.Data["grid"] = LayoutWith(o => o.Age.Width = 250);
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.Age.Width = 99;
        h.AutoSave.Detach();                      // flushes the 99
        h.AutoSave.Attach();                      // navigating back

        Assert.Single(h.Store.Loads);
        Assert.Equal(99, h.Age.Width);
    }

    [Fact]
    public void Restore_ApplyingIsNotAChange_NothingIsSaved()
    {
        using var h = new Harness();
        h.Store.Data["grid"] = LayoutWith(o =>
        {
            o.Age.Width = 250;
            o.Source.SetSort(o.Name, KumikoSortDirection.Descending);
            o.Source.ReorderColumn(0, 2);
            o.City.IsVisible = false;
        });

        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.Advance(10_000);

        Assert.Empty(h.Store.Saves);
        Assert.Equal(0, h.TimersStarted);
        Assert.Equal(KumikoSortDirection.Descending, h.Name.SortDirection);
        Assert.False(h.City.IsVisible);
    }

    [Fact]
    public void Restore_AsyncStore_AppliesWhenTheLoadCompletesOnTheUiThread()
    {
        using var h = new Harness();
        h.Store.PendingLoads = true;
        string json = LayoutWith(o => o.Age.Width = 250);

        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        Assert.Equal(KumikoColumn.DefaultWidth, h.Age.Width);   // the first frame shows the defaults
        Assert.False(h.AutoSave.IsTracking);

        h.Store.PendingLoadSources[0].SetResult(json);
        h.PumpUntil(() => h.AutoSave.IsTracking);       // the completion posts back to the UI thread

        Assert.Equal(250, h.Age.Width);
        Assert.True(h.AutoSave.IsTracking);
    }

    [Fact]
    public void ChangesDuringAnAsyncRestore_AreNotSaved()
    {
        using var h = new Harness();
        h.Store.PendingLoads = true;
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();

        h.Age.Width = 77;                         // the user was quicker than the store
        h.Advance(5000);

        Assert.Empty(h.Store.Saves);
        Assert.False(h.AutoSave.IsDirty);
    }

    [Fact]
    public void Restore_CorruptJson_KeepsTheDefaultsReportsOnce_AndTheNextChangeOverwritesIt()
    {
        using var h = new Harness();
        h.Store.Data["grid"] = "{ this is not a layout";
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();

        var error = Assert.Single(h.Errors);
        Assert.Equal(KumikoLayoutStateOperation.Restore, error.Operation);
        Assert.Equal("grid", error.Key);
        Assert.IsAssignableFrom<System.Text.Json.JsonException>(error.Error);
        Assert.Equal(KumikoColumn.DefaultWidth, h.Age.Width);
        Assert.True(h.AutoSave.IsTracking);

        h.Age.Width = 140;
        h.Advance(500);

        Assert.Single(h.Store.Saves);
        Assert.Equal(140, KumikoLayoutState.FromJson(h.Store.Data["grid"]).Columns!.Single(c => c.Key == "Age").Width);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[1,2]")]
    [InlineData("\"text\"")]
    [InlineData("   ")]
    public void Restore_ForeignOrEmptyJson_IsIgnored(string json)
    {
        using var h = new Harness();
        h.Store.Data["grid"] = json;
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();

        Assert.Equal(KumikoColumn.DefaultWidth, h.Age.Width);
        Assert.True(h.AutoSave.IsTracking);
        Assert.Equal(string.IsNullOrWhiteSpace(json) ? 0 : 1, h.Errors.Count);
    }

    [Fact]
    public void Restore_StoreThrows_SynchronouslyOrInTheTask_IsReportedNotThrown()
    {
        using var thrown = new Harness();
        thrown.Store.LoadException = new IOException("disk gone");
        thrown.Store.ThrowSynchronously = true;
        thrown.AutoSave.Key = "grid";
        thrown.AutoSave.Attach();
        var first = Assert.Single(thrown.Errors);
        Assert.Equal(KumikoLayoutStateOperation.Load, first.Operation);
        Assert.IsType<IOException>(first.Error);
        Assert.True(thrown.AutoSave.IsTracking);

        using var faulted = new Harness();
        faulted.Store.LoadException = new IOException("denied");
        faulted.AutoSave.Key = "grid";
        faulted.AutoSave.Attach();
        Assert.Equal(KumikoLayoutStateOperation.Load, Assert.Single(faulted.Errors).Operation);
    }

    [Fact]
    public void Restore_AsyncLoadFails_IsReportedOnTheUiThread()
    {
        using var h = new Harness();
        h.Store.PendingLoads = true;
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();

        h.Store.PendingLoadSources[0].SetException(new InvalidOperationException("boom"));
        h.PumpUntil(() => h.Errors.Count > 0);

        var error = Assert.Single(h.Errors);
        Assert.Equal(KumikoLayoutStateOperation.Load, error.Operation);
        Assert.Equal("boom", error.Error.Message);
        Assert.True(h.AutoSave.IsTracking);
    }

    [Fact]
    public void Restore_ColumnsNotThereYet_WaitsForThem()
    {
        using var h = new Harness(withColumns: false);
        string json = LayoutWith(o => o.Age.Width = 250);
        h.Store.Data["grid"] = json;

        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        Assert.False(h.AutoSave.IsTracking);

        h.AddColumns();                           // generated from the items, say
        h.AutoSave.ColumnsAvailable();
        Assert.Equal(KumikoColumn.DefaultWidth, h.Age.Width);   // applied on the next UI turn, after a burst of additions
        h.PumpUi();

        Assert.Equal(250, h.Age.Width);
        Assert.True(h.AutoSave.IsTracking);
    }

    [Fact]
    public void ChangingTheKey_SavesTheOldKeyFirst_ThenLoadsTheNewOne()
    {
        using var h = new Harness();
        h.Store.Data["b"] = LayoutWith(o => o.City.Width = 310);
        h.AutoSave.Key = "a";
        h.AutoSave.Attach();
        h.Age.Width = 140;                        // dirty, the timer has not fired

        h.AutoSave.Key = "b";

        var save = Assert.Single(h.Store.Saves);
        Assert.Equal("a", save.Key);              // the old key got the change, not the new one
        Assert.Equal(new[] { "a", "b" }, h.Store.Loads);
        Assert.Equal(310, h.City.Width);
        Assert.True(h.AutoSave.IsTracking);
        Assert.False(h.AutoSave.IsDirty);
        h.Advance(5000);
        Assert.Single(h.Store.Saves);             // the stale timer saved nothing under "b"
    }

    [Fact]
    public void ChangingTheKey_WhileALoadIsPending_DropsTheOldLoad()
    {
        using var h = new Harness();
        h.Store.PendingLoads = true;
        h.AutoSave.Key = "a";
        h.AutoSave.Attach();
        h.AutoSave.Key = "b";

        h.Store.PendingLoadSources[0].SetResult(LayoutWith(o => o.Age.Width = 111)); // "a" answers late
        h.WaitUntil(() => h.PostedCount > 0);   // the late answer is posted, and ignored when it runs
        h.PumpUi();

        Assert.Equal(KumikoColumn.DefaultWidth, h.Age.Width);
        Assert.False(h.AutoSave.IsTracking);
        h.Store.PendingLoadSources[1].SetResult(LayoutWith(o => o.Age.Width = 222));
        h.PumpUntil(() => h.AutoSave.IsTracking);
        Assert.Equal(222, h.Age.Width);
    }

    [Fact]
    public void ClearingTheKey_FlushesAndTurnsItOff()
    {
        using var h = new Harness();
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.Age.Width = 140;

        h.AutoSave.Key = null;
        Assert.Single(h.Store.Saves);

        h.Age.Width = 150;
        h.Advance(5000);
        Assert.Single(h.Store.Saves);
        Assert.False(h.AutoSave.IsTracking);
    }

    // ── Save ─────────────────────────────────────────────────────

    [Fact]
    public void ABurstOfChanges_SavesOnce_AfterAQuietDelay()
    {
        using var h = new Harness();
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();

        for (int width = 100; width <= 160; width += 5)   // a resize drag: 13 steps, 100 ms apart, 1.3 s in all
        {
            h.Age.Width = width;
            h.Advance(100);
        }
        Assert.Empty(h.Store.Saves);                      // still busy when each 500 ms timer fired

        h.Advance(100);                                   // the quiet window after the last change is not over
        Assert.Empty(h.Store.Saves);
        h.Advance(600);

        var save = Assert.Single(h.Store.Saves);
        Assert.Equal("grid", save.Key);
        var age = KumikoLayoutState.FromJson(save.Json).Columns!.Single(c => c.Key == "Age");
        Assert.Equal(160, age.Width);
        Assert.True(h.TimersStarted <= 6, "one timer per delay window, never one per change");
        Assert.False(h.AutoSave.IsDirty);
        h.Advance(10_000);
        Assert.Single(h.Store.Saves);                     // nothing more is pending
    }

    [Fact]
    public void ASingleChange_IsSavedExactlyOneDelayLater()
    {
        using var h = new Harness();
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();

        h.Age.Width = 140;
        h.Advance(499);
        Assert.Empty(h.Store.Saves);
        h.Advance(1);

        Assert.Single(h.Store.Saves);
    }

    [Fact]
    public void TheTimer_IsArmedOncePerBurst_NotOncePerChange()
    {
        using var h = new Harness();
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        int before = h.TimersStarted;

        for (int i = 0; i < 200; i++)
            h.Age.Width = 100 + i;                         // 200 changes at the same instant

        Assert.Equal(before + 1, h.TimersStarted);
    }

    [Fact]
    public void Delay_IsConfigurable_AndZeroSavesOnTheNextTimerTurn()
    {
        using var h = new Harness();
        h.AutoSave.Delay = TimeSpan.FromSeconds(2);
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.Age.Width = 100;
        h.Advance(1999);
        Assert.Empty(h.Store.Saves);
        h.Advance(1);
        Assert.Single(h.Store.Saves);

        h.AutoSave.Delay = TimeSpan.Zero;
        h.Age.Width = 101;
        h.Advance(0);
        Assert.Equal(2, h.Store.Saves.Count);
    }

    [Fact]
    public void EveryKindOfLayoutChange_IsNoticed()
    {
        var changes = new (string Name, Action<Harness> Change)[]
        {
            ("sort", h => h.Source.SetSort(h.Name, KumikoSortDirection.Ascending)),
            ("filter", h => h.Source.SetColumnFilter(h.City, new FilterDescription(h.City) { SelectedValues = new HashSet<string> { "Oslo" } })),
            ("order", h => h.Source.ReorderColumn(0, 2)),
            ("visibility", h => h.City.IsVisible = false),
            ("freeze", h => h.Name.FreezeMode = ColumnFreezeMode.Left),
            ("width", h => h.Age.Width = 222),
            ("group", h => h.Source.AddGroupDescription(new GroupDescription("City"))),
        };

        foreach (var (name, change) in changes)
        {
            using var h = new Harness();
            h.AutoSave.Key = "grid";
            h.AutoSave.Attach();
            change(h);
            Assert.True(h.AutoSave.IsDirty, name);
            h.Advance(1000);
            Assert.Single(h.Store.Saves);
        }
    }

    [Fact]
    public void ExpansionSelectionAndScroll_AreNoticedOnlyWhenTheirPartIsOn()
    {
        using var plain = new Harness();
        plain.AutoSave.Key = "grid";
        plain.AutoSave.Attach();
        plain.Selection.SetSelectedItems(new object[] { plain.Source.GetItem(1) });
        plain.Scroll.ContentHeight = 5000;
        plain.Scroll.ViewportHeight = 100;
        plain.Scroll.OffsetY = 300;
        Assert.False(plain.AutoSave.IsDirty);

        using var full = new Harness();
        full.AutoSave.Options = new KumikoLayoutCaptureOptions
        {
            Parts = KumikoLayoutParts.All,
            ItemKeySelector = item => ((Row)item).Name,
        };
        full.AutoSave.Key = "grid";
        full.AutoSave.Attach();
        full.Selection.SetSelectedItems(new object[] { full.Source.GetItem(1) });
        Assert.True(full.AutoSave.IsDirty);
        full.Advance(500);
        Assert.Single(full.Store.Saves);

        full.Scroll.ContentHeight = 5000;
        full.Scroll.ViewportHeight = 100;
        full.Scroll.OffsetY = 300;
        Assert.True(full.AutoSave.IsDirty);
        full.Advance(500);
        Assert.Equal(2, full.Store.Saves.Count);
        Assert.Equal(300, KumikoLayoutState.FromJson(full.Store.Saves[1].Json).Scroll!.OffsetY);

        full.Source.AddGroupDescription(new GroupDescription("City"));
        full.Advance(500);
        int saves = full.Store.Saves.Count;
        full.Source.ToggleGroupExpansion(0);
        Assert.True(full.AutoSave.IsDirty);
        full.Advance(500);
        Assert.Equal(saves + 1, full.Store.Saves.Count);
    }

    [Fact]
    public void NotifyChanged_CoversWhatHasNoEvent_AndIsIgnoredBeforeTheRestore()
    {
        using var h = new Harness();
        h.AutoSave.Key = "grid";
        h.AutoSave.NotifyChanged();               // not attached
        Assert.False(h.AutoSave.IsDirty);

        h.AutoSave.Attach();
        h.AutoSave.NotifyChanged();               // the summary rows of the hosts
        Assert.True(h.AutoSave.IsDirty);
        h.Advance(500);
        Assert.Single(h.Store.Saves);
    }

    [Fact]
    public void Detach_FlushesWhatIsDirty_AndTheTimerThenSavesNothing()
    {
        using var h = new Harness();
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.Age.Width = 140;

        h.AutoSave.Detach();                      // Unloaded

        Assert.Single(h.Store.Saves);
        h.Advance(5000);
        Assert.Single(h.Store.Saves);

        h.Age.Width = 150;                        // not attached: not noticed
        Assert.False(h.AutoSave.IsDirty);
    }

    [Fact]
    public void Detach_WithNothingDirty_SavesNothing()
    {
        using var h = new Harness();
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.AutoSave.Detach();
        Assert.Empty(h.Store.Saves);
    }

    [Fact]
    public void Detach_BeforeTheRestoreFinished_DoesNotSaveTheDefaultsOverTheSavedLayout()
    {
        using var h = new Harness();
        h.Store.PendingLoads = true;
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.Age.Width = 99;
        h.AutoSave.Detach();

        Assert.Empty(h.Store.Saves);
    }

    [Fact]
    public async Task FlushAsync_SavesNow_AndCompletesWhenTheStoreHasWrittenIt()
    {
        using var h = new Harness();
        h.Store.PendingSaves = true;
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.Age.Width = 140;

        var flush = h.AutoSave.FlushAsync();
        Assert.Single(h.Store.Saves);             // no waiting for the delay
        Assert.False(flush.IsCompleted);          // the store has not answered yet; nothing blocked

        h.Store.PendingSaveSources[0].SetResult();
        h.PumpUntil(() => flush.IsCompleted);
        await flush;
    }

    [Fact]
    public async Task ACanceledFlush_StopsTheWrite_AndLeavesTheLayoutToTheNextSave()
    {
        using var h = new Harness();
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.Store.PendingSaves = true;
        using var cancellation = new CancellationTokenSource();

        var flush = h.AutoSave.FlushAsync(cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => flush);
        Assert.Equal(cancellation.Token, h.Store.LastSaveToken);
        h.Store.PendingSaveSources[0].SetCanceled(cancellation.Token); // a store that honors it
        h.PumpUntil(() => h.AutoSave.IsDirty);

        Assert.Empty(h.Errors);
        h.Store.PendingSaves = false;
        h.Advance(5000);
        Assert.Equal(2, h.Store.Saves.Count);
        Assert.True(h.Store.Data.ContainsKey("grid"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => h.AutoSave.FlushAsync(cancellation.Token));
        Assert.Equal(2, h.Store.Saves.Count);
    }

    [Fact]
    public async Task FlushAsync_BeforeTheRestoreOrWithoutAKey_IsACompletedNoOp()
    {
        using var h = new Harness();
        await h.AutoSave.FlushAsync();            // no key, not attached
        h.AutoSave.Key = "grid";
        await h.AutoSave.FlushAsync();            // not attached
        h.Store.PendingLoads = true;
        h.AutoSave.Attach();
        await h.AutoSave.FlushAsync();            // restore pending: the saved layout must not be overwritten

        Assert.Empty(h.Store.Saves);
    }

    [Fact]
    public void Saves_NeverOverlap_AndTheNewestWins()
    {
        using var h = new Harness();
        h.Store.PendingSaves = true;
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();

        h.Age.Width = 101;
        h.Advance(500);                           // write 1 starts and stays pending
        h.Age.Width = 102;
        h.Advance(500);                           // queued
        h.Age.Width = 103;
        h.Advance(500);                           // replaces the queued one
        Assert.Single(h.Store.Saves);

        h.Store.PendingSaveSources[0].SetResult();
        h.PumpUntil(() => h.Store.Saves.Count == 2);

        Assert.Equal(2, h.Store.Saves.Count);
        Assert.Contains("103", h.Store.Saves[1].Json);
        Assert.DoesNotContain("102", h.Store.Saves[1].Json);
    }

    [Fact]
    public void Save_StoreThrows_IsReportedNotThrown_AndTheNextChangeSavesAgain()
    {
        using var h = new Harness();
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.Store.SaveException = new IOException("full");
        h.Store.ThrowSynchronously = true;

        h.Age.Width = 140;
        h.Advance(500);                           // must not throw out of the timer

        var error = Assert.Single(h.Errors);
        Assert.Equal(KumikoLayoutStateOperation.Save, error.Operation);

        h.Store.SaveException = null;
        h.Age.Width = 141;
        h.Advance(500);
        Assert.Single(h.Store.Saves);
    }

    [Fact]
    public void Save_StoreTaskFaults_IsReportedOnTheUiThread()
    {
        using var h = new Harness();
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.Store.SaveException = new IOException("full");

        h.Age.Width = 140;
        h.Advance(500);
        h.PumpUi();

        Assert.Equal(KumikoLayoutStateOperation.Save, Assert.Single(h.Errors).Operation);
    }

    [Fact]
    public void AnErrorHandlerThatThrows_DoesNotEscape()
    {
        using var h = new Harness();
        h.AutoSave.Error += (_, _) => throw new InvalidOperationException("handler");
        h.Store.Data["grid"] = "not json";

        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();                      // must not throw

        Assert.True(h.AutoSave.IsTracking);
    }

    // ── Stores ───────────────────────────────────────────────────

    [Fact]
    public void WithoutAStore_TheHostsDefaultIsUsed_AndACustomStoreWins()
    {
        var fallback = new FakeStore();
        fallback.Data["grid"] = LayoutWith(o => o.Age.Width = 250);
        using var h = new Harness(defaultStore: fallback);
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        Assert.Equal(250, h.Age.Width);
        h.Age.Width = 260;
        h.Advance(500);
        Assert.Single(fallback.Saves);

        var custom = new FakeStore();
        h.AutoSave.Store = custom;                // a custom store wins from the next change on
        h.Age.Width = 270;
        h.Advance(500);
        Assert.Single(custom.Saves);
        Assert.Single(fallback.Saves);
    }

    [Fact]
    public async Task FileStore_RoundTrips_AnyKey_AndKeepsOneFilePerKey()
    {
        string dir = Path.Combine(Path.GetTempPath(), "kumiko-layout-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new KumikoFileLayoutStore(dir);
            Assert.Null(await store.LoadAsync("grid/with:odd*chars?", CancellationToken.None));

            await store.SaveAsync("grid/with:odd*chars?", "{\"version\":2}", CancellationToken.None);
            await store.SaveAsync("other", "{}", CancellationToken.None);
            await store.SaveAsync("grid/with:odd*chars?", "{\"version\":2,\"x\":1}", CancellationToken.None);

            Assert.Equal("{\"version\":2,\"x\":1}", await store.LoadAsync("grid/with:odd*chars?", CancellationToken.None));
            Assert.Equal("{}", await store.LoadAsync("other", CancellationToken.None));
            Assert.Equal(2, Directory.GetFiles(dir).Length);   // no temporary file left behind
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Dispose_StopsListening_AndFlushesWhatIsDirty()
    {
        var h = new Harness();
        h.AutoSave.Key = "grid";
        h.AutoSave.Attach();
        h.Age.Width = 140;

        h.AutoSave.Dispose();
        Assert.Single(h.Store.Saves);

        h.Age.Width = 150;
        h.Advance(5000);
        Assert.Single(h.Store.Saves);
    }

    [Fact]
    public void ColumnWidthChanged_IsRaisedForAWidthOnly()
    {
        var source = new Harness().Source;
        int raised = 0;
        source.ColumnWidthChanged += (_, _) => raised++;
        var column = source.Columns[1];

        column.Width = 200;
        column.IsVisible = false;
        column.Header = "Years";

        Assert.Equal(1, raised);
    }
}
