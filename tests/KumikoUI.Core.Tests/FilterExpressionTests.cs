using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests;

/// <summary>
/// The cross-column filter expression (#408): nested AND/OR/NOT evaluation, its combination with the column filters
/// and the predicate, column keys, rebuilds on item and column changes, synchronous and background builds, the
/// layout round trip and <see cref="KumikoSource.ClearAllFilters"/>.
/// </summary>
public class FilterExpressionTests
{
    public sealed class Row : INotifyPropertyChanged
    {
        private string _region = "";
        private double _revenue;
        private string _status = "";
        private string _owner = "";
        private bool _active;

        public int Id { get; init; }
        public string Region { get => _region; set => Set(ref _region, value); }
        public double Revenue { get => _revenue; set => Set(ref _revenue, value); }
        public string Status { get => _status; set => Set(ref _status, value); }
        public string Owner { get => _owner; set => Set(ref _owner, value); }
        public bool Active { get => _active; set => Set(ref _active, value); }
        public DateTime Due { get; init; }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    private static readonly string[] Regions = { "West", "East", "North", "South" };
    private static readonly string[] Statuses = { "Open", "Closed", "Pending" };
    private static readonly string[] Owners = { "me", "ana", "bo" };

    private static Row NewRow(int i) => new()
    {
        Id = i,
        Region = Regions[i % Regions.Length],
        Revenue = i * 100_000d,
        Status = Statuses[i % Statuses.Length],
        Owner = Owners[(i / 2) % Owners.Length],
        Active = i % 2 == 0,
        Due = new DateTime(2026, 1, 1).AddDays(i),
    };

    private static ObservableCollection<Row> NewRows(int count) => new(Enumerable.Range(0, count).Select(NewRow));

    private static KumikoColumn[] NewColumns() => new[]
    {
        new KumikoColumn { Header = "Id", PropertyName = nameof(Row.Id), ColumnType = KumikoColumnType.Numeric },
        new KumikoColumn { Header = "Region", PropertyName = nameof(Row.Region) },
        new KumikoColumn { Header = "Revenue", PropertyName = nameof(Row.Revenue), ColumnType = KumikoColumnType.Numeric },
        new KumikoColumn { Header = "Status", PropertyName = nameof(Row.Status) },
        new KumikoColumn { Header = "Owner", PropertyName = nameof(Row.Owner), Key = "owner" },
        new KumikoColumn { Header = "Active", PropertyName = nameof(Row.Active), ColumnType = KumikoColumnType.Boolean },
        new KumikoColumn { Header = "Due", PropertyName = nameof(Row.Due), ColumnType = KumikoColumnType.Date },
    };

    private static KumikoSource NewSource(IEnumerable<Row> rows, int threshold = int.MaxValue)
    {
        var source = new KumikoSource { BackgroundRebuildThreshold = threshold };
        source.SetColumns(NewColumns());
        source.SetItems(rows);
        return source;
    }

    private static List<int> Ids(KumikoSource source)
    {
        var ids = new List<int>(source.RowCount);
        for (int row = 0; row < source.RowCount; row++)
            if (!source.IsNonDataRow(row)) ids.Add(((Row)source.GetItem(row)).Id);
        return ids;
    }

    private static KumikoFilterExpression Text(string key, TextFilterOperator op, string value) =>
        KumikoFilterExpression.Where(key, new FilterCondition { TextOperator = op, Value = value });

    private static KumikoFilterExpression Number(string key, NumericFilterOperator op, double value) =>
        KumikoFilterExpression.Where(key, new FilterCondition { NumericOperator = op, Value = value });

    private static KumikoFilterExpression WestOrOverOneMillion() => KumikoFilterExpression.Or(
        Text(nameof(Row.Region), TextFilterOperator.Equals, "West"),
        Number(nameof(Row.Revenue), NumericFilterOperator.GreaterThan, 1_000_000));

    private static IEnumerable<int> Expected(IEnumerable<Row> rows, Func<Row, bool> predicate) =>
        rows.Where(predicate).Select(r => r.Id);

    // ── Evaluation ───────────────────────────────────────────────

    [Fact]
    public void AnOrGroup_KeepsTheRowsThatMatchAnyChild()
    {
        var rows = NewRows(20);
        var source = NewSource(rows);

        source.SetFilterExpression(WestOrOverOneMillion());

        Assert.Equal(Expected(rows, r => r.Region == "West" || r.Revenue > 1_000_000), Ids(source));
    }

    [Fact]
    public void NestedGroups_AndAndOrAndNot_Evaluate()
    {
        var rows = NewRows(30);
        var source = NewSource(rows);

        // (Status is Open AND Revenue >= 500 000) OR Owner is me, and NOT Region is North
        source.SetFilterExpression(KumikoFilterExpression.And(
            KumikoFilterExpression.Or(
                KumikoFilterExpression.And(
                    Text(nameof(Row.Status), TextFilterOperator.Equals, "Open"),
                    Number(nameof(Row.Revenue), NumericFilterOperator.GreaterThanOrEqual, 500_000)),
                Text("owner", TextFilterOperator.Equals, "me")),
            KumikoFilterExpression.Not(Text(nameof(Row.Region), TextFilterOperator.Equals, "North"))));

        Assert.Equal(
            Expected(rows, r => (r.Status == "Open" && r.Revenue >= 500_000 || r.Owner == "me") && r.Region != "North"),
            Ids(source));
    }

    [Fact]
    public void ANegatedCondition_KeepsTheRowsItRejects()
    {
        var rows = NewRows(12);
        var source = NewSource(rows);
        var condition = Text(nameof(Row.Status), TextFilterOperator.Equals, "Open");
        condition.IsNegated = true;

        source.SetFilterExpression(condition);

        Assert.Equal(Expected(rows, r => r.Status != "Open"), Ids(source));
    }

    [Fact]
    public void ABooleanCondition_MatchesTheCellsEqualToItsValue()
    {
        var rows = NewRows(10);
        var source = NewSource(rows);

        source.SetFilterExpression(KumikoFilterExpression.Where(nameof(Row.Active), new FilterCondition { Value = false }));
        Assert.Equal(Expected(rows, r => !r.Active), Ids(source));

        source.SetFilterExpression(KumikoFilterExpression.Where(nameof(Row.Active), new FilterCondition { Value = "True" }));
        Assert.Equal(Expected(rows, r => r.Active), Ids(source));

        source.SetFilterExpression(KumikoFilterExpression.Where(nameof(Row.Active), new FilterCondition()));
        Assert.Equal(10, Ids(source).Count); // no value: every row
    }

    [Fact]
    public void ADateCondition_EvaluatesByTheColumnType()
    {
        var rows = NewRows(10);
        var source = NewSource(rows);

        source.SetFilterExpression(KumikoFilterExpression.Where(nameof(Row.Due),
            new FilterCondition { DateOperator = DateFilterOperator.Before, Value = new DateTime(2026, 1, 4) }));

        Assert.Equal(new[] { 0, 1, 2 }, Ids(source));
    }

    [Fact]
    public void AnEmptyGroup_PassesEveryRow_NegatedOrNot()
    {
        var source = NewSource(NewRows(8));

        source.SetFilterExpression(new KumikoFilterExpression { Combination = FilterCombination.Or });
        Assert.Equal(8, source.RowCount);

        source.SetFilterExpression(KumikoFilterExpression.Not(KumikoFilterExpression.Or()));
        Assert.Equal(8, source.RowCount);
        Assert.False(source.IsFiltered);
    }

    [Fact]
    public void UnknownColumnKeys_MakeTheirConditionsInactive()
    {
        var rows = NewRows(20);
        var source = NewSource(rows);

        // In an OR group the unknown condition is left out, so it does not keep every row.
        source.SetFilterExpression(KumikoFilterExpression.Or(
            Text("Missing", TextFilterOperator.Equals, "x"),
            Text(nameof(Row.Region), TextFilterOperator.Equals, "West")));
        Assert.Equal(Expected(rows, r => r.Region == "West"), Ids(source));

        // Only unknown conditions: nothing is filtered.
        source.SetFilterExpression(Text("Missing", TextFilterOperator.Equals, "x"));
        Assert.Equal(20, source.RowCount);
        Assert.False(source.IsFiltered);
    }

    [Fact]
    public void AColumnWithAKey_IsMatchedByItsKey_NotItsPropertyName()
    {
        var rows = NewRows(12);
        var source = NewSource(rows);

        source.SetFilterExpression(Text(nameof(Row.Owner), TextFilterOperator.Equals, "me"));
        Assert.Equal(12, source.RowCount); // "Owner" is not the column's key

        source.SetFilterExpression(Text("owner", TextFilterOperator.Equals, "me"));
        Assert.Equal(Expected(rows, r => r.Owner == "me"), Ids(source));
    }

    [Fact]
    public void ColumnsAddedLater_ArePickedUp()
    {
        var rows = NewRows(12);
        var source = new KumikoSource();
        source.SetItems(rows);
        source.SetFilterExpression(Text(nameof(Row.Region), TextFilterOperator.Equals, "East"));
        Assert.False(source.IsFiltered);

        source.SetColumns(NewColumns());

        Assert.True(source.IsFiltered);
        Assert.Equal(Expected(rows, r => r.Region == "East"), Ids(source));
    }

    [Fact]
    public void TheExpression_IsAndedWithTheColumnFiltersAndThePredicate()
    {
        var rows = NewRows(40);
        var source = NewSource(rows);
        var status = source.Columns[3];

        source.SetFilterExpression(WestOrOverOneMillion());
        source.SetColumnFilter(status, new FilterDescription(status)
        {
            Condition1 = new FilterCondition { TextOperator = TextFilterOperator.NotEquals, Value = "Closed" },
        });
        source.SetFilter(item => ((Row)item).Id % 5 != 0);

        Assert.Equal(
            Expected(rows, r => (r.Region == "West" || r.Revenue > 1_000_000) && r.Status != "Closed" && r.Id % 5 != 0),
            Ids(source));
    }

    [Fact]
    public void TheValueList_OnlyOffersValuesReachableThroughTheExpression()
    {
        var source = NewSource(NewRows(20));
        source.SetFilterExpression(Text(nameof(Row.Region), TextFilterOperator.Equals, "West"));

        var values = source.GetUniqueColumnValues(source.Columns[1]);

        Assert.Equal(new[] { "West" }, values);
    }

    [Fact]
    public void AnAddedItem_GetsARowOnlyWhenItPassesTheExpression()
    {
        var rows = NewRows(8);
        var source = NewSource(rows);
        source.SetFilterExpression(Text(nameof(Row.Region), TextFilterOperator.Equals, "West"));
        int before = source.RowCount;

        rows.Add(new Row { Id = 100, Region = "East" });
        Assert.Equal(before, source.RowCount);

        rows.Add(new Row { Id = 101, Region = "West" });
        Assert.Equal(before + 1, source.RowCount);
        Assert.Contains(101, Ids(source));
    }

    // ── Changes ──────────────────────────────────────────────────

    [Fact]
    public void AChangeOfAReferencedProperty_RebuildsTheView()
    {
        var rows = NewRows(8);
        var source = NewSource(rows);
        source.SetFilterExpression(Text(nameof(Row.Region), TextFilterOperator.Equals, "West"));
        var kinds = new List<KumikoViewChangeKind>();
        source.ViewChanged += (_, e) => kinds.Add(e.Kind);

        rows[1].Region = "West";

        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, kinds);
        Assert.Contains(1, Ids(source));
    }

    [Fact]
    public void AChangeOfAnUnreferencedProperty_OnlyRedraws()
    {
        var rows = NewRows(8);
        var source = NewSource(rows);
        source.SetFilterExpression(Text(nameof(Row.Region), TextFilterOperator.Equals, "West"));
        var kinds = new List<KumikoViewChangeKind>();
        source.ViewChanged += (_, e) => kinds.Add(e.Kind);

        rows[0].Owner = "zed";

        Assert.Equal(new[] { KumikoViewChangeKind.Redraw }, kinds);
    }

    [Fact]
    public void AChangeOfAReferencedColumnsAccessor_RebuildsTheView()
    {
        var rows = NewRows(8);
        var source = NewSource(rows);
        source.SetFilterExpression(Text(nameof(Row.Region), TextFilterOperator.Equals, "West"));
        Assert.Equal(2, source.RowCount);

        source.Columns[1].ValueAccessor = _ => "West";

        Assert.Equal(8, source.RowCount);
    }

    [Fact]
    public void SetFilterExpression_CopiesTheTree_AndRaisesFilterExpressionChanged()
    {
        var source = NewSource(NewRows(8));
        var events = new List<KumikoFilterExpressionChangedEventArgs>();
        source.FilterExpressionChanged += (_, e) => events.Add(e);
        var expression = KumikoFilterExpression.Or(Text(nameof(Row.Region), TextFilterOperator.Equals, "West"));

        source.SetFilterExpression(expression);
        expression.Children.Add(Text(nameof(Row.Region), TextFilterOperator.Equals, "East")); // not seen by the source
        ((FilterCondition)expression.Children[0].Condition!).Value = "North";
        source.Refresh();

        Assert.Equal(2, source.RowCount); // still West only
        var stored = Assert.IsType<KumikoFilterExpression>(source.FilterExpression);
        Assert.NotSame(expression, stored);
        Assert.True(stored.IsReadOnly);
        Assert.True(stored.Children[0].IsReadOnly);
        Assert.Single(events);
        Assert.Null(events[0].OldExpression);
        Assert.Same(stored, events[0].NewExpression);
    }

    [Fact]
    public void TheStoredTree_IsReadOnly_AndACloneCanBeChanged()
    {
        var source = NewSource(NewRows(8));
        source.SetFilterExpression(WestOrOverOneMillion());
        var stored = source.FilterExpression!;

        Assert.Throws<InvalidOperationException>(() => stored.Combination = FilterCombination.And);
        Assert.Throws<InvalidOperationException>(() => stored.Children.Add(new KumikoFilterExpression()));
        Assert.Throws<InvalidOperationException>(() => stored.Children.RemoveAt(0));
        Assert.Throws<InvalidOperationException>(() => stored.Children[0].ColumnKey = "Status");

        var copy = stored.Clone();
        copy.Combination = FilterCombination.And;
        copy.Children.Add(Text(nameof(Row.Status), TextFilterOperator.Equals, "Open"));
        Assert.False(copy.IsReadOnly);
        Assert.NotSame(stored.Children[0].Condition, copy.Children[0].Condition);
        Assert.Equal(FilterCombination.Or, stored.Combination);
        Assert.Equal(2, stored.Children.Count);
    }

    [Fact]
    public void NullChildren_AreRejected()
    {
        var group = new KumikoFilterExpression();
        Assert.Throws<ArgumentNullException>(() => group.Children.Add(null!));
    }

    [Fact]
    public void ATreeThatContainsItself_OrIsTooDeep_IsRejected()
    {
        var source = NewSource(NewRows(4));
        var loop = new KumikoFilterExpression();
        loop.Children.Add(loop);
        Assert.Throws<ArgumentException>(() => source.SetFilterExpression(loop));

        var deep = Text(nameof(Row.Region), TextFilterOperator.Equals, "West");
        for (int i = 1; i < KumikoFilterExpression.MaxDepth; i++) deep = KumikoFilterExpression.And(deep);
        source.SetFilterExpression(deep); // exactly MaxDepth levels
        Assert.Throws<ArgumentException>(() => source.SetFilterExpression(KumikoFilterExpression.And(deep)));
        Assert.Equal(1, source.RowCount); // the accepted one still applies
    }

    [Fact]
    public void SettingNullTwice_RaisesNothing()
    {
        var source = NewSource(NewRows(4));
        int raised = 0;
        source.FilterExpressionChanged += (_, _) => raised++;

        source.SetFilterExpression(null);

        Assert.Equal(0, raised);
    }

    [Fact]
    public void ClearAllFilters_ClearsTheExpression_AndRaisesFilterExpressionChanged()
    {
        var source = NewSource(NewRows(12));
        source.SetFilterExpression(WestOrOverOneMillion());
        var events = new List<KumikoFilterExpressionChangedEventArgs>();
        source.FilterExpressionChanged += (_, e) => events.Add(e);
        Assert.True(source.IsFiltered);

        source.ClearAllFilters();

        Assert.Null(source.FilterExpression);
        Assert.False(source.IsFiltered);
        Assert.Equal(12, source.RowCount);
        Assert.Single(events);
        Assert.NotNull(events[0].OldExpression);
        Assert.Null(events[0].NewExpression);
    }

    [Fact]
    public void ClearAllFilters_WithOnlyAnExpression_StillClears()
    {
        var source = NewSource(NewRows(12));
        source.SetFilterExpression(Text("Missing", TextFilterOperator.Equals, "x")); // inactive, but set

        source.ClearAllFilters();

        Assert.Null(source.FilterExpression);
    }

    // ── Background builds ────────────────────────────────────────

    [Fact]
    public async Task ABackgroundBuild_MatchesTheSynchronousOne()
    {
        using var ui = new TestUiThread();
        var rows = NewRows(3000);
        var expression = KumikoFilterExpression.Or(
            KumikoFilterExpression.And(
                Text(nameof(Row.Status), TextFilterOperator.Equals, "Open"),
                Number(nameof(Row.Revenue), NumericFilterOperator.GreaterThan, 50_000_000)),
            KumikoFilterExpression.Not(Text("owner", TextFilterOperator.NotEquals, "me")));

        var background = ui.Invoke(() => NewSource(rows, threshold: 1000));
        await ui.Invoke(background.WhenViewUpdatedAsync).WaitAsync(TimeSpan.FromSeconds(60));
        bool pending = ui.Invoke(() =>
        {
            background.SetFilterExpression(expression);
            return background.IsViewUpdatePending;
        });
        await ui.Invoke(background.WhenViewUpdatedAsync).WaitAsync(TimeSpan.FromSeconds(60));
        var synchronous = ui.Invoke(() =>
        {
            var s = NewSource(rows);
            s.SetFilterExpression(expression);
            return s;
        });

        Assert.True(pending);
        var expected = Expected(rows, r => r.Status == "Open" && r.Revenue > 50_000_000 || r.Owner == "me").ToList();
        Assert.Equal(expected, ui.Invoke(() => Ids(synchronous)));
        Assert.Equal(expected, ui.Invoke(() => Ids(background)));
    }

    // ── Layout state ─────────────────────────────────────────────

    [Fact]
    public void TheLayout_RoundTripsTheExpressionThroughJson()
    {
        var rows = NewRows(30);
        var source = NewSource(rows);
        source.SetFilterExpression(KumikoFilterExpression.And(
            WestOrOverOneMillion(),
            KumikoFilterExpression.Not(Text("owner", TextFilterOperator.Equals, "bo")),
            KumikoFilterExpression.Where(nameof(Row.Due),
                new FilterCondition { DateOperator = DateFilterOperator.AfterOrEqual, Value = new DateTime(2026, 1, 3) }),
            KumikoFilterExpression.Where(nameof(Row.Active), new FilterCondition { Value = true })));
        var expected = Ids(source);

        string json = KumikoLayoutState.Capture(source).ToJson();
        var restored = NewSource(rows);
        KumikoLayoutState.FromJson(json).ApplyTo(restored);

        Assert.Equal(expected, Ids(restored));
        var root = restored.FilterExpression!;
        Assert.Equal(4, root.Children.Count);
        Assert.Equal(FilterCombination.Or, root.Children[0].Combination);
        Assert.True(root.Children[1].IsNegated);
        Assert.Equal("owner", root.Children[1].Children[0].ColumnKey);
        Assert.Equal(1_000_000d, root.Children[0].Children[1].Condition!.Value);
        Assert.Equal(true, root.Children[3].Condition!.Value);
        Assert.Contains("\"filterExpression\"", json);
    }

    [Fact]
    public void ACapturedLayoutWithoutAnExpression_ClearsOne()
    {
        var rows = NewRows(12);
        string json = KumikoLayoutState.Capture(NewSource(rows)).ToJson();
        var target = NewSource(rows);
        target.SetFilterExpression(WestOrOverOneMillion());

        KumikoLayoutState.FromJson(json).ApplyTo(target);

        Assert.Null(target.FilterExpression);
        Assert.Equal(12, target.RowCount);
    }

    [Fact]
    public void ALayoutWithANullExpression_LeavesItAsItIs()
    {
        var target = NewSource(NewRows(12));
        target.SetFilterExpression(WestOrOverOneMillion());
        int raised = 0;
        target.FilterExpressionChanged += (_, _) => raised++;

        var state = KumikoLayoutState.FromJson("{\"version\":1,\"columns\":[]}"); // saved before expressions existed
        Assert.Null(state.FilterExpression);
        state.ApplyTo(target);

        Assert.NotNull(target.FilterExpression);
        Assert.Equal(0, raised);
    }

    [Fact]
    public void TheLayoutJson_UsesOneNodeShape()
    {
        var state = new KumikoLayoutState
        {
            Columns = null,
            Groups = null,
            FilterExpression = new KumikoFilterExpressionLayoutState
            {
                Combination = FilterCombination.Or,
                Children = new()
                {
                    new() { ColumnKey = "Region", Condition = new() { TextOperator = TextFilterOperator.Equals, Value = "West", ValueKind = KumikoFilterValueKind.Text } },
                    new() { ColumnKey = "Revenue", Condition = new() { NumericOperator = NumericFilterOperator.GreaterThan, Value = "1000000", ValueKind = KumikoFilterValueKind.Number } },
                },
            },
        };

        using var doc = JsonDocument.Parse(state.ToJson());
        var node = doc.RootElement.GetProperty("filterExpression");
        Assert.Equal("Or", node.GetProperty("combination").GetString());
        Assert.Equal("Region", node.GetProperty("children")[0].GetProperty("columnKey").GetString());
        Assert.False(node.TryGetProperty("condition", out _));

        var source = NewSource(NewRows(20));
        KumikoLayoutState.FromJson(state.ToJson()).ApplyTo(source);
        Assert.Equal(Expected(NewRows(20), r => r.Region == "West" || r.Revenue > 1_000_000), Ids(source));
    }
}
