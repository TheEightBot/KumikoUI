using System.Globalization;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Components;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Components;

/// <summary>
/// The filter popup as an assistive technology sees it (#456): the parts of the Values and the Conditions pages, the
/// predefined filters, which part has the focus, and what each part does when it is used.
/// </summary>
public class DrawnFilterPopupSemanticsTests
{
    private sealed class Row
    {
        public string Name { get; set; } = "";
        public double Amount { get; set; }
        public DateTime When { get; set; }
    }

    private static readonly DateTime Day = new(2024, 3, 15);

    private static KumikoSource Create(out KumikoColumn name, out KumikoColumn amount, out KumikoColumn when)
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        name = new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 150 };
        amount = new KumikoColumn { Header = "Amount", PropertyName = "Amount", Width = 150, ColumnType = KumikoColumnType.Numeric };
        when = new KumikoColumn { Header = "When", PropertyName = "When", Width = 150, ColumnType = KumikoColumnType.Date };
        source.SetColumns(new[] { name, amount, when });
        source.SetItems(new List<Row>
        {
            new() { Name = "Alpha", Amount = 5, When = Day.AddDays(-2) },
            new() { Name = "Beta", Amount = 12, When = Day },
            new() { Name = "Gamma", Amount = 40, When = Day.AddDays(3) },
        });
        return source;
    }

    private static DrawnFilterPopup Open(KumikoSource source, KumikoColumn column)
    {
        var popup = new DrawnFilterPopup(column, source);
        var manager = new PopupManager();
        manager.Show(popup, new KumikoRect(0, 0, 150, 0));
        popup.OnDraw(new RecordingDrawingContext());
        return popup;
    }

    private static IDrawnSemantics Semantics(DrawnFilterPopup popup) => popup;

    private static List<(int Id, DrawnSemanticItem Info)> Items(DrawnFilterPopup popup)
    {
        var ids = new List<int>();
        Semantics(popup).GetSemanticItems(ids);
        return ids.Select(id =>
        {
            Assert.True(Semantics(popup).TryGetSemanticItem(id, out var info), $"part {id}");
            return (id, info);
        }).ToList();
    }

    private static int Part(DrawnFilterPopup popup, string name, KumikoSemanticRole? role = null) =>
        Items(popup).Single(i => i.Info.Name == name && (role is null || i.Info.Role == role)).Id;

    private static DrawnSemanticItem Info(DrawnFilterPopup popup, int id)
    {
        Assert.True(Semantics(popup).TryGetSemanticItem(id, out var info));
        return info;
    }

    private static bool Do(DrawnFilterPopup popup, int id, KumikoSemanticActions action, string? text = null) =>
        Semantics(popup).PerformSemanticItem(id, action, new KumikoSemanticActionArgs { Text = text });

    // ── The Values page ───────────────────────────────────────────

    [Fact]
    public void TheValuesPage_ListsItsParts_InOrder()
    {
        var source = Create(out var name, out _, out _);
        var popup = Open(source, name);
        var strings = source.Strings;
        var items = Items(popup);

        Assert.Equal(KumikoSemanticRole.Dialog, Semantics(popup).SemanticRole);
        Assert.Equal("Name", Semantics(popup).SemanticName);
        Assert.Equal(3, Semantics(popup).SemanticItemCount);
        Assert.Equal(KumikoSemanticRole.Button, items[0].Info.Role);
        Assert.Equal(KumikoSemanticRole.Button, items[1].Info.Role);
        Assert.NotEqual(items[0].Info.Name, items[1].Info.Name);
        Assert.Equal(
            [strings.FilterValuesTab, strings.FilterConditionsTab, strings.FilterSearchPlaceholder, strings.FilterSelectAll,
                strings.FilterDeselectAll, "Alpha", "Beta", "Gamma", strings.FilterOk, strings.FilterCancel, strings.FilterClear],
            items.Skip(2).Select(i => i.Info.Name));

        var valuesTab = items[2].Info;
        Assert.Equal((KumikoSemanticRole.Tab, 1, 2), (valuesTab.Role, valuesTab.PositionInSet, valuesTab.SetSize));
        Assert.True(valuesTab.States.HasFlag(KumikoSemanticStates.Selected));
        Assert.False(items[3].Info.States.HasFlag(KumikoSemanticStates.Selected));
        Assert.Equal(KumikoSemanticRole.TextBox, items[4].Info.Role);

        var beta = items.Single(i => i.Info.Name == "Beta").Info;
        Assert.Equal((KumikoSemanticRole.CheckBox, 2, 3), (beta.Role, beta.PositionInSet, beta.SetSize));
        Assert.True(beta.States.HasFlag(KumikoSemanticStates.Checked));
        Assert.True(beta.Bounds.Height > 0);
    }

    [Fact]
    public void PartsOfTheOtherPage_OrThatDoNotExist_AreNotFound()
    {
        var source = Create(out var name, out _, out _);
        var popup = Open(source, name);
        var semantics = Semantics(popup);

        var ids = new List<int>();
        semantics.GetSemanticItems(ids);
        int okPart = Part(popup, source.Strings.FilterOk);
        int firstValue = Part(popup, "Alpha");
        // Every number that is not listed is unknown: the Conditions page's parts, a predefined filter, a value past the end
        for (int id = 0; id < okPart + 10; id++)
            if (!ids.Contains(id)) Assert.False(semantics.TryGetSemanticItem(id, out _), $"part {id}");
        Assert.False(semantics.TryGetSemanticItem(1000, out _));
        Assert.False(semantics.TryGetSemanticItem(firstValue + 3, out _));
        Assert.False(semantics.PerformSemanticItem(1000, KumikoSemanticActions.Activate, default));
        Assert.False(semantics.PerformSemanticItem(firstValue + 3, KumikoSemanticActions.Activate, default));
        Assert.False(semantics.PerformSemanticItem(okPart + 50, KumikoSemanticActions.Activate, default));
    }

    [Fact]
    public void TheSortButtons_AskForBothDirections()
    {
        var source = Create(out var name, out _, out _);
        var popup = Open(source, name);
        var asked = new List<KumikoSortDirection>();
        popup.SortRequested += (_, direction) => asked.Add(direction);
        var items = Items(popup);

        Assert.True(Do(popup, items[0].Id, KumikoSemanticActions.Activate));
        Assert.True(Do(popup, items[1].Id, KumikoSemanticActions.Activate));

        Assert.Equal([name.FirstSortDirection, KumikoColumn.Opposite(name.FirstSortDirection)], asked);
        Assert.NotEqual(asked[0], asked[1]);
    }

    [Fact]
    public void TheSearchBox_TakesText_AndNarrowsTheValues()
    {
        var source = Create(out var name, out _, out _);
        var popup = Open(source, name);
        int search = Part(popup, source.Strings.FilterSearchPlaceholder);

        Assert.True(Do(popup, search, KumikoSemanticActions.SetValue, "mm"));

        Assert.Equal("mm", Info(popup, search).Value);
        Assert.Equal(["Gamma"], Items(popup).Where(i => i.Info.Role == KumikoSemanticRole.CheckBox).Select(i => i.Info.Name));
        Assert.Equal(1, Semantics(popup).SemanticItemCount);
        Assert.Equal(search, Semantics(popup).FocusedSemanticItem);
        Assert.True(Do(popup, search, KumikoSemanticActions.Focus));
    }

    [Fact]
    public void TheValues_ToggleWhenUsed_AndFocusWithoutToggling()
    {
        var source = Create(out var name, out _, out _);
        var popup = Open(source, name);
        int beta = Part(popup, "Beta");

        Assert.True(Do(popup, beta, KumikoSemanticActions.Focus));
        Assert.True(Info(popup, beta).States.HasFlag(KumikoSemanticStates.Checked));
        Assert.Equal(beta, Semantics(popup).FocusedSemanticItem);

        Assert.True(Do(popup, beta, KumikoSemanticActions.Toggle));
        Assert.True(Info(popup, beta).States.HasFlag(KumikoSemanticStates.Unchecked));
        Assert.Equal(["Alpha", "Gamma"], popup.CheckedValues.OrderBy(v => v));

        Assert.True(Do(popup, Part(popup, source.Strings.FilterDeselectAll), KumikoSemanticActions.Activate));
        Assert.Empty(popup.CheckedValues);
        Assert.True(Do(popup, Part(popup, source.Strings.FilterSelectAll), KumikoSemanticActions.Activate));
        Assert.Equal(3, popup.CheckedValues.Count);
    }

    [Fact]
    public void Ok_Cancel_AndClear_DoWhatTheirButtonsDo()
    {
        var source = Create(out var name, out _, out _);
        var popup = Open(source, name);
        var events = new List<string>();
        popup.FilterApplied += (_, _) => events.Add("applied");
        popup.FilterCancelled += (_, _) => events.Add("canceled");
        popup.FilterCleared += (_, _) => events.Add("cleared");

        Do(popup, Part(popup, "Alpha"), KumikoSemanticActions.Toggle);
        Assert.True(Do(popup, Part(popup, source.Strings.FilterOk), KumikoSemanticActions.Activate));
        Assert.Equal(2, source.RowCount);
        Assert.True(Do(popup, Part(popup, source.Strings.FilterCancel), KumikoSemanticActions.Activate));
        Assert.Equal(2, source.RowCount);
        Assert.True(Do(popup, Part(popup, source.Strings.FilterClear), KumikoSemanticActions.Activate));
        Assert.Equal(3, source.RowCount);
        Assert.Equal(["applied", "canceled", "cleared"], events);
    }

    // ── The Conditions page ───────────────────────────────────────

    [Fact]
    public void TheConditionsTab_SwitchesThePage_AndItsParts()
    {
        var source = Create(out _, out var amount, out _);
        var popup = Open(source, amount);
        var strings = source.Strings;

        Assert.True(Do(popup, Part(popup, strings.FilterConditionsTab), KumikoSemanticActions.Activate));

        Assert.Equal(KumikoFilterPopupMode.Conditions, popup.Mode);
        Assert.Equal(0, Semantics(popup).SemanticItemCount);
        var items = Items(popup);
        Assert.DoesNotContain(items, i => i.Info.Role == KumikoSemanticRole.CheckBox);
        Assert.DoesNotContain(items, i => i.Info.Name == strings.FilterSelectAll);
        Assert.True(items.Single(i => i.Info.Name == strings.FilterConditionsTab && i.Info.Role == KumikoSemanticRole.Tab).Info.States.HasFlag(KumikoSemanticStates.Selected));

        var operators = items.Where(i => i.Info.Role == KumikoSemanticRole.ComboBox).ToList();
        Assert.Equal(2, operators.Count);
        Assert.Equal(popup.OperatorBox(0).SelectedText, operators[0].Info.Value);
        Assert.True(operators[0].Info.Actions.HasFlag(KumikoSemanticActions.Increment));

        var and = items.Single(i => i.Info.Name == strings.FilterAnd).Info;
        var or = items.Single(i => i.Info.Name == strings.FilterOr).Info;
        Assert.Equal((KumikoSemanticRole.RadioButton, 1, 2), (and.Role, and.PositionInSet, and.SetSize));
        Assert.True(and.States.HasFlag(KumikoSemanticStates.Selected));
        Assert.False(or.States.HasFlag(KumikoSemanticStates.Selected));
        Assert.Equal(DrawnFilterPopup.FocusStop.Operator1, popup.CurrentStop); // the focus moves onto the page
        Assert.Equal(operators[0].Id, Semantics(popup).FocusedSemanticItem);
        popup.SetStop(DrawnFilterPopup.FocusStop.ModeSwitch, announce: false);
        Assert.Equal(Part(popup, strings.FilterConditionsTab, KumikoSemanticRole.Tab), Semantics(popup).FocusedSemanticItem);

        Assert.True(Do(popup, Part(popup, strings.FilterValuesTab), KumikoSemanticActions.Activate));
        Assert.Equal(KumikoFilterPopupMode.Values, popup.Mode);
        Assert.Equal(Part(popup, strings.FilterValuesTab), Semantics(popup).FocusedSemanticItem);
    }

    [Fact]
    public void TheOperators_StepUpAndDown_WithinTheirList()
    {
        var source = Create(out _, out var amount, out _);
        var popup = Open(source, amount);
        popup.Mode = KumikoFilterPopupMode.Conditions;
        var box = popup.OperatorBox(0);
        int op1 = Items(popup).First(i => i.Info.Role == KumikoSemanticRole.ComboBox).Id;
        box.SelectedIndex = 0;
        popup.OperatorBox(1).SelectedIndex = 0;

        Assert.True(Do(popup, op1, KumikoSemanticActions.Decrement));
        Assert.Equal(0, box.SelectedIndex);
        Assert.True(Do(popup, op1, KumikoSemanticActions.Increment));
        Assert.Equal(1, box.SelectedIndex);
        Assert.Equal(box.SelectedText, Info(popup, op1).Value);
        Assert.True(Do(popup, op1, KumikoSemanticActions.Focus));
        Assert.Equal(1, box.SelectedIndex);
        Assert.Equal(DrawnFilterPopup.FocusStop.Operator1, popup.CurrentStop);
        Assert.Equal(op1, Semantics(popup).FocusedSemanticItem);

        for (int i = 0; i < box.Items.Count + 2; i++) Do(popup, op1, KumikoSemanticActions.Increment);
        Assert.Equal(box.Items.Count - 1, box.SelectedIndex);

        int op2 = Items(popup).Where(i => i.Info.Role == KumikoSemanticRole.ComboBox).Last().Id;
        Assert.True(Do(popup, op2, KumikoSemanticActions.Increment));
        Assert.Equal(1, popup.OperatorBox(1).SelectedIndex);
        Assert.Equal(DrawnFilterPopup.FocusStop.Operator2, popup.CurrentStop);
        Assert.Equal(op2, Semantics(popup).FocusedSemanticItem);
    }

    [Fact]
    public void ANumberCondition_IsTyped_Combined_AndApplied()
    {
        var source = Create(out _, out var amount, out _);
        var popup = Open(source, amount);
        var strings = source.Strings;
        popup.Mode = KumikoFilterPopupMode.Conditions;
        var operators = popup.OperatorBox(0).Items;
        popup.OperatorBox(0).SelectedIndex = Enumerable.Range(0, operators.Count).Single(i => operators[i].Value is NumericFilterOperator.GreaterThan);
        var values = Items(popup).Where(i => i.Info.Name == strings.FilterValuePlaceholder).ToList();
        Assert.Equal(2, values.Count); // a value for each row whose operator needs one

        Assert.True(Do(popup, values[0].Id, KumikoSemanticActions.SetValue, "10"));
        Assert.Equal("10", Info(popup, values[0].Id).Value);
        Assert.Equal(values[0].Id, Semantics(popup).FocusedSemanticItem);

        int or = Part(popup, strings.FilterOr);
        Assert.True(Do(popup, or, KumikoSemanticActions.Activate));
        Assert.Equal(FilterCombination.Or, popup.Combination);
        Assert.True(Info(popup, or).States.HasFlag(KumikoSemanticStates.Selected));
        popup.SetStop(DrawnFilterPopup.FocusStop.Combination, announce: false);
        Assert.Equal(or, Semantics(popup).FocusedSemanticItem);
        int and = Part(popup, strings.FilterAnd);
        Assert.True(Do(popup, and, KumikoSemanticActions.Activate));
        Assert.Equal(and, Semantics(popup).FocusedSemanticItem);

        Assert.True(Do(popup, Part(popup, strings.FilterOk), KumikoSemanticActions.Activate));
        Assert.Equal(2, source.RowCount);
    }

    [Fact]
    public void AValueThatDoesNotParse_MarksItsRowInvalid()
    {
        var source = Create(out _, out var amount, out _);
        var popup = Open(source, amount);
        var strings = source.Strings;
        popup.Mode = KumikoFilterPopupMode.Conditions;
        int value1 = Items(popup).First(i => i.Info.Name == strings.FilterValuePlaceholder).Id;
        Do(popup, value1, KumikoSemanticActions.SetValue, "lots");

        Assert.False(Info(popup, value1).States.HasFlag(KumikoSemanticStates.Invalid));
        Assert.True(Do(popup, Part(popup, strings.FilterOk), KumikoSemanticActions.Activate));

        Assert.Equal(strings.EnterNumber, popup.ConditionError);
        Assert.True(Info(popup, value1).States.HasFlag(KumikoSemanticStates.Invalid));
        Assert.Equal(3, source.RowCount);
    }

    [Fact]
    public void ADateCondition_ParsesItsText_InTheSourcesCulture()
    {
        var source = Create(out _, out _, out var when);
        var popup = Open(source, when);
        var strings = source.Strings;
        popup.Mode = KumikoFilterPopupMode.Conditions;
        int value1 = Items(popup).First(i => i.Info.Name == strings.FilterValuePlaceholder).Id;
        var empty = Info(popup, value1);
        Assert.Equal((KumikoSemanticRole.TextBox, string.Empty), (empty.Role, empty.Value));
        Assert.True(empty.Actions.HasFlag(KumikoSemanticActions.SetValue));

        Assert.True(Do(popup, value1, KumikoSemanticActions.SetValue, "2024-03-15"));
        Assert.Equal(Day, popup.ValueDatePicker(0).SelectedDate);
        Assert.False(string.IsNullOrEmpty(Info(popup, value1).Value));

        Assert.False(Do(popup, value1, KumikoSemanticActions.SetValue, "the ides of March"));
        Assert.Equal(Day, popup.ValueDatePicker(0).SelectedDate);

        Assert.True(Do(popup, value1, KumikoSemanticActions.SetValue, " "));
        Assert.Null(popup.ValueDatePicker(0).SelectedDate);
        Assert.Equal(string.Empty, Info(popup, value1).Value);
    }

    // ── Predefined filters ────────────────────────────────────────

    [Fact]
    public void PredefinedFilters_AreCheckBoxes_ThatToggleWhenUsed()
    {
        var source = Create(out _, out var amount, out _);
        amount.PredefinedFilters.Add(new KumikoPredefinedFilter { Name = "big", Text = "Big", Predicate = v => v is double d && d > 20 });
        amount.PredefinedFilters.Add(new KumikoPredefinedFilter { Name = "small", Text = "Small", Predicate = v => v is double d && d < 10 });
        var popup = Open(source, amount);
        int big = Part(popup, "Big"), small = Part(popup, "Small");
        Assert.Equal((KumikoSemanticRole.CheckBox, 2, 2), (Info(popup, small).Role, Info(popup, small).PositionInSet, Info(popup, small).SetSize));
        Assert.True(Info(popup, big).States.HasFlag(KumikoSemanticStates.Unchecked));
        Assert.False(Semantics(popup).TryGetSemanticItem(small + 1, out _));
        Assert.False(Do(popup, small + 1, KumikoSemanticActions.Activate));

        Assert.True(Do(popup, small, KumikoSemanticActions.Focus));
        Assert.True(Info(popup, small).States.HasFlag(KumikoSemanticStates.Unchecked));
        Assert.Equal(DrawnFilterPopup.FocusStop.Quick, popup.CurrentStop);
        Assert.Equal(small, Semantics(popup).FocusedSemanticItem);

        Assert.True(Do(popup, big, KumikoSemanticActions.Activate));
        Assert.True(Info(popup, big).States.HasFlag(KumikoSemanticStates.Checked));
        Assert.Equal(big, Semantics(popup).FocusedSemanticItem);
        Do(popup, Part(popup, source.Strings.FilterOk), KumikoSemanticActions.Activate);
        Assert.Equal(1, source.RowCount);
    }

    [Fact]
    public void TheFocus_FollowsTheButtonsRow()
    {
        var source = Create(out var name, out _, out _);
        var popup = Open(source, name);
        var strings = source.Strings;

        popup.SetStop(DrawnFilterPopup.FocusStop.Ok, announce: false);
        Assert.Equal(Part(popup, strings.FilterOk), Semantics(popup).FocusedSemanticItem);
        popup.SetStop(DrawnFilterPopup.FocusStop.Cancel, announce: false);
        Assert.Equal(Part(popup, strings.FilterCancel), Semantics(popup).FocusedSemanticItem);
        popup.SetStop(DrawnFilterPopup.FocusStop.Clear, announce: false);
        Assert.Equal(Part(popup, strings.FilterClear), Semantics(popup).FocusedSemanticItem);
    }
}
