using System.Globalization;
using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests;

/// <summary>Per-column filter operators, default operator and text comparison (#373).</summary>
public class ColumnFilterOptionsTests
{
    private sealed class Row
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public double Amount { get; set; }
    }

    private static List<Row> Rows() => new()
    {
        new Row { Code = "ab", Name = "Ab", Amount = 1 },
        new Row { Code = "AB", Name = "AB", Amount = 2 },
        new Row { Code = "cd", Name = "cd", Amount = 3 },
    };

    private static (KumikoSource Source, KumikoColumn Code, KumikoColumn Name) Create()
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        var code = new KumikoColumn { Header = "Code", PropertyName = "Code" };
        var name = new KumikoColumn { Header = "Name", PropertyName = "Name" };
        source.SetColumns(new[] { code, name });
        source.SetItems(Rows());
        return (source, code, name);
    }

    private static List<string> Codes(KumikoSource source)
    {
        var list = new List<string>();
        for (int i = 0; i < source.RowCount; i++) list.Add(((Row)source.GetItem(i)).Code);
        return list;
    }

    // ── Defaults and the default condition ───────────────────────

    [Fact]
    public void Defaults_AreNull_AndTheDefaultConditionIsTheStockOne()
    {
        var column = new KumikoColumn();
        Assert.Null(column.AllowedTextFilterOperators);
        Assert.Null(column.DefaultTextFilterOperator);
        Assert.Null(column.FilterCompareOptions);
        Assert.Null(column.AllowedFilterOperatorsString);

        var condition = column.CreateDefaultFilterCondition();
        Assert.Equal(TextFilterOperator.Contains, condition.TextOperator);
        Assert.Equal(NumericFilterOperator.Equals, condition.NumericOperator);
        Assert.Equal(DateFilterOperator.Equals, condition.DateOperator);
        Assert.Null(condition.Value);
    }

    [Fact]
    public void CreateDefaultFilterCondition_HonorsTheDefaultOperators()
    {
        var column = new KumikoColumn
        {
            DefaultTextFilterOperator = TextFilterOperator.StartsWith,
            DefaultNumericFilterOperator = NumericFilterOperator.GreaterThan,
            DefaultDateFilterOperator = DateFilterOperator.After,
        };
        var condition = column.CreateDefaultFilterCondition();
        Assert.Equal(TextFilterOperator.StartsWith, condition.TextOperator);
        Assert.Equal(NumericFilterOperator.GreaterThan, condition.NumericOperator);
        Assert.Equal(DateFilterOperator.After, condition.DateOperator);
    }

    [Fact]
    public void CreateDefaultFilterCondition_FallsBackToTheFirstAllowedOperator_WhenTheStockOneIsNotAllowed()
    {
        var column = new KumikoColumn
        {
            AllowedTextFilterOperators = new[] { TextFilterOperator.StartsWith, TextFilterOperator.Equals },
        };
        Assert.Equal(TextFilterOperator.StartsWith, column.CreateDefaultFilterCondition().TextOperator);
    }

    [Fact]
    public void CreateDefaultFilterCondition_ReturnsANewConditionEachTime()
    {
        var column = new KumikoColumn();
        Assert.NotSame(column.CreateDefaultFilterCondition(), column.CreateDefaultFilterCondition());
    }

    // ── Change notification ──────────────────────────────────────

    [Fact]
    public void TheNewProperties_RaisePropertyChanged()
    {
        var column = new KumikoColumn();
        var names = new List<string?>();
        column.PropertyChanged += (_, e) => names.Add(e.PropertyName);

        column.AllowedTextFilterOperators = new[] { TextFilterOperator.Equals };
        column.AllowedNumericFilterOperators = new[] { NumericFilterOperator.Equals };
        column.AllowedDateFilterOperators = new[] { DateFilterOperator.Equals };
        column.DefaultTextFilterOperator = TextFilterOperator.Equals;
        column.DefaultNumericFilterOperator = NumericFilterOperator.LessThan;
        column.DefaultDateFilterOperator = DateFilterOperator.Before;
        column.FilterCompareOptions = CompareOptions.None;
        column.AllowedFilterOperatorsString = "Equals";

        Assert.Equal(new[]
        {
            nameof(KumikoColumn.AllowedTextFilterOperators), nameof(KumikoColumn.AllowedNumericFilterOperators),
            nameof(KumikoColumn.AllowedDateFilterOperators), nameof(KumikoColumn.DefaultTextFilterOperator),
            nameof(KumikoColumn.DefaultNumericFilterOperator), nameof(KumikoColumn.DefaultDateFilterOperator),
            nameof(KumikoColumn.FilterCompareOptions), nameof(KumikoColumn.AllowedTextFilterOperators),
            nameof(KumikoColumn.AllowedFilterOperatorsString),
        }, names);
    }

    // ── The XAML string form ─────────────────────────────────────

    [Fact]
    public void AllowedFilterOperatorsString_ParsesIntoTheListOfTheColumnType()
    {
        var text = new KumikoColumn { ColumnType = KumikoColumnType.Text, AllowedFilterOperatorsString = "StartsWith, equals" };
        Assert.Equal(new[] { TextFilterOperator.StartsWith, TextFilterOperator.Equals }, text.AllowedTextFilterOperators);
        Assert.Null(text.AllowedNumericFilterOperators);

        var number = new KumikoColumn { ColumnType = KumikoColumnType.Numeric, AllowedFilterOperatorsString = "GreaterThan,Equals" };
        Assert.Equal(new[] { NumericFilterOperator.GreaterThan, NumericFilterOperator.Equals }, number.AllowedNumericFilterOperators);

        var date = new KumikoColumn { ColumnType = KumikoColumnType.Date, AllowedFilterOperatorsString = "Before,After" };
        Assert.Equal(new[] { DateFilterOperator.Before, DateFilterOperator.After }, date.AllowedDateFilterOperators);
        Assert.Equal("Before,After", date.AllowedFilterOperatorsString);
    }

    [Fact]
    public void AllowedFilterOperatorsString_NullOrEmptyClearsTheList()
    {
        var column = new KumikoColumn { AllowedFilterOperatorsString = "Equals" };
        column.AllowedFilterOperatorsString = "";
        Assert.Null(column.AllowedTextFilterOperators);
        Assert.Null(column.AllowedFilterOperatorsString);
    }

    [Theory]
    [InlineData(KumikoColumnType.Text, "Before")]
    [InlineData(KumikoColumnType.Text, "Nope")]
    [InlineData(KumikoColumnType.Text, "7")]
    [InlineData(KumikoColumnType.Numeric, "StartsWith")]
    [InlineData(KumikoColumnType.Date, "Contains")]
    [InlineData(KumikoColumnType.Boolean, "Equals")]
    public void AllowedFilterOperatorsString_ThrowsForANameTheColumnTypeDoesNotHave(KumikoColumnType type, string names)
    {
        var column = new KumikoColumn { ColumnType = type };
        Assert.Throws<ArgumentException>(() => column.AllowedFilterOperatorsString = names);
        Assert.Null(column.AllowedFilterOperatorsString);
    }

    [Fact]
    public void AllowedFilterOperatorsString_IsParsedAgain_WhenTheColumnTypeChanges()
    {
        var column = new KumikoColumn { AllowedFilterOperatorsString = "Equals,NotEquals" };
        column.ColumnType = KumikoColumnType.Numeric;
        Assert.Null(column.AllowedTextFilterOperators);
        Assert.Equal(new[] { NumericFilterOperator.Equals, NumericFilterOperator.NotEquals }, column.AllowedNumericFilterOperators);

        column.ColumnType = KumikoColumnType.Date; // "Equals,NotEquals" fit the date operators too
        Assert.Equal(new[] { DateFilterOperator.Equals, DateFilterOperator.NotEquals }, column.AllowedDateFilterOperators);
    }

    // ── Case sensitivity ─────────────────────────────────────────

    [Fact]
    public void FilterCompareOptions_ChangesHowTheColumnsConditionsCompare_WithoutAffectingOtherColumns()
    {
        var (source, code, name) = Create();
        code.FilterCompareOptions = CompareOptions.None;

        source.SetColumnFilter(code, new FilterDescription(code)
        {
            Condition1 = new FilterCondition { TextOperator = TextFilterOperator.Equals, Value = "ab" },
        });
        Assert.Equal(new[] { "ab" }, Codes(source));

        source.SetColumnFilter(code, null);
        source.SetColumnFilter(name, new FilterDescription(name)
        {
            Condition1 = new FilterCondition { TextOperator = TextFilterOperator.Equals, Value = "ab" },
        });
        Assert.Equal(new[] { "ab", "AB" }, Codes(source)); // the grid-wide rule: ignore case
    }

    [Fact]
    public void FilterCompareOptions_AppliesToTheValueListAndItsUniqueValues()
    {
        var (source, code, name) = Create();
        Assert.Equal(2, source.GetUniqueColumnValues(code).Count);

        code.FilterCompareOptions = CompareOptions.None;
        Assert.Equal(3, source.GetUniqueColumnValues(code).Count); // "ab" and "AB" are two entries now
        Assert.Equal(2, source.GetUniqueColumnValues(name).Count);

        source.SetColumnFilter(code, new FilterDescription(code) { SelectedValues = new HashSet<string> { "ab" } });
        Assert.Equal(new[] { "ab" }, Codes(source));
    }

    [Fact]
    public void FilterCompareOptions_ChangeRebuildsAnActiveFilter()
    {
        var (source, code, _) = Create();
        source.SetColumnFilter(code, new FilterDescription(code)
        {
            Condition1 = new FilterCondition { TextOperator = TextFilterOperator.Equals, Value = "ab" },
        });
        Assert.Equal(new[] { "ab", "AB" }, Codes(source));

        code.FilterCompareOptions = CompareOptions.None;
        Assert.Equal(new[] { "ab" }, Codes(source));

        code.FilterCompareOptions = null;
        Assert.Equal(new[] { "ab", "AB" }, Codes(source));
    }

    [Fact]
    public void FilterDescriptionEvaluate_UsesTheColumnsOptions()
    {
        var column = new KumikoColumn { PropertyName = "Code", FilterCompareOptions = CompareOptions.None };
        var filter = new FilterDescription(column)
        {
            Condition1 = new FilterCondition { TextOperator = TextFilterOperator.StartsWith, Value = "ab" },
            SelectedValues = new HashSet<string> { "abc" },
        };
        Assert.True(filter.Evaluate("abc", "abc"));
        Assert.False(filter.Evaluate("ABC", "ABC"));
    }

    [Fact]
    public void TheColumnComparer_IsCached_AndFollowsTheCultureAndOptions()
    {
        var column = new KumikoColumn { FilterCompareOptions = CompareOptions.None };
        var invariant = new KumikoComparer(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase);
        var first = column.ResolveFilterComparer(invariant);
        Assert.Same(first, column.ResolveFilterComparer(invariant));
        Assert.Equal(CompareOptions.None, first.Options);

        column.FilterCompareOptions = CompareOptions.IgnoreCase | CompareOptions.IgnoreSymbols;
        Assert.NotSame(first, column.ResolveFilterComparer(invariant));

        column.FilterCompareOptions = null;
        Assert.Same(invariant, column.ResolveFilterComparer(invariant));
    }

    // ── The popup ────────────────────────────────────────────────

    private static DrawnFilterPopup Open(KumikoSource source, KumikoColumn column)
    {
        var popup = new DrawnFilterPopup(column, source);
        var manager = new PopupManager();
        manager.Show(popup, new KumikoRect(0, 0, 150, 0));
        var focus = new DrawnFocusManager();
        focus.Register(popup);
        focus.SetFocus(popup);
        popup.OnDraw(new RecordingDrawingContext());
        return popup;
    }

    [Fact]
    public void ThePopup_ListsOnlyTheAllowedOperators_InTheirOrder_AndStartsOnTheDefault()
    {
        var (source, code, _) = Create();
        code.AllowedFilterOperatorsString = "Equals,StartsWith";
        code.DefaultTextFilterOperator = TextFilterOperator.StartsWith;

        var popup = Open(source, code);
        var strings = source.Strings;
        Assert.Equal(
            new[] { strings.FilterOperatorLabel(TextFilterOperator.Equals), strings.FilterOperatorLabel(TextFilterOperator.StartsWith) },
            popup.OperatorBox(0).Items.Select(i => i.DisplayText));
        Assert.Equal(TextFilterOperator.StartsWith, popup.OperatorBox(0).SelectedValue);
        Assert.Equal(TextFilterOperator.StartsWith, popup.OperatorBox(1).SelectedValue);
    }

    [Fact]
    public void ThePopup_WithoutSettings_ListsEveryOperator_AndStartsOnContains()
    {
        var (source, code, _) = Create();
        var popup = Open(source, code);
        Assert.Equal(8, popup.OperatorBox(0).Items.Count);
        Assert.Equal(TextFilterOperator.Contains, popup.OperatorBox(0).SelectedValue);
    }

    [Fact]
    public void ThePopup_KeepsTheOperatorOfAConditionSetFromCode_EvenWhenNotAllowed()
    {
        var (source, code, _) = Create();
        code.AllowedTextFilterOperators = new[] { TextFilterOperator.Equals };
        source.SetColumnFilter(code, new FilterDescription(code)
        {
            Condition1 = new FilterCondition { TextOperator = TextFilterOperator.EndsWith, Value = "d" },
        });
        Assert.Equal(new[] { "cd" }, Codes(source)); // the code-set condition still filters

        var popup = Open(source, code);
        Assert.Equal(2, popup.OperatorBox(0).Items.Count);
        Assert.Equal(TextFilterOperator.EndsWith, popup.OperatorBox(0).SelectedValue);
    }

    [Fact]
    public void ThePopup_NumericAllowedOperatorsAndDefault()
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        var amount = new KumikoColumn
        {
            PropertyName = "Amount",
            ColumnType = KumikoColumnType.Numeric,
            AllowedNumericFilterOperators = new[] { NumericFilterOperator.GreaterThan, NumericFilterOperator.LessThan },
            DefaultNumericFilterOperator = NumericFilterOperator.LessThan,
        };
        source.SetColumns(new[] { amount });
        source.SetItems(Rows());
        var popup = Open(source, amount);
        Assert.Equal(2, popup.OperatorBox(0).Items.Count);
        Assert.Equal(NumericFilterOperator.LessThan, popup.OperatorBox(0).SelectedValue);
    }
}
