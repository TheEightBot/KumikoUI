using System.Collections.Specialized;
using System.ComponentModel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests;

/// <summary>
/// The <see cref="IBindingList"/> adapter of <see cref="KumikoSource"/> (#362, spec #107 section 8.5): every
/// <see cref="ListChangedType"/> of a <see cref="BindingList{T}"/> reaches the view, a change raised both as
/// <c>ListChanged</c> and as the item's <c>PropertyChanged</c> is handled once, a collection that also raises
/// <see cref="INotifyCollectionChanged"/> is observed through that event only, and the source stops listening on
/// <c>SetItems</c>, <c>Detach</c> and <c>Dispose</c>.
/// </summary>
public class BindingListAdapterTests
{
    private sealed class Fixture
    {
        public Fixture(BindingList<Person>? people = null)
        {
            People = people ?? new BindingList<Person>
            {
                new() { Name = "Alice", Age = 30, Department = "Engineering" },
                new() { Name = "Bob", Age = 25, Department = "Marketing" },
                new() { Name = "Charlie", Age = 35, Department = "Engineering" },
            };
            Source.SetColumns(new[] { Name, Age, Department });
            Source.SetItems(People);
            Source.ViewChanged += (_, e) => Events.Add(e);
        }

        public BindingList<Person> People { get; }
        public KumikoSource Source { get; } = new();
        public KumikoColumn Name { get; } = new() { Header = "Name", PropertyName = "Name" };
        public KumikoColumn Age { get; } = new() { Header = "Age", PropertyName = "Age", ColumnType = KumikoColumnType.Numeric };
        public KumikoColumn Department { get; } = new() { Header = "Department", PropertyName = "Department" };
        public List<KumikoViewChangedEventArgs> Events { get; } = new();

        public KumikoViewChangeKind[] Kinds => Events.Select(e => e.Kind).ToArray();

        public string[] Names() =>
            Enumerable.Range(0, Source.RowCount).Select(r => (string)Source.GetCellValue(r, Name)!).ToArray();
    }

    // ── ListChangedType mapping ───────────────────────────────────

    [Fact]
    public void ItemAdded_InsertsTheRow_Incrementally()
    {
        var f = new Fixture();

        f.People.Insert(1, new Person { Name = "Zed", Age = 50 });

        Assert.Equal(new[] { "Alice", "Zed", "Bob", "Charlie" }, f.Names());
        var change = Assert.Single(f.Events);
        Assert.Equal(KumikoViewChangeKind.Insert, change.Kind);
    }

    [Fact]
    public void ItemAdded_TracksTheNewItem()
    {
        var f = new Fixture();
        var zed = new Person { Name = "Zed" };
        f.People.Add(zed);
        f.Events.Clear();

        zed.Name = "Zoe";

        Assert.Equal("Zoe", f.Names()[^1]);
        Assert.Equal(new[] { KumikoViewChangeKind.Redraw }, f.Kinds);
    }

    [Fact]
    public void ItemAdded_UnderASort_PutsTheRowInSortedPosition()
    {
        var f = new Fixture();
        f.Source.SetSort(f.Age, KumikoSortDirection.Ascending);
        f.Events.Clear();

        f.People.Add(new Person { Name = "Young", Age = 1 });

        Assert.Equal("Young", f.Names()[0]);
        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, f.Kinds);
    }

    [Fact]
    public void ItemDeleted_RemovesTheRow_AndStopsTrackingTheItem()
    {
        var f = new Fixture();
        var bob = f.People[1];

        f.People.RemoveAt(1);

        Assert.Equal(new[] { "Alice", "Charlie" }, f.Names());
        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, f.Kinds);

        f.Events.Clear();
        bob.Name = "Robert";
        Assert.Empty(f.Events);
    }

    [Fact]
    public void ItemChanged_FromTheItemsPropertyChanged_IsHandledOnce()
    {
        // BindingList<T> relays the item's PropertyChanged as ListChanged.ItemChanged with the property: one redraw.
        var f = new Fixture();

        f.People[0].Name = "Alicia";

        Assert.Equal("Alicia", f.Names()[0]);
        Assert.Equal(new[] { KumikoViewChangeKind.Redraw }, f.Kinds);
    }

    [Fact]
    public void ItemChanged_OfASortedProperty_RebuildsOnce()
    {
        var f = new Fixture();
        f.Source.SetSort(f.Age, KumikoSortDirection.Ascending);
        f.Events.Clear();

        f.People[0].Age = 99; // Alice

        Assert.Equal(new[] { "Bob", "Charlie", "Alice" }, f.Names());
        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, f.Kinds);
    }

    [Fact]
    public void ResetItem_WithoutAView_Redraws()
    {
        var f = new Fixture();

        f.People.ResetItem(0); // ItemChanged without a property, for the same instance

        Assert.Equal(new[] { KumikoViewChangeKind.Redraw }, f.Kinds);
    }

    [Fact]
    public void ResetItem_OfItemsWithoutPropertyChanged_ShowsTheNewValues()
    {
        var list = new BindingList<Plain> { new() { Value = 1 } };
        var value = new KumikoColumn { Header = "Value", PropertyName = "Value", ColumnType = KumikoColumnType.Numeric };
        var source = new KumikoSource();
        source.SetColumns(new[] { value });
        source.SetItems(list);
        source.PrepareCellTextCache(0, 10);
        Assert.Equal("1", source.GetCachedCellText(0, source.GetItem(0), value, out _));

        list[0].Value = 7;
        list.ResetItem(0);

        Assert.Equal("7", source.GetCachedCellText(0, source.GetItem(0), value, out _));
    }

    [Fact]
    public void ResetItem_UnderASort_Rebuilds()
    {
        var f = new Fixture();
        f.Source.SetSort(f.Age, KumikoSortDirection.Descending);
        f.Events.Clear();

        f.People.ResetItem(1);

        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, f.Kinds);
    }

    [Fact]
    public void ReplacedItem_ShowsTheNewItem_AndTracksOnlyIt()
    {
        var f = new Fixture();
        var old = f.People[0];
        var replacement = new Person { Name = "New", Age = 1 };

        f.People[0] = replacement; // ItemChanged without a property, for a new instance

        Assert.Equal("New", f.Names()[0]);
        f.Events.Clear();
        old.Name = "Gone";
        Assert.Empty(f.Events);
        replacement.Name = "Newer";
        Assert.Equal("Newer", f.Names()[0]);
        Assert.Equal(new[] { KumikoViewChangeKind.Redraw }, f.Kinds);
    }

    [Fact]
    public void ResetBindings_RebuildsTheView()
    {
        var f = new Fixture();
        f.People.RaiseListChangedEvents = false;
        f.People.RemoveAt(0);
        f.People.Add(new Person { Name = "Dora" });
        f.People.RaiseListChangedEvents = true;

        f.People.ResetBindings();

        Assert.Equal(new[] { "Bob", "Charlie", "Dora" }, f.Names());
        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, f.Kinds);
    }

    [Fact]
    public void AddNew_ThenCancelNew_LeavesTheOriginalRows()
    {
        var f = new Fixture();

        var added = f.People.AddNew();
        Assert.Equal(4, f.Source.RowCount);
        f.People.CancelNew(f.People.IndexOf(added));

        Assert.Equal(new[] { "Alice", "Bob", "Charlie" }, f.Names());
    }

    [Fact]
    public void ItemChanged_WithAProperty_ForItemsWithoutPropertyChanged_UpdatesTheView()
    {
        var list = new RelayingBindingList { new Plain { Value = 2 }, new Plain { Value = 1 } };
        var value = new KumikoColumn { Header = "Value", PropertyName = "Value", ColumnType = KumikoColumnType.Numeric };
        var source = new KumikoSource();
        source.SetColumns(new[] { value });
        source.SetItems(list);
        source.SetSort(value, KumikoSortDirection.Ascending);
        var kinds = new List<KumikoViewChangeKind>();
        source.ViewChanged += (_, e) => kinds.Add(e.Kind);

        list[0].Value = 0;
        list.RaiseValueChanged(0);

        Assert.Equal(0, source.GetCellValue(0, value));
        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, kinds);
    }

    // ── Grid-initiated changes ────────────────────────────────────

    [Fact]
    public void RemoveItems_OnABindingList_RebuildsOnce()
    {
        var f = new Fixture();

        var result = f.Source.RemoveItems(new object[] { f.People[0], f.People[2] });

        Assert.Equal(KumikoRemoveResult.Removed, result);
        Assert.Equal(new[] { "Bob" }, f.Names());
        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, f.Kinds);
    }

    [Fact]
    public void ReorderRow_OnABindingList_RebuildsOnce()
    {
        var f = new Fixture();

        var result = f.Source.ReorderRow(0, 2);

        Assert.Equal(KumikoReorderResult.Moved, result);
        Assert.Equal(new[] { "Bob", "Charlie", "Alice" }, f.Names());
        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, f.Kinds);
    }

    // ── Both kinds of notification ────────────────────────────────

    [Fact]
    public void ACollectionWithBothEvents_IsObservedThroughCollectionChangedOnly()
    {
        var list = new DualNotifyingList
        {
            new Person { Name = "Alice" },
            new Person { Name = "Bob" },
        };
        var f = new Fixture(list);

        list.Add(new Person { Name = "Carol" });

        Assert.Equal(new[] { "Alice", "Bob", "Carol" }, f.Names());
        var change = Assert.Single(f.Events);
        Assert.Equal(KumikoViewChangeKind.Insert, change.Kind);
    }

    // ── Unsubscribing ─────────────────────────────────────────────

    [Fact]
    public void SetItems_StopsObservingThePreviousList()
    {
        var f = new Fixture();
        var previous = f.People;
        f.Source.SetItems(new BindingList<Person> { new() { Name = "Other" } });
        f.Events.Clear();

        previous.Add(new Person { Name = "Late" });
        previous.RemoveAt(0);

        Assert.Empty(f.Events);
        Assert.Equal(new[] { "Other" }, f.Names());
    }

    [Fact]
    public void Detach_StopsObserving_AndAttachResumes()
    {
        var f = new Fixture();
        f.Source.Detach();

        f.People.Add(new Person { Name = "WhileDetached" });
        Assert.Empty(f.Events);

        f.Source.Attach();
        Assert.Equal(4, f.Source.RowCount);
        f.Events.Clear();

        f.People.Add(new Person { Name = "AfterAttach" });
        Assert.Equal(new[] { KumikoViewChangeKind.Insert }, f.Kinds);
        Assert.Equal("AfterAttach", f.Names()[^1]);
    }

    [Fact]
    public void Dispose_StopsObserving()
    {
        var f = new Fixture();
        f.Source.Dispose();
        f.Events.Clear();

        f.People.Add(new Person { Name = "Late" });
        f.People.ResetBindings();

        Assert.Empty(f.Events);
        Assert.Equal(0, f.Source.RowCount);
    }

    [Fact]
    public async Task ListChanged_FromAnotherThread_IsRejected_AndTheViewResyncsOnTheUiThread()
    {
        using var ui = new TestUiThread();
        var f = ui.Invoke(() => new Fixture());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Task.Run(() => f.People.Add(new Person { Name = "Foreign" })));

        Assert.Equal(KumikoSource.WrongThreadMessage, ex.Message);
        Assert.Equal(4, ui.Invoke(() => f.Source.RowCount));
        // The count was re-read on the UI thread, so the next add is incremental again.
        ui.Invoke(() => f.People.Add(new Person { Name = "Local" }));
        Assert.Equal("Local", ui.Invoke(() => f.Names()[^1]));
        Assert.Equal(KumikoViewChangeKind.Insert, ui.Invoke(() => f.Events[^1].Kind));
    }

    // ── Test types ────────────────────────────────────────────────

    /// <summary>An item without <see cref="INotifyPropertyChanged"/>.</summary>
    private sealed class Plain
    {
        public int Value { get; set; }
    }

    /// <summary>A binding list that reports a property change of an item that has no change event of its own.</summary>
    private sealed class RelayingBindingList : BindingList<Plain>
    {
        private static readonly PropertyDescriptor s_value = TypeDescriptor.GetProperties(typeof(Plain))[nameof(Plain.Value)]!;

        public void RaiseValueChanged(int index) =>
            OnListChanged(new ListChangedEventArgs(ListChangedType.ItemChanged, index, s_value));
    }

    /// <summary>A binding list that also raises <see cref="INotifyCollectionChanged"/> for every add.</summary>
    private sealed class DualNotifyingList : BindingList<Person>, INotifyCollectionChanged
    {
        public event NotifyCollectionChangedEventHandler? CollectionChanged;

        protected override void InsertItem(int index, Person item)
        {
            base.InsertItem(index, item);
            CollectionChanged?.Invoke(this,
                new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, item, index));
        }
    }
}
