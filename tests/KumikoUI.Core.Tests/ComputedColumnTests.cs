using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Components;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Export;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests;

/// <summary>
/// Expression, value-computer and unbound columns (#378): the precedence of value sources, one read path for display,
/// sorting, filtering, grouping, summaries, search, copy and export (also in background builds), cell refresh on the
/// properties an expression reads, unbound storage and editing, and errors reported through
/// <see cref="KumikoSource.UnboundValueRequested"/> instead of thrown.
/// </summary>
public class ComputedColumnTests
{
    public sealed class Order : INotifyPropertyChanged
    {
        private int _quantity;
        private decimal _unitPrice;
        private string _customer = "";
        private string _region = "";

        public int Id { get; init; }
        public int Quantity { get => _quantity; set => Set(ref _quantity, value); }
        public decimal UnitPrice { get { PriceReads++; return _unitPrice; } set => Set(ref _unitPrice, value); }
        public int PriceReads { get; private set; }
        public string Customer { get => _customer; set => Set(ref _customer, value); }
        public string Region { get => _region; set => Set(ref _region, value); }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public override string ToString() => $"#{Id}";
    }

    private sealed class DoubleQuantity : IKumikoValueComputer
    {
        public object? Compute(object item, KumikoColumn column) => ((Order)item).Quantity * 2;
    }

    private sealed class WritableQuantity : IKumikoValueComputer
    {
        public object? Compute(object item, KumikoColumn column) => ((Order)item).Quantity;
        public bool CanSetValue(object item, KumikoColumn column) => true;
        public bool TrySetValue(object item, KumikoColumn column, object? value)
        {
            if (value is not decimal d) return false;
            ((Order)item).Quantity = (int)d;
            return true;
        }
    }

    private sealed class Throwing : IKumikoValueComputer
    {
        public object? Compute(object item, KumikoColumn column) => throw new InvalidOperationException("boom");
    }

    private static ObservableCollection<Order> NewOrders() => new()
    {
        new Order { Id = 1, Quantity = 3, UnitPrice = 10m, Customer = "Cara", Region = "North" },
        new Order { Id = 2, Quantity = 1, UnitPrice = 50m, Customer = "Abe", Region = "South" },
        new Order { Id = 3, Quantity = 5, UnitPrice = 2m, Customer = "Bea", Region = "North" },
    };

    private sealed class Grid
    {
        public ObservableCollection<Order> Orders { get; } = NewOrders();
        public KumikoSource Source { get; } = new();
        public KumikoColumn Id { get; } = new() { Header = "Id", PropertyName = nameof(Order.Id), ColumnType = KumikoColumnType.Numeric };
        public KumikoColumn Customer { get; } = new() { Header = "Customer", PropertyName = nameof(Order.Customer) };
        public KumikoColumn Total { get; } = new() { Header = "Total", Key = "Total", Expression = "Quantity * UnitPrice", ColumnType = KumikoColumnType.Numeric };
        public KumikoColumn Note { get; } = new() { Header = "Note", Key = "Note", IsUnbound = true };

        public Grid(int threshold = int.MaxValue)
        {
            Source.BackgroundRebuildThreshold = threshold;
            Source.SetColumns(new[] { Id, Customer, Total, Note });
            Source.SetItems(Orders);
        }

        public List<int> Ids()
        {
            var ids = new List<int>();
            for (int row = 0; row < Source.RowCount; row++)
                if (!Source.IsNonDataRow(row)) ids.Add(((Order)Source.GetItem(row)).Id);
            return ids;
        }

        public string CachedText(int row, KumikoColumn column)
        {
            Source.PrepareCellTextCache(0, 16);
            return Source.GetCachedCellText(row, Source.GetItem(row), column, out _);
        }
    }

    // ── Reading and precedence ────────────────────────────────────

    [Fact]
    public void AnExpressionColumn_ShowsTheComputedValue()
    {
        var g = new Grid();
        Assert.Equal(30m, g.Source.GetCellValue(0, g.Total));
        Assert.Equal("30", g.Source.GetCellDisplayText(0, g.Total));
        Assert.True(g.Total.AllowSorting);
        Assert.True(g.Note.AllowSorting);
    }

    [Fact]
    public void ValueSources_FollowTheDocumentedPrecedence()
    {
        var order = new Order { Quantity = 4, UnitPrice = 1m };
        var column = new KumikoColumn { PropertyName = nameof(Order.Quantity), IsUnbound = true };
        column.SetUnboundValue(order, "stored");
        var source = new KumikoSource();
        source.SetColumns(new[] { column });
        source.SetItems(new[] { order });

        Assert.Equal("stored", source.GetCellValue(0, column));      // unbound storage over PropertyName
        column.Expression = "Quantity + 1";
        Assert.Equal(5m, source.GetCellValue(0, column));            // the expression over unbound storage
        column.ValueComputer = new DoubleQuantity();
        Assert.Equal(8, source.GetCellValue(0, column));             // the computer over the expression
        column.ValueAccessor = _ => "accessor";
        Assert.Equal("accessor", source.GetCellValue(0, column));    // the accessor over everything
        column.ValueAccessor = null;
        column.ValueComputer = null;
        column.Expression = null;
        column.IsUnbound = false;
        Assert.Equal(4, source.GetCellValue(0, column));             // the property path last
    }

    [Fact]
    public void AnInvalidExpression_ThrowsWhenAssigned_AndLeavesTheColumnAsItWas()
    {
        var column = new KumikoColumn { Expression = "Quantity" };
        var ex = Assert.Throws<KumikoExpressionException>(() => column.Expression = "Quantity *");
        Assert.Equal(10, ex.Position);
        Assert.Equal("Quantity", column.Expression);
    }

    [Fact]
    public void ComputedSettings_RaisePropertyChanged()
    {
        var column = new KumikoColumn();
        var names = new List<string?>();
        column.PropertyChanged += (_, e) => names.Add(e.PropertyName);
        column.Expression = "1";
        column.ValueComputer = new DoubleQuantity();
        column.IsUnbound = true;
        column.Expression = "1"; // unchanged: no notification
        Assert.Equal(new[] { nameof(KumikoColumn.Expression), nameof(KumikoColumn.ValueComputer), nameof(KumikoColumn.IsUnbound) }, names);
    }

    // ── Sort, filter, group, summarize, search, copy, export ──────

    [Fact]
    public void AnExpressionColumn_Sorts()
    {
        var g = new Grid();
        g.Source.SetSort(g.Total, KumikoSortDirection.Descending);
        Assert.Equal(new[] { 2, 1, 3 }, g.Ids()); // 50, 30, 10
    }

    [Fact]
    public void AnExpressionColumn_Filters()
    {
        var g = new Grid();
        g.Source.SetColumnFilter(g.Total, new FilterDescription(g.Total)
        {
            Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 20d },
        });
        Assert.Equal(new[] { 1, 2 }, g.Ids());
    }

    [Fact]
    public void AnExpressionColumn_GroupsByItsKey()
    {
        var g = new Grid();
        g.Total.Expression = "Quantity * UnitPrice > 20 ? 'Large' : 'Small'";
        g.Source.AddGroupDescription(new GroupDescription("Total"));

        var headers = Enumerable.Range(0, g.Source.RowCount)
            .Select(g.Source.GetGroupHeaderInfo).Where(h => h != null).Select(h => $"{h!.HeaderText}: {h.DisplayText} ({h.ItemCount})").ToList();
        Assert.Equal(new[] { "Total: Large (2)", "Total: Small (1)" }, headers);
    }

    [Fact]
    public void AnExpressionColumn_IsSummarizedByItsKey()
    {
        var g = new Grid();
        g.Source.AddTableSummaryRow(new TableSummaryRow
        {
            Name = "Totals",
            Columns = { new SummaryColumnDescription("Total", SummaryType.Sum), new SummaryColumnDescription("Total", SummaryType.Max) },
        });
        var row = Assert.Single(g.Source.ComputedBottomSummaries);
        Assert.Equal(90m, row.RawValues["Total"]);
    }

    [Fact]
    public void AnExpressionColumnWithAPropertyName_IsNamedByIt_ButNeverReadsIt()
    {
        // A property name only names the column (so a summary can show under it); the expression supplies the value.
        var total = new KumikoColumn { Header = "Total", PropertyName = "Total", Expression = "Quantity * UnitPrice" };
        var source = new KumikoSource();
        source.SetColumns(new[] { total });
        source.SetItems(NewOrders());
        source.AddTableSummaryRow(new TableSummaryRow { Name = "S", Columns = { new SummaryColumnDescription("Total", SummaryType.Sum) } });

        Assert.Equal(30m, source.GetCellValue(0, total));
        Assert.Equal(90m, Assert.Single(source.ComputedBottomSummaries).RawValues["Total"]);
    }

    [Fact]
    public void AnExpressionColumn_IsSearched()
    {
        var g = new Grid();
        g.Source.SearchFiltersRows = true;
        g.Source.SearchText = "50";
        Assert.Equal(new[] { 2 }, g.Ids());
    }

    [Fact]
    public void ComputedAndUnboundColumns_AreCopiedAndExported()
    {
        var g = new Grid();
        g.Note.SetUnboundValue(g.Orders[0], "rush");

        string tsv = KumikoTsvFormatter.Format(g.Source, new[] { 0, 1 }, includeHeaders: true);
        Assert.Equal("Id\tCustomer\tTotal\tNote\r\n1\tCara\t30\trush\r\n2\tAbe\t50\t\r\n", tsv);

        string csv = g.Source.ExportToCsvString();
        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Id,Customer,Total,Note", lines[0]);
        Assert.Equal("1,Cara,30,rush", lines[1]);
        Assert.Equal("3,Bea,10,", lines[3]);
    }

    [Fact]
    public async Task ABackgroundBuild_SortsFiltersGroupsAndSummarizesLikeASynchronousOne()
    {
        using var ui = new TestUiThread();
        var orders = new ObservableCollection<Order>(Enumerable.Range(0, 3000).Select(i => new Order
        {
            Id = i,
            Quantity = (int)(i * 2654435761L % 97),
            UnitPrice = i % 13 + 0.5m,
            Region = i % 3 == 0 ? "North" : "South",
        }));
        void Configure(KumikoSource s)
        {
            var columns = new[]
            {
                new KumikoColumn { Header = "Id", PropertyName = nameof(Order.Id) },
                new KumikoColumn { Header = "Total", Key = "Total", Expression = "Quantity * UnitPrice" },
                new KumikoColumn { Header = "Band", Key = "Band", Expression = "Quantity * UnitPrice >= 500 ? 'High' : 'Low'" },
                new KumikoColumn { Header = "Note", Key = "Note", IsUnbound = true },
            };
            for (int i = 0; i < orders.Count; i += 7) columns[3].SetUnboundValue(orders[i], $"n{i % 5}");
            s.SetColumns(columns);
            s.SetItems(orders);
            s.BeginUpdate();
            s.AddGroupDescription(new GroupDescription("Band"));
            s.AddGroupSummaryRow(new GroupSummaryRow { Name = "G", Levels = GroupSummaryLevels.All, Columns = { new SummaryColumnDescription("Total", SummaryType.Sum) } });
            s.SetSort(columns[1], KumikoSortDirection.Descending, order: 1);
            s.SetColumnFilter(columns[1], new FilterDescription(columns[1])
            {
                Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 100d },
            });
            s.SetSort(columns[3], KumikoSortDirection.Ascending, order: 2);
            s.EndUpdate();
        }

        string Describe(KumikoSource s)
        {
            var rows = new List<string>();
            for (int row = 0; row < s.RowCount; row++)
            {
                if (s.GetGroupHeaderInfo(row) is { } header) rows.Add($"H {header.DisplayText} {header.ItemCount}");
                else if (s.GetGroupSummaryRowInfo(row) is { } info) rows.Add($"S {s.GetGroupSummaries(info.GroupPath)![info.SummaryIndex].Values["Total"]}");
                else rows.Add($"D {((Order)s.GetItem(row)).Id}");
            }
            return string.Join("\n", rows);
        }

        var background = ui.Invoke(() =>
        {
            var s = new KumikoSource { BackgroundRebuildThreshold = 1000 };
            Configure(s);
            return s;
        });
        await ui.Invoke(background.WhenViewUpdatedAsync).WaitAsync(TimeSpan.FromSeconds(60));
        var synchronous = ui.Invoke(() =>
        {
            var s = new KumikoSource();
            Configure(s);
            return s;
        });

        Assert.True(ui.Invoke(() => background.BackgroundBuildsStarted) > 0);
        string expected = ui.Invoke(() => Describe(synchronous));
        Assert.Contains("H High", expected);
        Assert.Equal(expected, ui.Invoke(() => Describe(background)));
    }

    // ── Refresh on change ─────────────────────────────────────────

    [Fact]
    public void ExpressionCells_Refresh_WhenAReferencedPropertyChanges_AndNotOtherwise()
    {
        var g = new Grid();
        var order = g.Orders[0];
        Assert.Equal("30", g.CachedText(0, g.Total));
        int reads = order.PriceReads;
        Assert.Equal("30", g.CachedText(0, g.Total));
        Assert.Equal(reads, order.PriceReads); // cached: not evaluated again

        order.Customer = "Changed";             // not read by the expression: the cached cell is kept
        Assert.Equal("30", g.CachedText(0, g.Total));
        Assert.Equal(reads, order.PriceReads);

        order.Quantity = 4;                     // read by the expression: evaluated again
        Assert.Equal("40", g.CachedText(0, g.Total));
        Assert.Equal(reads + 1, order.PriceReads);
        order.UnitPrice = 1m;
        Assert.Equal("4", g.CachedText(0, g.Total));
    }

    [Fact]
    public void ExpressionColumnDependencies_AreTheReferencedPaths()
    {
        var column = new KumikoColumn { Expression = "Quantity * Address.City" };
        Assert.True(column.ValueDependsOn("Quantity"));
        Assert.True(column.ValueDependsOn("Address"));        // a parent of a referenced path
        Assert.True(column.ValueDependsOn("address"));        // ignoring case, like property paths
        Assert.False(column.ValueDependsOn("UnitPrice"));
        Assert.False(column.ValueDependsOn("Quantity2"));
        Assert.True(new KumikoColumn { ValueComputer = new DoubleQuantity() }.ValueDependsOn("Anything"));
        Assert.False(new KumikoColumn { Key = "Note", IsUnbound = true }.ValueDependsOn("Quantity"));
    }

    [Fact]
    public void ASortByAnExpression_FollowsAReferencedPropertyChange_ButNotAnUnrelatedOne()
    {
        var g = new Grid();
        g.Source.SetSort(g.Total, KumikoSortDirection.Ascending);
        Assert.Equal(new[] { 3, 1, 2 }, g.Ids());
        int changes = 0;
        g.Source.ViewChanged += (_, e) => { if (e.Kind != KumikoViewChangeKind.Redraw) changes++; };

        g.Orders[0].Customer = "Zed";            // not read by the expression: no rebuild
        Assert.Equal(0, changes);
        g.Orders[2].Quantity = 100;               // Bea's total 200: now last
        Assert.Equal(new[] { 1, 2, 3 }, g.Ids());
        Assert.True(changes > 0);
    }

    [Fact]
    public void ATableSummaryOfAnExpression_FollowsAReferencedPropertyChange()
    {
        var g = new Grid();
        g.Source.AddTableSummaryRow(new TableSummaryRow { Name = "S", Columns = { new SummaryColumnDescription("Total", SummaryType.Sum) } });
        g.Orders[1].Quantity = 2; // 50 -> 100
        Assert.Equal(140m, Assert.Single(g.Source.ComputedBottomSummaries).RawValues["Total"]);
    }

    [Fact]
    public void AGroupingByAnExpression_FollowsAReferencedPropertyChange()
    {
        var g = new Grid();
        g.Total.Expression = "Quantity > 2 ? 'Many' : 'Few'";
        g.Source.AddGroupDescription(new GroupDescription("Total"));
        g.Orders[1].Quantity = 9;
        var header = g.Source.GetGroupHeaderInfo(0)!;
        Assert.Equal("Many", header.DisplayText);
        Assert.Equal(3, header.ItemCount);
    }

    // ── Errors are reported, not thrown ───────────────────────────

    [Fact]
    public void AnEvaluationError_ReadsAsNull_AndIsReportedToTheRequestEvent()
    {
        var g = new Grid();
        g.Total.Expression = "Quantity / (Quantity - 3)"; // the first order divides by zero
        var requests = new List<KumikoUnboundValueEventArgs>();
        g.Source.UnboundValueRequested += (_, e) => requests.Add(e);

        Assert.Null(g.Source.GetCellValue(0, g.Total));
        var request = Assert.Single(requests);
        Assert.Same(g.Total, request.Column);
        Assert.Same(g.Orders[0], request.DataItem);
        Assert.Equal("Division by zero", request.Error);

        // Sorting by the column with the error neither throws nor loses the row.
        g.Source.SetSort(g.Total, KumikoSortDirection.Ascending);
        Assert.Equal(3, g.Ids().Count);
    }

    [Fact]
    public void AHandler_CanSupplyTheValueOfAFailedExpression()
    {
        var g = new Grid();
        g.Total.Expression = "Quantity * Missing";
        g.Source.UnboundValueRequested += (_, e) => e.Value = -1;
        Assert.Equal(-1, g.Source.GetCellValue(0, g.Total));
        Assert.Equal("-1", g.CachedText(1, g.Total));
    }

    [Fact]
    public void AThrowingComputer_ReadsAsNull_AndIsReported()
    {
        var g = new Grid();
        g.Total.ValueComputer = new Throwing();
        string? error = null;
        g.Source.UnboundValueRequested += (_, e) => error = e.Error;
        Assert.Null(g.Source.GetCellValue(0, g.Total));
        Assert.Equal("boom", error);
    }

    [Fact]
    public void AThrowingHandler_CountsAsNoValue()
    {
        var g = new Grid();
        g.Total.Expression = "Missing";
        g.Source.UnboundValueRequested += (_, _) => throw new InvalidOperationException("handler");
        Assert.Null(g.Source.GetCellValue(0, g.Total));
    }

    // ── Unbound storage ───────────────────────────────────────────

    [Fact]
    public void UnboundValues_AreReadAndWrittenFromCode_PerItem()
    {
        var g = new Grid();
        Assert.Null(g.Note.GetUnboundValue(g.Orders[0]));
        Assert.False(g.Note.HasUnboundValue(g.Orders[0]));

        g.Note.SetUnboundValue(g.Orders[0], "first");
        g.Note.SetUnboundValue(g.Orders[1], null);

        Assert.Equal("first", g.Note.GetUnboundValue(g.Orders[0]));
        Assert.True(g.Note.HasUnboundValue(g.Orders[1]));
        Assert.Equal("first", g.Source.GetCellValue(0, g.Note));
        Assert.Equal("first", g.CachedText(0, g.Note));

        g.Note.SetUnboundValue(g.Orders[0], "second"); // refreshes the cached cell
        Assert.Equal("second", g.CachedText(0, g.Note));

        g.Note.ClearUnboundValues();
        Assert.False(g.Note.HasUnboundValue(g.Orders[0]));
        Assert.Equal("", g.CachedText(0, g.Note));
    }

    [Fact]
    public void UnboundValues_NeedReferenceTypeItems()
    {
        var column = new KumikoColumn { Key = "N", IsUnbound = true };
        Assert.Throws<ArgumentException>(() => column.SetUnboundValue(42, "x"));
        Assert.True(column.IsComputedReadOnly(42));
        Assert.False(column.IsComputedReadOnly(new Order()));
    }

    [Fact]
    public void UnboundValues_SurviveSortFilterAndRegroup()
    {
        var g = new Grid();
        g.Note.SetUnboundValue(g.Orders[0], "a");
        g.Note.SetUnboundValue(g.Orders[2], "c");

        g.Source.SetSort(g.Customer, KumikoSortDirection.Ascending); // Abe, Bea, Cara
        Assert.Equal(new object?[] { null, "c", "a" }, Enumerable.Range(0, 3).Select(r => g.Source.GetCellValue(r, g.Note)));

        g.Source.SetColumnFilter(g.Customer, new FilterDescription(g.Customer)
        {
            Condition1 = new FilterCondition { TextOperator = TextFilterOperator.NotEquals, Value = "Abe" },
        });
        Assert.Equal(new object?[] { "c", "a" }, Enumerable.Range(0, 2).Select(r => g.Source.GetCellValue(r, g.Note)));

        g.Source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        g.Source.ClearGroupDescriptions();
        g.Source.ClearAllFilters();
        Assert.Equal("a", g.Note.GetUnboundValue(g.Orders[0]));
        Assert.Equal("c", g.Source.GetCellValue(1, g.Note));
    }

    [Fact]
    public void ReplacingTheItems_KeepsTheValuesOfItemsThatRemain()
    {
        var g = new Grid();
        g.Note.SetUnboundValue(g.Orders[0], "kept");
        g.Source.SetItems(new[] { g.Orders[0] });
        Assert.Equal("kept", g.Source.GetCellValue(0, g.Note));
    }

    [Fact]
    public void SettingAnUnboundValue_ReappliesASortFilterAndSummaryThatReadTheColumn()
    {
        var g = new Grid();
        g.Note.SetUnboundValue(g.Orders[0], "b");
        g.Note.SetUnboundValue(g.Orders[1], "c");
        g.Note.SetUnboundValue(g.Orders[2], "a");
        g.Source.SetSort(g.Note, KumikoSortDirection.Ascending);
        Assert.Equal(new[] { 3, 1, 2 }, g.Ids());

        g.Note.SetUnboundValue(g.Orders[1], "0");
        Assert.Equal(new[] { 2, 3, 1 }, g.Ids());

        g.Source.AddTableSummaryRow(new TableSummaryRow { Name = "S", Columns = { new SummaryColumnDescription("Note", SummaryType.Max) } });
        Assert.Equal("b", Assert.Single(g.Source.ComputedBottomSummaries).RawValues["Note"]);
        g.Note.SetUnboundValue(g.Orders[2], "z");
        Assert.Equal("z", Assert.Single(g.Source.ComputedBottomSummaries).RawValues["Note"]);
    }

    [Fact]
    public void GroupingByAnUnboundColumn_FollowsItsValueChanges()
    {
        var g = new Grid();
        foreach (var order in g.Orders) g.Note.SetUnboundValue(order, "todo");
        g.Source.AddGroupDescription(new GroupDescription("Note"));
        Assert.Equal(3, g.Source.GetGroupHeaderInfo(0)!.ItemCount);

        g.Note.SetUnboundValue(g.Orders[1], "done");
        var headers = Enumerable.Range(0, g.Source.RowCount).Select(g.Source.GetGroupHeaderInfo).Where(h => h != null).Select(h => $"{h!.DisplayText} {h.ItemCount}");
        Assert.Equal(new[] { "done 1", "todo 2" }, headers);
    }

    [Fact]
    public void TheRequestEvent_SuppliesAMissingUnboundValueOnce_AndItIsStored()
    {
        var g = new Grid();
        int requests = 0;
        g.Source.UnboundValueRequested += (_, e) =>
        {
            requests++;
            Assert.Null(e.Error);
            e.Value = "default " + ((Order)e.DataItem).Id;
        };

        Assert.Equal("default 1", g.Source.GetCellValue(0, g.Note));
        Assert.Equal("default 1", g.Source.GetCellValue(0, g.Note));
        Assert.Equal(1, requests);
        Assert.Equal("default 1", g.Note.GetUnboundValue(g.Orders[0]));
    }

    [Fact]
    public void AColumnRemovedFromItsSource_NoLongerRaisesItsRequests()
    {
        var g = new Grid();
        int requests = 0;
        g.Source.UnboundValueRequested += (_, _) => requests++;
        g.Source.SetColumns(new[] { g.Id });
        Assert.Null(g.Note.Owner);
        g.Note.SetUnboundValue(g.Orders[0], "x"); // no source to refresh: nothing throws
        Assert.Equal(0, requests);
    }

    [Fact]
    public void AnUnboundColumn_IsSavedInTheLayoutByItsKey_ButNotItsValues()
    {
        var g = new Grid();
        g.Note.SetUnboundValue(g.Orders[0], "secret");
        g.Note.Width = 222;
        string json = KumikoLayoutState.Capture(g.Source).ToJson();
        Assert.Contains("\"Note\"", json);
        Assert.DoesNotContain("secret", json);

        var restored = new Grid();
        KumikoLayoutState.FromJson(json).ApplyTo(restored.Source);
        Assert.Equal(222, restored.Note.Width);
    }

    // ── Editing ───────────────────────────────────────────────────

    private static readonly KumikoRect Bounds = new(0, 0, 100, 30);

    [Fact]
    public void AnUnboundCell_IsEditable_AndConvertsByColumnType()
    {
        var g = new Grid();
        g.Source.Culture = System.Globalization.CultureInfo.InvariantCulture;
        var amount = new KumikoColumn { Header = "Amount", Key = "Amount", IsUnbound = true, ColumnType = KumikoColumnType.Numeric };
        g.Source.SetColumns(new[] { g.Id, g.Customer, g.Total, g.Note, amount });
        var session = new EditSession();
        var changed = new List<CellValueChangedEventArgs>();
        session.CellValueChanged += (_, e) => changed.Add(e);

        Assert.True(session.BeginEdit(0, 3, g.Note, g.Source, Bounds));
        Assert.IsType<DrawnTextBox>(session.ActiveEditor).Text = "call back";
        Assert.True(session.CommitEdit(g.Source));
        Assert.Equal("call back", g.Note.GetUnboundValue(g.Orders[0]));

        Assert.True(session.BeginEdit(1, 4, amount, g.Source, Bounds));
        Assert.IsType<DrawnTextBox>(session.ActiveEditor).Text = "12.5";
        Assert.True(session.CommitEdit(g.Source));
        Assert.Equal(12.5m, amount.GetUnboundValue(g.Orders[1]));

        Assert.Equal(2, changed.Count);
        Assert.Equal("call back", changed[0].NewValue);
    }

    [Fact]
    public void AnExpressionCell_IsReadOnly_UnlessASetterOrWriteBackExists()
    {
        var g = new Grid();
        var session = new EditSession();
        Assert.False(session.BeginEdit(0, 2, g.Total, g.Source, Bounds));
        Assert.False(g.Source.SetCellValue(0, g.Total, 99m));

        g.Total.ValueSetter = (item, value) => ((Order)item).Quantity = Convert.ToInt32(value);
        Assert.True(session.BeginEdit(0, 2, g.Total, g.Source, Bounds));
        session.CancelEdit();
        Assert.True(g.Source.SetCellValue(0, g.Total, 7));
        Assert.Equal(7, g.Orders[0].Quantity);
    }

    [Fact]
    public void AComputerColumn_WritesThroughItsWriteBack_OrIsReadOnly()
    {
        var g = new Grid();
        var session = new EditSession();
        g.Total.ValueComputer = new DoubleQuantity();
        Assert.False(session.BeginEdit(0, 2, g.Total, g.Source, Bounds));
        Assert.False(g.Source.SetCellValue(0, g.Total, 1));

        g.Total.ValueComputer = new WritableQuantity();
        Assert.True(g.Source.SetCellValue(0, g.Total, 8m));
        Assert.Equal(8, g.Orders[0].Quantity);
        Assert.False(g.Source.SetCellValue(0, g.Total, "not a number")); // the write-back refuses it
        Assert.Equal(8, g.Orders[0].Quantity);
    }

    [Fact]
    public void AComputerThatRefusesWrites_FallsBackToUnboundStorage()
    {
        var column = new KumikoColumn { Key = "C", ValueComputer = new DoubleQuantity(), IsUnbound = true };
        var order = new Order { Quantity = 2 };
        var source = new KumikoSource();
        source.SetColumns(new[] { column });
        source.SetItems(new[] { order });

        Assert.False(column.IsComputedReadOnly(order));
        Assert.True(source.SetCellValue(0, column, "kept"));
        Assert.Equal("kept", column.GetUnboundValue(order));
        Assert.Equal(4, source.GetCellValue(0, column)); // the computer still supplies the shown value
    }

    [Fact]
    public void AnEditedUnboundCell_FollowsTheSortThatReadsIt()
    {
        var g = new Grid();
        foreach (var order in g.Orders) g.Note.SetUnboundValue(order, "m");
        g.Source.SetSort(g.Note, KumikoSortDirection.Ascending, order: 1);
        g.Source.SetSort(g.Id, KumikoSortDirection.Ascending, order: 2);
        Assert.Equal(new[] { 1, 2, 3 }, g.Ids());

        Assert.True(g.Source.SetCellValue(2, g.Note, "a"));
        Assert.Equal(new[] { 3, 1, 2 }, g.Ids());
    }

    // ── Hosts: the column menu groups by a computed column's key ──

    [Fact]
    public void ValueName_IsThePropertyName_ElseTheKey()
    {
        Assert.Equal("Total", new KumikoColumn { Key = "Total", Expression = "1" }.ValueName);
        Assert.Equal("Amount", new KumikoColumn { PropertyName = "Amount", Key = "K" }.ValueName);
        Assert.Equal("", new KumikoColumn { IsUnbound = true }.ValueName);
    }
}
