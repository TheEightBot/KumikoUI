using System.Globalization;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests;

/// <summary>The active filters in words (#374, <see cref="KumikoSource.GetFilterSummary"/>) and the events of <see cref="KumikoSource.ClearAllFilters"/>.</summary>
public class FilterSummaryTests
{
    private sealed record Row(string Dept, decimal Salary, DateTime Hired, bool Active);

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private readonly KumikoColumn _dept = new() { Header = "Department", PropertyName = "Dept" };
    private readonly KumikoColumn _salary = new() { Header = "Salary", PropertyName = "Salary", ColumnType = KumikoColumnType.Numeric, Format = "N0" };
    private readonly KumikoColumn _hired = new() { Header = "Hired", PropertyName = "Hired", ColumnType = KumikoColumnType.Date, Format = "yyyy-MM-dd" };
    private readonly KumikoColumn _active = new() { Header = "Active", PropertyName = "Active", ColumnType = KumikoColumnType.Boolean };
    private readonly KumikoSource _source = new() { Culture = English };

    public FilterSummaryTests()
    {
        _source.SetColumns(new[] { _dept, _salary, _hired, _active });
        _source.SetItems(new[]
        {
            new Row("Sales", 60_000, new DateTime(2020, 1, 2), true), new Row("Marketing", 40_000, new DateTime(2021, 1, 2), false),
            new Row("", 80_000, new DateTime(2022, 1, 2), true),
        });
    }

    private static FilterCondition Text(TextFilterOperator op, string? value = null) => new() { TextOperator = op, Value = value };
    private static FilterCondition Number(NumericFilterOperator op, double value) => new() { NumericOperator = op, Value = value };

    private void Values(KumikoColumn column, params string[] values) =>
        _source.SetColumnFilter(column, new FilterDescription(column) { SelectedValues = new HashSet<string>(values) });

    private void Conditions(KumikoColumn column, FilterCondition first, FilterCondition? second = null, FilterCombination combination = FilterCombination.And) =>
        _source.SetColumnFilter(column, new FilterDescription(column) { Condition1 = first, Condition2 = second, Combination = combination });

    [Fact]
    public void WithoutFilters_ItIsEmpty()
    {
        Assert.Equal("", _source.GetFilterSummary());
        _source.SearchText = "a"; // highlights only
        Assert.Equal("", _source.GetFilterSummary());
    }

    [Fact]
    public void AValueListAndACondition()
    {
        Conditions(_salary, Number(NumericFilterOperator.GreaterThan, 50_000));
        Values(_dept, "Sales", "Marketing");

        Assert.Equal("Department is Marketing, Sales and Salary > 50,000", _source.GetFilterSummary());
    }

    [Fact]
    public void AValueList_NamesThreeValues_AndCountsTheRest()
    {
        Values(_dept, "E", "D", "C", "B", "A");
        Assert.Equal("Department is A, B, C +2", _source.GetFilterSummary());
        Values(_dept, "");
        Assert.Equal($"Department is {_source.Strings.FilterBlanks}", _source.GetFilterSummary());
        Values(_dept);
        Assert.Equal("Department is 0 values", _source.GetFilterSummary());
    }

    [Theory]
    [InlineData(TextFilterOperator.Equals, "Department = a")]
    [InlineData(TextFilterOperator.NotEquals, "Department ≠ a")]
    [InlineData(TextFilterOperator.Contains, "Department contains a")]
    [InlineData(TextFilterOperator.NotContains, "Department does not contain a")]
    [InlineData(TextFilterOperator.StartsWith, "Department begins with a")]
    [InlineData(TextFilterOperator.EndsWith, "Department ends with a")]
    [InlineData(TextFilterOperator.Empty, "Department is empty")]
    [InlineData(TextFilterOperator.NotEmpty, "Department is not empty")]
    public void EveryTextOperator(TextFilterOperator op, string expected)
    {
        Conditions(_dept, Text(op, "a"));
        Assert.Equal(expected, _source.GetFilterSummary());
    }

    [Fact]
    public void DatesAndCheckBoxes_ReadAsTheCellsDo()
    {
        Conditions(_hired, new FilterCondition { DateOperator = DateFilterOperator.AfterOrEqual, Value = new DateTime(2021, 1, 2) });
        Assert.Equal("Hired ≥ 2021-01-02", _source.GetFilterSummary());
        _source.SetColumnFilter(_hired, null);

        Conditions(_active, new FilterCondition { Value = true });
        Assert.Equal($"Active = {_source.FormatCellValue(true, _active)}", _source.GetFilterSummary());
    }

    [Fact]
    public void TwoConditions_AreJoined_AndAnOrBesideAnAndGetsParentheses()
    {
        Conditions(_salary, Number(NumericFilterOperator.LessThan, 1), Number(NumericFilterOperator.GreaterThan, 5), FilterCombination.Or);
        Assert.Equal("Salary < 1 or Salary > 5", _source.GetFilterSummary());

        Values(_dept, "Sales");
        Assert.Equal("Department is Sales and (Salary < 1 or Salary > 5)", _source.GetFilterSummary());

        Conditions(_salary, Number(NumericFilterOperator.GreaterThanOrEqual, 1), Number(NumericFilterOperator.LessThanOrEqual, 5));
        Assert.Equal("Department is Sales and Salary ≥ 1 and Salary ≤ 5", _source.GetFilterSummary());
    }

    [Fact]
    public void PredefinedFilters_UseTheirText()
    {
        _salary.PredefinedFilters.Add(new KumikoPredefinedFilter { Name = "high", Text = "High", Condition = Number(NumericFilterOperator.GreaterThan, 70_000) });
        _salary.PredefinedFilters.Add(new KumikoPredefinedFilter { Name = "low", Condition = Number(NumericFilterOperator.LessThan, 50_000) });
        _source.SetColumnFilter(_salary, new FilterDescription(_salary) { PredefinedFilterNames = new HashSet<string> { "high", "low", "gone" } });
        Assert.Equal("Salary is High, low", _source.GetFilterSummary());
    }

    [Fact]
    public void AnExpression_ReadsAsItsTree_WithoutItsInactiveParts()
    {
        _source.SetFilterExpression(KumikoFilterExpression.Or(
            KumikoFilterExpression.Where("Dept", Text(TextFilterOperator.StartsWith, "S")),
            KumikoFilterExpression.Not(KumikoFilterExpression.And(
                KumikoFilterExpression.Where("Salary", Number(NumericFilterOperator.LessThan, 50_000)),
                KumikoFilterExpression.Where("Dept", Text(TextFilterOperator.NotEmpty)))),
            KumikoFilterExpression.Where("Nowhere", Text(TextFilterOperator.Contains, "x"))));

        Assert.Equal("Department begins with S or not (Salary < 50,000 and Department is not empty)", _source.GetFilterSummary());
        _source.SetFilter(_ => true);
        Assert.Equal("(Department begins with S or not (Salary < 50,000 and Department is not empty)) and Custom filter", _source.GetFilterSummary());
    }

    [Fact]
    public void ThePredicateAndASearchThatHidesRows()
    {
        _source.SetFilter(_ => true);
        _source.SearchFiltersRows = true;
        _source.SearchText = "abc";
        Assert.Equal("Custom filter and Search: abc", _source.GetFilterSummary());
        _source.SearchFiltersRows = false;
        Assert.Equal("Custom filter", _source.GetFilterSummary());
    }

    [Fact]
    public void ItIsKept_UntilSomethingItShowsChanges()
    {
        Values(_dept, "Sales");
        Conditions(_salary, Number(NumericFilterOperator.GreaterThan, 50_000));
        string first = _source.GetFilterSummary();
        _salary.Width += 10;
        _source.Refresh();
        Assert.Same(first, _source.GetFilterSummary());

        _dept.Header = "Team";
        Assert.StartsWith("Team is Sales", _source.GetFilterSummary());
        _salary.Format = "N1";
        Assert.EndsWith("Salary > 50,000.0", _source.GetFilterSummary());
        _source.ReorderColumn(1, 0);
        Assert.Equal("Salary > 50,000.0 and Team is Sales", _source.GetFilterSummary());
        _salary.IsVisible = false; // still filters
        Assert.Equal("Team is Sales and Salary > 50,000.0", _source.GetFilterSummary());
        _source.Culture = CultureInfo.GetCultureInfo("de-DE");
        Assert.EndsWith("50.000,0", _source.GetFilterSummary());
        _source.Strings = KumikoStrings.ForCulture(CultureInfo.GetCultureInfo("de"));
        Assert.Equal("Team ist Sales und Salary > 50.000,0", _source.GetFilterSummary());
    }

    [Fact]
    public void ABraceInAValue_IsText()
    {
        Values(_dept, "{0}", "{x");
        Assert.Contains("{x", _source.GetFilterSummary());
    }

    // ── ClearAllFilters ──────────────────────────────────────────

    [Fact]
    public void ClearAllFilters_RaisesTheEventsOfEveryFilteredColumn_AfterOneRebuild()
    {
        Values(_dept, "Sales");
        Conditions(_salary, Number(NumericFilterOperator.GreaterThan, 1));
        var events = new List<string>();
        _source.FilterChanging += (_, e) => events.Add($"changing {e.Column.Header} {e.NewFilter == null}");
        _source.FilterChanged += (_, e) => events.Add($"changed {e.Column!.Header} {_source.ActiveFilters.Count} {_source.RowCount}");
        _source.ViewChanged += (_, _) => events.Add("view");

        _source.ClearAllFilters();

        Assert.Equal(new[] { "changing Department True", "changing Salary True", "view", "changed Department 0 3", "changed Salary 0 3" }, events);
        events.Clear();
        _source.ClearAllFilters();
        Assert.Empty(events);
    }

    [Fact]
    public void ClearAllFilters_KeepsTheColumnsAHandlerCancels()
    {
        Values(_dept, "Sales");
        Conditions(_salary, Number(NumericFilterOperator.GreaterThan, 1));
        _source.SetFilter(_ => true);
        _source.FilterChanging += (_, e) => e.Cancel = e.Column == _dept;
        int views = 0;
        _source.ViewChanged += (_, _) => views++;

        _source.ClearAllFilters();
        Assert.Equal("Department is Sales", _source.GetFilterSummary());
        Assert.Equal((1, 1), (views, _source.RowCount));

        _source.ClearAllFilters(); // only the one it keeps is left
        Assert.Equal(1, views);
    }
}
