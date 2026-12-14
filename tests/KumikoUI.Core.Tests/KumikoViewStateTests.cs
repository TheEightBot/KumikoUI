using System.Runtime.CompilerServices;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests;

/// <summary>
/// <see cref="KumikoViewState"/> and the binder the MAUI and Uno grids use for their <c>ViewState</c> property (#393):
/// the state is applied in one rebuild, user changes are written back without being applied again, two sources bound
/// to one state follow each other without looping, and the state round-trips through <see cref="KumikoLayoutState"/>.
/// </summary>
public class KumikoViewStateTests
{
    private sealed class Row
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public string City { get; set; } = "";
    }

    private static readonly List<Row> Rows = Enumerable.Range(0, 30).Select(i => new Row
    {
        Name = $"N{i:D2}",
        Age = 20 + i % 7,
        City = (i % 3) switch { 0 => "Oslo", 1 => "Rome", _ => "Lima" },
    }).ToList();

    private static KumikoColumn[] NewColumns(params string[] names) => names.Select(n => new KumikoColumn
    {
        Header = n,
        PropertyName = n,
        ColumnType = n == "Age" ? KumikoColumnType.Numeric : KumikoColumnType.Text,
    }).ToArray();

    private static KumikoSource NewSource(params string[] names)
    {
        var source = new KumikoSource();
        source.SetColumns(NewColumns(names.Length == 0 ? new[] { "Name", "Age", "City" } : names));
        source.SetItems(Rows);
        return source;
    }

    private static KumikoColumn Col(KumikoSource source, string name) => source.Columns.Single(c => c.PropertyName == name);

    private static List<Row> Data(KumikoSource source) =>
        Enumerable.Range(0, source.RowCount).Where(r => !source.IsNonDataRow(r)).Select(r => (Row)source.GetItem(r)).ToList();

    /// <summary>Counts the rebuilds a source raises.</summary>
    private static Func<int> CountRebuilds(KumikoSource source)
    {
        int count = 0;
        source.ViewChanged += (_, e) => { if (e.Kind == KumikoViewChangeKind.Rebuild) count++; };
        return () => count;
    }

    private static KumikoViewState OrdersView()
    {
        var state = new KumikoViewState();
        using (state.DeferChanges())
        {
            state.Sorts.Add(new KumikoSortState("Age", KumikoSortDirection.Descending));
            state.Sorts.Add(new KumikoSortState("Name", KumikoSortDirection.Ascending));
            state.Filters.Add(KumikoColumnFilterState.FromValues("City", new[] { "Oslo", "Rome" }));
            state.Groups.Add(new GroupDescription("City"));
            state.Predicate = item => ((Row)item).Age != 21;
        }
        return state;
    }

    // ── The state itself ──────────────────────────────────────────

    [Fact]
    public void EveryChange_RaisesChangedAndIncrementsVersion_AndDeferChangesRaisesOnce()
    {
        var state = new KumikoViewState();
        int changed = 0;
        var properties = new List<string?>();
        state.Changed += (_, _) => changed++;
        state.PropertyChanged += (_, e) => properties.Add(e.PropertyName);

        state.Sorts.Add(new KumikoSortState("Name", KumikoSortDirection.Ascending));
        Assert.Equal(1, changed);
        Assert.Equal(1, state.Version);

        using (state.DeferChanges())
        {
            state.Sorts.Clear();
            state.Groups.Add(new GroupDescription("City"));
            using (state.DeferChanges()) state.Predicate = _ => true;
            Assert.Equal(1, changed); // nothing until the outermost scope ends
        }
        Assert.Equal(2, changed);
        Assert.Equal(2, state.Version);
        Assert.Contains(nameof(KumikoViewState.Predicate), properties);
        Assert.Contains(nameof(KumikoViewState.Version), properties);

        using (state.DeferChanges()) { } // no change, no notification
        Assert.Equal(2, changed);

        state.Clear();
        Assert.Equal(3, changed);
        Assert.Empty(state.Sorts);
        Assert.Empty(state.Groups);
        Assert.Null(state.Predicate);
    }

    [Fact]
    public void ToLayoutState_AndFromLayoutState_RoundTripThroughJson()
    {
        var state = OrdersView();
        state.Filters.Add(KumikoColumnFilterState.FromCondition("Age",
            new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 22 }));

        var json = state.ToLayoutState().ToJson();
        var back = KumikoViewState.FromLayoutState(KumikoLayoutState.FromJson(json));

        Assert.Equal(state.Sorts, back.Sorts);
        // One layout column per sorted or filtered column, in the order they first appear (sorts first).
        Assert.Equal(new[] { "Age", "City" }, back.Filters.Select(f => f.ColumnKey));
        Assert.Equal(NumericFilterOperator.GreaterThan, back.Filters[0].Filter.Condition1!.NumericOperator);
        Assert.Equal("22", back.Filters[0].Filter.Condition1!.Value);
        Assert.Equal(new[] { "Oslo", "Rome" }, back.Filters[1].Filter.SelectedValues);
        Assert.Equal("City", Assert.Single(back.Groups).PropertyName);
        Assert.Null(back.Predicate); // a delegate is not saved
    }

    [Fact]
    public void FromLayoutState_ReadsTheViewPartsOfAWholeGridLayout()
    {
        var source = NewSource();
        source.SetSort(Col(source, "City"), KumikoSortDirection.Ascending, 1);
        source.SetSort(Col(source, "Age"), KumikoSortDirection.Descending, 2);
        source.SetColumnFilter(Col(source, "Name"), new FilterDescription(Col(source, "Name")) { SelectedValues = new() { "N01" } });
        source.AddGroupDescription(new GroupDescription("City") { GroupSortDirection = KumikoSortDirection.Descending });

        var state = KumikoViewState.FromLayoutState(KumikoLayoutState.Capture(source));

        Assert.Equal(new[]
        {
            new KumikoSortState("City", KumikoSortDirection.Ascending),
            new KumikoSortState("Age", KumikoSortDirection.Descending),
        }, state.Sorts);
        Assert.Equal("Name", Assert.Single(state.Filters).ColumnKey);
        Assert.Equal(KumikoSortDirection.Descending, Assert.Single(state.Groups).GroupSortDirection);
    }

    // ── The grid reads ────────────────────────────────────────────

    [Fact]
    public void Binding_AppliesSortFiltersPredicateAndGrouping_InOneRebuild()
    {
        var source = NewSource();
        var rebuilds = CountRebuilds(source);
        var binder = new KumikoViewStateBinder(source);

        binder.SetState(OrdersView());

        Assert.Equal(1, rebuilds());
        Assert.Equal(new[] { "Age", "Name" }, source.ActiveSortColumns.Select(c => c.PropertyName));
        Assert.Equal(KumikoSortDirection.Descending, Col(source, "Age").SortDirection);
        Assert.Equal("City", Assert.Single(source.ActiveFilters).Column.PropertyName);
        Assert.Equal("City", Assert.Single(source.GroupDescriptions).PropertyName);
        var rows = Data(source);
        Assert.All(rows, r => Assert.True(r.City is "Oslo" or "Rome" && r.Age != 21));
        Assert.Equal(Rows.Count(r => r.City is "Oslo" or "Rome" && r.Age != 21), rows.Count);
    }

    [Fact]
    public void ChangingTheStateLater_ReappliesIt_OneRebuildPerChangeOrBatch()
    {
        var source = NewSource();
        var binder = new KumikoViewStateBinder(source);
        var state = OrdersView();
        binder.SetState(state);
        var rebuilds = CountRebuilds(source);

        state.Sorts[0] = new KumikoSortState("Age", KumikoSortDirection.Ascending);
        Assert.Equal(1, rebuilds());
        Assert.Equal(KumikoSortDirection.Ascending, Col(source, "Age").SortDirection);

        using (state.DeferChanges())
        {
            state.Sorts.Clear();
            state.Filters.Clear();
            state.Groups.Clear();
            state.Predicate = null;
        }
        Assert.Equal(2, rebuilds());
        Assert.Empty(source.ActiveSortColumns);
        Assert.Empty(source.ActiveFilters);
        Assert.Empty(source.GroupDescriptions);
        Assert.Equal(Rows.Count, source.RowCount);
    }

    [Fact]
    public void AStateThatMatchesTheSource_CostsNoRebuild()
    {
        var source = NewSource();
        var binder = new KumikoViewStateBinder(source);
        binder.SetState(OrdersView());
        var rebuilds = CountRebuilds(source);

        binder.Apply();

        Assert.Equal(0, rebuilds());
    }

    [Fact]
    public void UnknownColumns_AreKeptInTheState_AndAppliedWhenTheColumnAppears()
    {
        var source = NewSource("Name", "City");
        var binder = new KumikoViewStateBinder(source);
        var state = OrdersView();
        binder.SetState(state);

        Assert.Equal(new[] { "Name" }, source.ActiveSortColumns.Select(c => c.PropertyName)); // Age is unknown
        Assert.Equal(2, state.Sorts.Count);

        // The user sorts: the known part is rewritten, the unknown entry stays.
        source.ToggleSort(Col(source, "City"));
        Assert.Equal(new[]
        {
            new KumikoSortState("City", KumikoSortDirection.Ascending),
            new KumikoSortState("Age", KumikoSortDirection.Descending),
        }, state.Sorts);

        // The column arrives (a page recreated, columns generated later): the state wins, in one rebuild.
        var rebuilds = CountRebuilds(source);
        source.SetColumns(NewColumns("Name", "Age", "City"));
        Assert.Equal(1, rebuilds());
        Assert.Equal(new[] { "City", "Age" }, source.ActiveSortColumns.Select(c => c.PropertyName));
        Assert.Equal("City", Assert.Single(source.ActiveFilters).Column.PropertyName);
    }

    [Fact]
    public void AColumnThatDoesNotAllowFiltering_IgnoresItsFilter_AndTheEntryIsKept()
    {
        var source = new KumikoSource();
        var columns = NewColumns("Name", "Age", "City");
        columns[2].AllowFiltering = false;
        source.SetColumns(columns);
        source.SetItems(Rows);
        var binder = new KumikoViewStateBinder(source);
        var state = OrdersView();
        binder.SetState(state);

        Assert.Empty(source.ActiveFilters);
        source.ToggleSort(Col(source, "Name"));
        Assert.Equal("City", Assert.Single(state.Filters).ColumnKey);
    }

    // ── The grid writes ───────────────────────────────────────────

    [Fact]
    public void UserSortFilterAndGroupChanges_AreWrittenBack_WithoutApplyingTheStateAgain()
    {
        var source = NewSource();
        var binder = new KumikoViewStateBinder(source);
        var state = OrdersView();
        binder.SetState(state);
        var rebuilds = CountRebuilds(source);
        int changed = 0;
        state.Changed += (_, _) => changed++;

        source.ToggleSort(Col(source, "City")); // a header tap: single sort
        Assert.Equal(1, rebuilds());
        Assert.Equal(1, changed);
        Assert.Equal(new[] { new KumikoSortState("City", KumikoSortDirection.Ascending) }, state.Sorts);

        var name = Col(source, "Name");
        source.SetColumnFilter(name, new FilterDescription(name)
        {
            Condition1 = new FilterCondition { TextOperator = TextFilterOperator.StartsWith, Value = "N1" },
        });
        Assert.Equal(2, rebuilds());
        Assert.Equal(new[] { "Name", "City" }, state.Filters.Select(f => f.ColumnKey)); // in column order
        Assert.Equal("N1", state.Filters[0].Filter.Condition1!.Value);

        source.RemoveGroupDescription("City"); // a grouping panel chip
        Assert.Empty(state.Groups);

        source.ClearAllFilters(); // also clears the predicate
        Assert.Empty(state.Filters);
        Assert.Null(state.Predicate);
        Assert.Equal(4, rebuilds());
        Assert.Equal(4, changed);
    }

    [Fact]
    public void AnUnchangedFilterEntry_IsKeptAsTheSameObject()
    {
        var source = NewSource();
        var binder = new KumikoViewStateBinder(source);
        var state = OrdersView();
        binder.SetState(state);
        var cityFilter = state.Filters[0];

        source.ToggleSort(Col(source, "Name"));

        Assert.Same(cityFilter, Assert.Single(state.Filters));
    }

    [Fact]
    public void ACanceledUserSort_WritesNothing()
    {
        var source = NewSource();
        var binder = new KumikoViewStateBinder(source);
        var state = OrdersView();
        binder.SetState(state);
        int version = state.Version;
        source.SortColumnsChanging += (_, e) => e.Cancel = true;

        source.ToggleSort(Col(source, "City"));

        Assert.Equal(version, state.Version);
        Assert.Equal("Age", state.Sorts[0].ColumnKey);
    }

    [Fact]
    public void AChangeBatchedInTheSource_IsWrittenBackOnce()
    {
        var source = NewSource();
        var binder = new KumikoViewStateBinder(source);
        var state = new KumikoViewState();
        binder.SetState(state);
        int changed = 0;
        state.Changed += (_, _) => changed++;

        using (source.BeginUpdate())
        {
            source.SetSort(Col(source, "Name"), KumikoSortDirection.Descending);
            source.AddGroupDescription(new GroupDescription("City"));
            source.SetFilter(_ => true);
        }

        Assert.Equal(1, changed);
        Assert.Equal("Name", Assert.Single(state.Sorts).ColumnKey);
        Assert.Equal("City", Assert.Single(state.Groups).PropertyName);
        Assert.NotNull(state.Predicate);
    }

    [Fact]
    public void ApplyingALayoutToTheSource_IsWrittenBack()
    {
        var source = NewSource();
        var binder = new KumikoViewStateBinder(source);
        var state = OrdersView();
        binder.SetState(state);

        var other = NewSource();
        other.SetSort(Col(other, "Name"), KumikoSortDirection.Descending);
        KumikoLayoutState.Capture(other).ApplyTo(source);

        Assert.Equal(new[] { new KumikoSortState("Name", KumikoSortDirection.Descending) }, state.Sorts);
        Assert.Empty(state.Filters);
        Assert.Empty(state.Groups);
    }

    // ── Sharing ───────────────────────────────────────────────────

    [Fact]
    public void TwoSourcesBoundToOneState_FollowEachOther_WithoutLooping()
    {
        var a = NewSource();
        var b = NewSource();
        var binderA = new KumikoViewStateBinder(a);
        var binderB = new KumikoViewStateBinder(b);
        var state = OrdersView();
        binderA.SetState(state);
        binderB.SetState(state);
        var rebuildsA = CountRebuilds(a);
        var rebuildsB = CountRebuilds(b);
        int changed = 0;
        state.Changed += (_, _) => changed++;

        a.ToggleSort(Col(a, "City")); // the user sorts grid A

        Assert.Equal(1, changed); // A wrote once; B applied and wrote nothing back
        Assert.Equal(1, rebuildsA());
        Assert.Equal(1, rebuildsB());
        Assert.Equal(new[] { "City" }, b.ActiveSortColumns.Select(c => c.PropertyName));

        b.RemoveGroupDescription("City"); // the user removes a grouping in grid B
        Assert.Equal(2, changed);
        Assert.Equal(2, rebuildsA());
        Assert.Equal(2, rebuildsB());
        Assert.Empty(a.GroupDescriptions);

        state.Sorts.Clear(); // the view model changes it: both apply, neither writes
        Assert.Equal(3, changed);
        Assert.Equal(3, rebuildsA());
        Assert.Equal(3, rebuildsB());
        Assert.Empty(a.ActiveSortColumns);
        Assert.Empty(b.ActiveSortColumns);
        Assert.Equal(Data(a).Select(r => r.Name), Data(b).Select(r => r.Name));
    }

    [Fact]
    public void AGroupReversedInOneSource_RebuildsTheOther()
    {
        var a = NewSource();
        var b = NewSource();
        var binderA = new KumikoViewStateBinder(a);
        var binderB = new KumikoViewStateBinder(b);
        var state = new KumikoViewState();
        state.Groups.Add(new GroupDescription("City"));
        binderA.SetState(state);
        binderB.SetState(state);
        var rebuildsB = CountRebuilds(b);

        // Grid A reverses the grouping in place (same description object) and rebuilds.
        a.GroupDescriptions[0].GroupSortDirection = KumikoSortDirection.Descending;
        a.Refresh();

        Assert.Equal(1, rebuildsB());
        var firstHeader = b.GetGroupHeaderInfo(0);
        Assert.Equal("Rome", firstHeader!.Key);
    }

    // ── Lifecycle ─────────────────────────────────────────────────

    [Fact]
    public void Disconnected_IgnoresTheState_AndReconnectAppliesWhatChanged()
    {
        var source = NewSource();
        var binder = new KumikoViewStateBinder(source);
        var state = OrdersView();
        binder.SetState(state);
        var rebuilds = CountRebuilds(source);

        binder.Disconnect();
        state.Sorts.Clear();
        Assert.Equal(0, rebuilds());
        Assert.NotEmpty(source.ActiveSortColumns);

        binder.Reconnect();
        Assert.Equal(1, rebuilds());
        Assert.Empty(source.ActiveSortColumns);

        binder.Disconnect();
        binder.Reconnect(); // nothing changed: nothing to do
        Assert.Equal(1, rebuilds());
    }

    // Not inlined, so no local of the caller keeps the grid's objects reachable
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Source, WeakReference Binder) CreateDisconnectedGrid(KumikoViewState state)
    {
        var source = NewSource();
        var binder = new KumikoViewStateBinder(source);
        binder.SetState(state);
        binder.Disconnect(); // what the hosts' Cleanup / Unloaded do
        return (new WeakReference(source), new WeakReference(binder));
    }

    [Fact]
    public void ADisconnectedGrid_IsNotKeptAliveByTheViewModelsState()
    {
        var state = OrdersView();
        var (source, binder) = CreateDisconnectedGrid(state);
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(source.IsAlive);
        Assert.False(binder.IsAlive);
        GC.KeepAlive(state);
    }

    [Fact]
    public void Unbinding_LeavesTheSourceAsItIs_AndStopsWriting()
    {
        var source = NewSource();
        var binder = new KumikoViewStateBinder(source);
        var state = OrdersView();
        binder.SetState(state);

        binder.SetState(null);
        int version = state.Version;
        source.ToggleSort(Col(source, "City"));
        state.Sorts.Clear();

        Assert.Equal(version + 1, state.Version); // only the view model's own change
        Assert.Equal(new[] { "City" }, source.ActiveSortColumns.Select(c => c.PropertyName));
    }

    [Fact]
    public async Task WithABackgroundRebuild_TheStateIsAppliedOnce_AndTheUserSortIsWrittenBackWhenPublished()
    {
        using var ui = new TestUiThread();
        var many = Enumerable.Range(0, 3000).Select(i => new Row { Name = $"N{i:D4}", Age = i % 50, City = "Oslo" }).ToList();
        var (source, state, rebuilds) = ui.Invoke(() =>
        {
            var s = new KumikoSource { BackgroundRebuildThreshold = 1000 };
            s.SetColumns(NewColumns("Name", "Age", "City"));
            s.SetItems(many);
            return (s, new KumikoViewState(), CountRebuilds(s));
        });
        await ui.Invoke(source.WhenViewUpdatedAsync).WaitAsync(TimeSpan.FromSeconds(60));
        int before = ui.Invoke(rebuilds);

        ui.Invoke(() =>
        {
            var binder = new KumikoViewStateBinder(source);
            state.Sorts.Add(new KumikoSortState("Age", KumikoSortDirection.Descending));
            binder.SetState(state);
            GC.KeepAlive(binder);
        });
        await ui.Invoke(source.WhenViewUpdatedAsync).WaitAsync(TimeSpan.FromSeconds(60));
        Assert.Equal(before + 1, ui.Invoke(rebuilds));
        int version = ui.Invoke(() => state.Version);

        // Read the version in the same UI-thread call: the rebuild publishes through the UI thread, so it cannot
        // land in between.
        int versionAfterToggle = ui.Invoke(() =>
        {
            source.ToggleSort(source.Columns[0]);
            return state.Version;
        });
        Assert.Equal(version, versionAfterToggle); // written when the view is published
        await ui.Invoke(source.WhenViewUpdatedAsync).WaitAsync(TimeSpan.FromSeconds(60));

        Assert.Equal(version + 1, ui.Invoke(() => state.Version));
        Assert.Equal(new[] { new KumikoSortState("Name", KumikoSortDirection.Ascending) }, ui.Invoke(() => state.Sorts.ToArray()));
    }

    [Fact]
    public void PredefinedFilters_AreAFilterChange_AndSurviveTheLayoutRoundTrip()
    {
        var source = NewSource();
        var city = Col(source, "City");
        city.PredefinedFilters.Add(new KumikoPredefinedFilter { Name = "north", Predicate = v => Equals(v, "Oslo") });
        city.PredefinedFilters.Add(new KumikoPredefinedFilter { Name = "south", Predicate = v => Equals(v, "Rome") });
        var state = new KumikoViewState();
        var binder = new KumikoViewStateBinder(source);
        binder.SetState(state);

        source.SetColumnFilter(city, new FilterDescription(city) { PredefinedFilterNames = new HashSet<string> { "north" } });
        Assert.Equal(new[] { "north" }, Assert.Single(state.Filters).Filter.PredefinedFilters);

        // Only the checked predefined filter differs: both directions must see it.
        source.SetColumnFilter(city, new FilterDescription(city) { PredefinedFilterNames = new HashSet<string> { "south" } });
        Assert.Equal(new[] { "south" }, Assert.Single(state.Filters).Filter.PredefinedFilters);
        state.Filters[0] = new KumikoColumnFilterState("City", new KumikoFilterLayoutState { PredefinedFilters = new() { "north" } });
        Assert.Equal(new[] { "north" }, city.ActiveFilter!.PredefinedFilterNames);
        Assert.All(Data(source), r => Assert.Equal("Oslo", r.City));

        var layout = KumikoLayoutState.FromJson(state.ToLayoutState().ToJson());
        var loaded = KumikoViewState.FromLayoutState(layout);
        Assert.Equal(new[] { "north" }, Assert.Single(loaded.Filters).Filter.PredefinedFilters);
    }

    [Fact]
    public void LoadLayoutState_Version1_KeepsTheGroupOrderSetInCode()
    {
        var state = new KumikoViewState();
        state.Groups.Add(new GroupDescription("City") { SortBySummary = new SummaryColumnDescription("Age", SummaryType.Sum) });
        var old = new KumikoLayoutState { Version = 1, Columns = null, Groups = new() { new() { PropertyName = "City" } } };

        state.LoadLayoutState(old);
        Assert.Equal(SummaryType.Sum, state.Groups[0].SortBySummary?.SummaryType);

        old.Version = 2;
        state.LoadLayoutState(old);
        Assert.Null(state.Groups[0].SortBySummary);
    }
}
