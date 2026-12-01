using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests;

/// <summary>
/// Cross-thread changes (#410): <see cref="KumikoCrossThreadChanges.Reject"/> keeps the UI-thread-only contract (#69);
/// <see cref="KumikoCrossThreadChanges.Marshal"/> accepts collection and item changes from other threads and applies
/// them on the source's thread, once per <see cref="KumikoSource.CrossThreadUpdateInterval"/>, from a copy of the
/// items taken under <see cref="KumikoSource.CollectionSyncRoot"/>. Every test runs the source on a
/// <see cref="TestUiThread"/> and moves time with a <see cref="ManualTimeProvider"/>: nothing waits on the clock.
/// </summary>
public class CrossThreadChangesTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public sealed class Item : INotifyPropertyChanged
    {
        private int _quantity;

        public string Name { get; init; } = "";
        public int Quantity { get => _quantity; set => Set(ref _quantity, value); }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public override string ToString() => Name;
    }

    private static Item NewItem(int i) => new() { Name = $"Item {i}", Quantity = i };

    private static ObservableCollection<Item> NewItems(int count) => new(Enumerable.Range(0, count).Select(NewItem));

    private static KumikoColumn[] NewColumns() => new[]
    {
        new KumikoColumn { Header = "Name", PropertyName = nameof(Item.Name) },
        new KumikoColumn { Header = "Quantity", PropertyName = nameof(Item.Quantity), ColumnType = KumikoColumnType.Numeric },
    };

    /// <summary>A source in Marshal mode on the UI thread, over <paramref name="items"/>, timed by <paramref name="clock"/>.</summary>
    private static KumikoSource NewMarshalingSource(IEnumerable items, ManualTimeProvider clock, object? syncRoot = null,
        TimeSpan? interval = null)
    {
        var source = new KumikoSource { CrossThreadTimeProvider = clock };
        source.CrossThreadChanges = KumikoCrossThreadChanges.Marshal;
        source.CrossThreadUpdateInterval = interval ?? Interval;
        source.CollectionSyncRoot = syncRoot;
        source.SetColumns(NewColumns());
        source.SetItems(items);
        return source;
    }

    /// <summary>Run <paramref name="change"/> on a thread-pool thread and wait for it; rethrows what it threw.</summary>
    private static void OnWorker(Action change) => Task.Run(change).WaitAsync(Timeout).GetAwaiter().GetResult();

    private static string[] Names(TestUiThread ui, KumikoSource source) => ui.Invoke(() =>
        Enumerable.Range(0, source.RowCount).Select(r => ((Item)source.GetItem(r)).Name).ToArray());

    // ── Reject (the default) ─────────────────────────────────────

    [Fact]
    public void Reject_IsTheDefault_AndStillThrowsForABackgroundChange()
    {
        using var ui = new TestUiThread();
        var items = NewItems(3);
        var source = ui.Invoke(() =>
        {
            var s = new KumikoSource();
            s.SetColumns(NewColumns());
            s.SetItems(items);
            return s;
        });

        Assert.Equal(KumikoCrossThreadChanges.Reject, source.CrossThreadChanges);
        Assert.Equal(TimeSpan.FromMilliseconds(100), source.CrossThreadUpdateInterval);
        Assert.Null(source.CollectionSyncRoot);
        var ex = Assert.Throws<InvalidOperationException>(() => OnWorker(() => items.Add(NewItem(3))));
        Assert.Equal(KumikoSource.WrongThreadMessage, ex.Message);
        Assert.Throws<InvalidOperationException>(() => OnWorker(() => items[0].Quantity = 9));
        Assert.Equal(4, ui.Invoke(() => source.RowCount)); // resynced on the UI thread, as before
    }

    [Fact]
    public void TheSettings_BelongToTheSourcesThread_AndTheIntervalCannotBeNegative()
    {
        using var ui = new TestUiThread();
        var source = ui.Invoke(() =>
        {
            var s = new KumikoSource();
            s.SetItems(NewItems(1));
            return s;
        });

        Assert.Throws<InvalidOperationException>(() => source.CrossThreadChanges = KumikoCrossThreadChanges.Marshal);
        Assert.Throws<InvalidOperationException>(() => source.CrossThreadUpdateInterval = TimeSpan.Zero);
        Assert.Throws<InvalidOperationException>(() => source.CollectionSyncRoot = new object());
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ui.Invoke(() => source.CrossThreadUpdateInterval = TimeSpan.FromMilliseconds(-1)));
    }

    // ── Marshal ──────────────────────────────────────────────────

    [Fact]
    public void Marshal_AcceptsAddsRemovesAndPropertyChangesFromAWorker()
    {
        using var ui = new TestUiThread();
        var clock = new ManualTimeProvider();
        var items = NewItems(3);
        var source = ui.Invoke(() => NewMarshalingSource(items, clock));
        ui.Invoke(() => source.ToggleSort(source.Columns[1])); // a property change of a sorted column moves rows

        OnWorker(() =>
        {
            items.Add(NewItem(3));
            items.RemoveAt(0);         // Item 0
            items[0].Quantity = 10;    // Item 1, now the largest
        });
        clock.Advance(Interval);

        Assert.Equal(new[] { "Item 2", "Item 3", "Item 1" }, Names(ui, source));
        Assert.Equal(10, ui.Invoke(() => source.GetCellValue(2, source.Columns[1])));

        // An item added from the worker is observed from the update on.
        OnWorker(() => items[2].Quantity = -1); // Item 3
        clock.Advance(Interval);
        Assert.Equal(new[] { "Item 3", "Item 2", "Item 1" }, Names(ui, source));
    }

    [Fact]
    public void ABurstOfChanges_IsAppliedAsOneUpdate_AndOneRebuild_PerInterval()
    {
        using var ui = new TestUiThread();
        var clock = new ManualTimeProvider();
        var items = NewItems(3);
        var source = ui.Invoke(() => NewMarshalingSource(items, clock));
        var notifications = new List<KumikoViewChangeKind>();
        ui.Invoke(() => source.ViewChanged += (_, e) => notifications.Add(e.Kind));

        OnWorker(() =>
        {
            for (int i = 3; i < 53; i++) items.Add(NewItem(i));
            for (int i = 0; i < 20; i++) items[i].Quantity += 100;
            items.RemoveAt(0);
        });

        // Nothing applies before the interval has passed: one update is scheduled, the view is unchanged.
        Assert.Equal(1, clock.PendingTimers);
        Assert.Equal(3, ui.Invoke(() => source.RowCount));
        Assert.True(ui.Invoke(() => source.IsCrossThreadUpdatePending));
        clock.Advance(Interval - TimeSpan.FromTicks(1));
        Assert.Equal(3, ui.Invoke(() => source.RowCount));
        Assert.Empty(ui.Invoke(() => notifications.ToArray()));

        clock.Advance(TimeSpan.FromTicks(1));
        Assert.Equal(52, ui.Invoke(() => source.RowCount));
        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, ui.Invoke(() => notifications.ToArray()));
        Assert.Equal(1, ui.Invoke(() => source.CrossThreadUpdatesApplied));
        Assert.Equal(0, clock.PendingTimers);

        // The next burst schedules the next update.
        OnWorker(() =>
        {
            items.Add(NewItem(99));
            items[5].Quantity = 7;
        });
        clock.Advance(Interval);
        Assert.Equal(53, ui.Invoke(() => source.RowCount));
        Assert.Equal(2, ui.Invoke(() => source.CrossThreadUpdatesApplied));
        Assert.Equal(2, ui.Invoke(() => notifications.Count));
    }

    [Fact]
    public void BetweenUpdates_EveryReadAnswersFromTheCopy_NotTheChangedCollection()
    {
        using var ui = new TestUiThread();
        var clock = new ManualTimeProvider();
        var items = NewItems(3);
        var source = ui.Invoke(() => NewMarshalingSource(items, clock));

        OnWorker(() =>
        {
            items.Clear();
            items.Add(NewItem(7));
        });

        // The collection holds one item; the grid still reads the three it copied.
        Assert.Equal(new[] { "Item 0", "Item 1", "Item 2" }, Names(ui, source));
        Assert.Equal(3, ui.Invoke(() => source.ItemCount));
        Assert.Equal(2, ui.Invoke(() => source.GetCellValue(2, source.Columns[1])));
        Assert.Equal(3, ui.Invoke(() => source.GetUniqueColumnValues(source.Columns[0]).Count));

        clock.Advance(Interval);
        Assert.Equal(new[] { "Item 7" }, Names(ui, source));
        Assert.Equal(1, ui.Invoke(() => source.ItemCount));
    }

    [Fact]
    public void TheUiThread_ReadsTheCollection_OnlyWhileHoldingTheSyncRoot()
    {
        using var ui = new TestUiThread();
        var clock = new ManualTimeProvider();
        var syncRoot = new object();
        var items = new GuardedList(syncRoot, ui.ManagedThreadId);
        for (int i = 0; i < 5; i++) items.Add(NewItem(i));
        var source = ui.Invoke(() => NewMarshalingSource(items, clock, syncRoot));
        var selection = ui.Invoke(() => new KumikoSelectionModel(source));

        OnWorker(() =>
        {
            for (int i = 5; i < 25; i++)
                lock (syncRoot) items.Add(NewItem(i));
            lock (syncRoot) items.RemoveAt(0);
        });
        clock.Advance(Interval);

        Assert.Equal(24, ui.Invoke(() => source.RowCount));
        ui.Invoke(() =>
        {
            // What a frame, a tap and the selection read.
            for (int r = 0; r < source.RowCount; r++)
            {
                _ = source.GetItem(r);
                _ = source.GetCellValue(r, source.Columns[0]);
            }
            _ = source.ItemCount;
            selection.SelectAll();
            _ = source.GetUniqueColumnValues(source.Columns[0]);
            // The grid's own changes to the collection (row deletion, row drag) take the lock as well.
            source.RemoveItems(new object[] { source.GetItem(3) });
            source.ReorderRow(0, 2);
        });

        Assert.True(items.LockedUiReads > 0); // the copies were taken under the lock
        Assert.Equal(0, items.UnlockedUiReads);
        Assert.Equal(23, ui.Invoke(() => source.RowCount));
    }

    [Fact]
    public void SelectionAndTheCurrentCell_FollowTheirItems_ThroughAMarshaledUpdate()
    {
        using var ui = new TestUiThread();
        var clock = new ManualTimeProvider();
        var items = NewItems(10);
        var source = ui.Invoke(() => NewMarshalingSource(items, clock));
        var selection = ui.Invoke(() => new KumikoSelectionModel(source));
        var picked = items[6];
        var other = items[2];
        ui.Invoke(() =>
        {
            selection.Select(picked);
            selection.Select(other);
            selection.SetCurrentCell(source.IndexOfItem(picked), 1);
        });

        OnWorker(() =>
        {
            items.Insert(0, NewItem(100));
            items.Insert(0, NewItem(101));
            items.RemoveAt(items.Count - 1);
        });
        // Until the update nothing moved.
        Assert.Equal(new CellPosition(6, 1), ui.Invoke(() => selection.CurrentCell));
        clock.Advance(Interval);

        var (current, currentItem, selected) = ui.Invoke(() =>
            (selection.CurrentCell, selection.CurrentItem, selection.SelectedItems.ToArray()));
        Assert.Equal(new CellPosition(8, 1), current);
        Assert.Same(picked, currentItem);
        Assert.Equal(2, selected.Length);
        Assert.Contains(other, selected);
        Assert.Equal(new[] { 4, 8 }, ui.Invoke(() => selection.SelectedRows.OrderBy(r => r).ToArray()));
    }

    [Fact]
    public async Task ALargeSource_RebuildsInTheBackground_FromTheUpdatesCopy()
    {
        using var ui = new TestUiThread();
        var clock = new ManualTimeProvider();
        var items = NewItems(50);
        var source = ui.Invoke(() =>
        {
            var s = NewMarshalingSource(items, clock);
            s.BackgroundRebuildThreshold = 20;
            s.ToggleSort(s.Columns[1]);
            return s;
        });
        await ui.Invoke(source.WhenViewUpdatedAsync).WaitAsync(Timeout);

        OnWorker(() =>
        {
            items.Add(new Item { Name = "Smallest", Quantity = -5 });
            items.RemoveAt(0);
        });
        clock.Advance(Interval);
        await ui.Invoke(source.WhenViewUpdatedAsync).WaitAsync(Timeout);

        Assert.Equal(50, ui.Invoke(() => source.RowCount));
        Assert.Equal("Smallest", ui.Invoke(() => ((Item)source.GetItem(0)).Name));
        Assert.True(ui.Invoke(() => source.BackgroundBuildsStarted) >= 2);
    }

    [Fact]
    public void ChangesOnTheSourcesOwnThread_AreHandledAsUsual()
    {
        using var ui = new TestUiThread();
        var clock = new ManualTimeProvider();
        var items = NewItems(3);
        var source = ui.Invoke(() => NewMarshalingSource(items, clock));
        var notifications = new List<KumikoViewChangeKind>();
        ui.Invoke(() => source.ViewChanged += (_, e) => notifications.Add(e.Kind));

        ui.Invoke(() => items.Add(NewItem(3)));
        Assert.Equal(4, ui.Invoke(() => source.RowCount)); // at once, incrementally, without a timer
        Assert.Equal(new[] { KumikoViewChangeKind.Insert }, ui.Invoke(() => notifications.ToArray()));
        Assert.Equal(0, clock.PendingTimers);
    }

    [Fact]
    public void SwitchingModesAtRuntime_ChangesWhatABackgroundChangeDoes()
    {
        using var ui = new TestUiThread();
        var clock = new ManualTimeProvider();
        var items = NewItems(3);
        var source = ui.Invoke(() =>
        {
            var s = new KumikoSource { CrossThreadTimeProvider = clock };
            s.SetColumns(NewColumns());
            s.SetItems(items);
            return s;
        });

        Assert.Throws<InvalidOperationException>(() => OnWorker(() => items.Add(NewItem(3))));
        Assert.Equal(4, ui.Invoke(() => source.RowCount));

        ui.Invoke(() => source.CrossThreadChanges = KumikoCrossThreadChanges.Marshal);
        OnWorker(() => items.Add(NewItem(4)));
        Assert.Equal(4, ui.Invoke(() => source.RowCount)); // pending, reads answer from the copy

        // Back to Reject: the pending update still applies, and the next change throws again.
        ui.Invoke(() => source.CrossThreadChanges = KumikoCrossThreadChanges.Reject);
        clock.Advance(Interval);
        Assert.Equal(5, ui.Invoke(() => source.RowCount));
        Assert.Throws<InvalidOperationException>(() => OnWorker(() => items.Add(NewItem(5))));
        Assert.Equal(6, ui.Invoke(() => source.RowCount));
    }

    [Fact]
    public void AZeroInterval_PostsTheUpdateAtOnce()
    {
        using var ui = new TestUiThread();
        var clock = new ManualTimeProvider();
        var items = NewItems(3);
        var source = ui.Invoke(() => NewMarshalingSource(items, clock, interval: TimeSpan.Zero));

        OnWorker(() => items.Add(NewItem(3)));
        Assert.Equal(0, clock.PendingTimers);
        Assert.Equal(4, ui.Invoke(() => source.RowCount)); // the update was queued before this read
    }

    [Fact]
    public void WithoutAContextOrADispatcher_PendingChangesApplyOnTheNextRefresh()
    {
        using var ui = new TestUiThread(installContext: false);
        var clock = new ManualTimeProvider();
        var items = NewItems(3);
        var source = ui.Invoke(() => NewMarshalingSource(items, clock));

        OnWorker(() => items.Add(NewItem(3)));
        Assert.Equal(0, clock.PendingTimers); // nowhere to post to
        Assert.Equal(3, ui.Invoke(() => source.RowCount));
        Assert.Equal(4, ui.Invoke(() => { source.Refresh(); return source.RowCount; }));
        Assert.False(ui.Invoke(() => source.IsCrossThreadUpdatePending));
    }

    [Fact]
    public void WithoutAContext_TheHostsDispatcherCarriesTheUpdate()
    {
        using var ui = new TestUiThread(installContext: false);
        var clock = new ManualTimeProvider();
        var items = NewItems(3);
        var source = ui.Invoke(() =>
        {
            var s = NewMarshalingSource(items, clock);
            s.HostContext = new KumikoDispatcherContext(ui.Post); // what the MAUI and Uno grids supply
            return s;
        });

        OnWorker(() => items.Add(NewItem(3)));
        clock.Advance(Interval);
        Assert.Equal(4, ui.Invoke(() => source.RowCount));
        // The host context only carries updates: rebuilds stay synchronous on a thread without a context.
        Assert.False(ui.Invoke(() => source.IsViewUpdatePending));
    }

    [Fact]
    public void AnUpdateArrivingAfterDetachOrDispose_DoesNothing()
    {
        using var ui = new TestUiThread();
        var clock = new ManualTimeProvider();
        var items = NewItems(3);
        var source = ui.Invoke(() => NewMarshalingSource(items, clock));

        OnWorker(() => items.Add(NewItem(3)));
        ui.Invoke(source.Detach);
        clock.Advance(Interval);
        Assert.Equal(3, ui.Invoke(() => source.RowCount));
        ui.Invoke(source.Attach); // re-reads everything
        Assert.Equal(4, ui.Invoke(() => source.RowCount));

        OnWorker(() => items.Add(NewItem(4)));
        ui.Invoke(source.Dispose);
        clock.Advance(Interval);
        Assert.Equal(0, ui.Invoke(() => source.RowCount));
    }

    /// <summary>
    /// An observable list that counts element reads made on the UI thread with and without holding the sync root.
    /// <c>Count</c> is not counted: reading it is a single field read the source does without the lock.
    /// </summary>
    private sealed class GuardedList(object syncRoot, int uiThreadId) : IList, INotifyCollectionChanged
    {
        private readonly List<object?> _items = new();
        private int _lockedUiReads, _unlockedUiReads;

        public int LockedUiReads => Volatile.Read(ref _lockedUiReads);
        public int UnlockedUiReads => Volatile.Read(ref _unlockedUiReads);

        public event NotifyCollectionChangedEventHandler? CollectionChanged;

        private void Read()
        {
            if (Environment.CurrentManagedThreadId != uiThreadId) return;
            if (Monitor.IsEntered(syncRoot)) Interlocked.Increment(ref _lockedUiReads);
            else Interlocked.Increment(ref _unlockedUiReads);
        }

        public object? this[int index]
        {
            get { Read(); return _items[index]; }
            set => throw new NotSupportedException();
        }

        public int Count => _items.Count;
        public bool IsReadOnly => false;
        public bool IsFixedSize => false;
        public bool IsSynchronized => false;
        public object SyncRoot => syncRoot;

        public int Add(object? value)
        {
            _items.Add(value);
            CollectionChanged?.Invoke(this,
                new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, value, _items.Count - 1));
            return _items.Count - 1;
        }

        public void Insert(int index, object? value)
        {
            _items.Insert(index, value);
            CollectionChanged?.Invoke(this,
                new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, value, index));
        }

        public void RemoveAt(int index)
        {
            var old = _items[index];
            _items.RemoveAt(index);
            CollectionChanged?.Invoke(this,
                new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, old, index));
        }

        public void Remove(object? value)
        {
            int index = _items.IndexOf(value);
            if (index >= 0) RemoveAt(index);
        }

        public void Clear() => throw new NotSupportedException();
        public bool Contains(object? value) { Read(); return _items.Contains(value); }
        public int IndexOf(object? value) { Read(); return _items.IndexOf(value); }

        public void CopyTo(Array array, int index)
        {
            Read();
            ((ICollection)_items).CopyTo(array, index);
        }

        public IEnumerator GetEnumerator()
        {
            Read();
            return _items.GetEnumerator();
        }
    }
}
