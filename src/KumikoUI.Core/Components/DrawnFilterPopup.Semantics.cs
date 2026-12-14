using System.Globalization;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>How the filter popup describes its parts to the accessibility tree (#456): its controls, then the listed values.</summary>
public sealed partial class DrawnFilterPopup : IDrawnSemantics
{
    // The numbers of the popup's parts. A predefined filter is QuickPart + its index, a value ValuePart + its index.
    private const int FirstSortPart = 0, SecondSortPart = 1, ValuesTabPart = 2, ConditionsTabPart = 3, SearchPart = 4,
        SelectAllPart = 5, DeselectAllPart = 6, Operator1Part = 7, Value1Part = 8, AndPart = 9, OrPart = 10,
        Operator2Part = 11, Value2Part = 12, OkPart = 13, CancelPart = 14, ClearPart = 15, NotePart = 16;
    private const int QuickPart = 1000;
    private const int ValuePart = 1_000_000;

    KumikoSemanticRole IDrawnSemantics.SemanticRole => KumikoSemanticRole.Dialog;

    string? IDrawnSemantics.SemanticName => _column.Header;

    int IDrawnSemantics.SemanticItemCount => _mode == KumikoFilterPopupMode.Values ? _visible.Count : 0;

    int IDrawnSemantics.FocusedSemanticItem => _stop switch
    {
        FocusStop.ModeSwitch => _mode == KumikoFilterPopupMode.Values ? ValuesTabPart : ConditionsTabPart,
        FocusStop.Quick => QuickPart + _quickFocus,
        FocusStop.Search => _focusIndex >= 0 && _focusIndex < _visible.Count ? ValuePart + _visible[_focusIndex] : SearchPart,
        FocusStop.Operator1 => Operator1Part,
        FocusStop.Value1 => Value1Part,
        FocusStop.Combination => _combination == FilterCombination.And ? AndPart : OrPart,
        FocusStop.Operator2 => Operator2Part,
        FocusStop.Value2 => Value2Part,
        FocusStop.Ok => OkPart,
        FocusStop.Cancel => CancelPart,
        _ => ClearPart,
    };

    void IDrawnSemantics.GetSemanticItems(List<int> buffer)
    {
        EnsureSearchApplied();
        buffer.Add(FirstSortPart);
        buffer.Add(SecondSortPart);
        if (HasConditionPage)
        {
            buffer.Add(ValuesTabPart);
            buffer.Add(ConditionsTabPart);
        }
        for (int i = 0; i < _quick.Length; i++) buffer.Add(QuickPart + i);
        if (_mode == KumikoFilterPopupMode.Values)
        {
            buffer.Add(SearchPart);
            buffer.Add(SelectAllPart);
            buffer.Add(DeselectAllPart);
            int first = Math.Max(0, (int)(_scrollOffset / CheckboxItemHeight));
            int last = Math.Min(_visible.Count - 1, (int)((_scrollOffset + ListViewHeight - 0.5f) / CheckboxItemHeight));
            for (int i = first; i <= last; i++) buffer.Add(ValuePart + _visible[i]);
            if (ValuesNote != null) buffer.Add(NotePart);
        }
        else
        {
            buffer.Add(Operator1Part);
            if (ShowsValue(0)) buffer.Add(Value1Part);
            buffer.Add(AndPart);
            buffer.Add(OrPart);
            buffer.Add(Operator2Part);
            if (ShowsValue(1)) buffer.Add(Value2Part);
        }
        buffer.Add(OkPart);
        buffer.Add(CancelPart);
        buffer.Add(ClearPart);
    }

    bool IDrawnSemantics.TryGetSemanticItem(int item, out DrawnSemanticItem info)
    {
        EnsureSearchApplied();
        var layout = Layout();
        var strings = Strings;
        info = default;
        if (item >= ValuePart) return TryGetValueItem(item - ValuePart, layout, ref info);
        if (item >= QuickPart)
        {
            int index = item - QuickPart;
            if (index >= _quick.Length) return false;
            info = CheckItem(_quick[index].Text, _quick[index].IsChecked,
                new KumikoRect(layout.Quick.X, layout.Quick.Y + index * QuickRowHeight, layout.Quick.Width, QuickRowHeight),
                index + 1, _quick.Length);
            return true;
        }

        bool values = _mode == KumikoFilterPopupMode.Values;
        switch (item)
        {
            case FirstSortPart:
                info = DrawnSemanticItem.Button(strings.SortLabel(_column.ColumnType, _column.FirstSortDirection), layout.FirstSortRow);
                return true;
            case SecondSortPart:
                info = DrawnSemanticItem.Button(
                    strings.SortLabel(_column.ColumnType, KumikoColumn.Opposite(_column.FirstSortDirection)), layout.SecondSortRow);
                return true;
            case ValuesTabPart when HasConditionPage:
                info = Choice(KumikoSemanticRole.Tab, strings.FilterValuesTab, values, layout.ValuesTab, 1);
                return true;
            case ConditionsTabPart when HasConditionPage:
                info = Choice(KumikoSemanticRole.Tab, strings.FilterConditionsTab, !values, layout.ConditionsTab, 2);
                return true;
            case SearchPart when values:
                info = DrawnSemanticItem.TextBox(strings.FilterSearchPlaceholder, _search, layout.Search);
                return true;
            case SelectAllPart when values:
                info = DrawnSemanticItem.Button(strings.FilterSelectAll, layout.SelectAll);
                return true;
            case DeselectAllPart when values:
                info = DrawnSemanticItem.Button(strings.FilterDeselectAll, layout.DeselectAll);
                return true;
            case Operator1Part or Operator2Part when !values:
                int row = item == Operator1Part ? 0 : 1;
                info = new DrawnSemanticItem
                {
                    Role = KumikoSemanticRole.ComboBox,
                    Name = strings.FilterConditionsTab,
                    Value = _operators[row].SelectedText,
                    Bounds = row == 0 ? layout.Conditions.Operator1 : layout.Conditions.Operator2,
                    States = KumikoSemanticStates.Focusable,
                    Actions = KumikoSemanticActions.Focus | KumikoSemanticActions.Increment | KumikoSemanticActions.Decrement,
                };
                return true;
            case Value1Part or Value2Part when !values && ShowsValue(item == Value1Part ? 0 : 1):
                DescribeConditionValue(item == Value1Part ? 0 : 1, layout, ref info);
                return true;
            case AndPart when !values:
                info = Choice(KumikoSemanticRole.RadioButton, strings.FilterAnd, _combination == FilterCombination.And, layout.Conditions.And, 1);
                return true;
            case OrPart when !values:
                info = Choice(KumikoSemanticRole.RadioButton, strings.FilterOr, _combination == FilterCombination.Or, layout.Conditions.Or, 2);
                return true;
            case NotePart when values && ValuesNote is { } note:
                info = new DrawnSemanticItem { Role = KumikoSemanticRole.Text, Name = note, Bounds = NoteBounds(layout.List) };
                return true;
            case OkPart:
                info = DrawnSemanticItem.Button(strings.FilterOk, layout.Ok);
                return true;
            case CancelPart:
                info = DrawnSemanticItem.Button(strings.FilterCancel, layout.Cancel);
                return true;
            case ClearPart:
                info = DrawnSemanticItem.Button(strings.FilterClear, layout.Clear);
                return true;
            default:
                return false;
        }
    }

    bool IDrawnSemantics.PerformSemanticItem(int item, KumikoSemanticActions action, in KumikoSemanticActionArgs args)
    {
        EnsureSearchApplied();
        if (item >= ValuePart) return PerformValueItem(item - ValuePart, action);
        if (item >= QuickPart)
        {
            int index = item - QuickPart;
            if (index >= _quick.Length) return false;
            _quickFocus = index;
            SetStop(FocusStop.Quick, announce: false);
            if (action != KumikoSemanticActions.Focus) ToggleQuick(index);
            return true;
        }

        switch (item)
        {
            case FirstSortPart: SortRequested?.Invoke(this, _column.FirstSortDirection); break;
            case SecondSortPart: SortRequested?.Invoke(this, KumikoColumn.Opposite(_column.FirstSortDirection)); break;
            case ValuesTabPart: SetMode(KumikoFilterPopupMode.Values, announce: true); break;
            case ConditionsTabPart: SetMode(KumikoFilterPopupMode.Conditions, announce: true); break;
            case SearchPart:
                SetStop(FocusStop.Search, announce: false);
                _focusIndex = -1;
                if (action == KumikoSemanticActions.SetValue) return DrawnSemanticItem.ReplaceText(_search, args.Text);
                break;
            case SelectAllPart: SelectAll(); break;
            case DeselectAllPart: DeselectAll(); break;
            case Operator1Part or Operator2Part:
                var op = _operators[item == Operator1Part ? 0 : 1];
                SetStop(item == Operator1Part ? FocusStop.Operator1 : FocusStop.Operator2, announce: false);
                int step = action == KumikoSemanticActions.Increment ? 1 : action == KumikoSemanticActions.Decrement ? -1 : 0;
                int target = Math.Clamp(op.SelectedIndex + step, 0, Math.Max(0, op.Items.Count - 1));
                if (step != 0 && op.Items.Count > 0) op.SelectedIndex = target;
                break;
            case Value1Part or Value2Part:
                SetStop(item == Value1Part ? FocusStop.Value1 : FocusStop.Value2, announce: false);
                if (action == KumikoSemanticActions.SetValue) return SetConditionValue(item == Value1Part ? 0 : 1, args.Text);
                break;
            case AndPart: SetCombination(FilterCombination.And); break;
            case OrPart: SetCombination(FilterCombination.Or); break;
            case OkPart: ApplyFilter(); break;
            case CancelPart: Cancel(); break;
            case ClearPart: ClearFilter(); break;
            default: return false;
        }
        InvalidateVisual();
        return true;
    }

    private bool TryGetValueItem(int index, in PopupLayout layout, ref DrawnSemanticItem info)
    {
        if (_mode != KumikoFilterPopupMode.Values || index >= _allItems.Count) return false;
        int shown = _visible.BinarySearch(index); // in _allItems order
        if (shown < 0) return false;
        float top = layout.List.Y + shown * CheckboxItemHeight - _scrollOffset;
        float clippedTop = MathF.Max(top, layout.List.Y), bottom = MathF.Min(top + CheckboxItemHeight, layout.List.Bottom);
        info = CheckItem(_allItems[index].DisplayText, _allItems[index].IsChecked,
            bottom > clippedTop ? new KumikoRect(layout.List.X, clippedTop, layout.List.Width, bottom - clippedTop) : KumikoRect.Empty,
            shown + 1, _visible.Count);
        return true;
    }

    private bool PerformValueItem(int index, KumikoSemanticActions action)
    {
        int shown = _visible.BinarySearch(index);
        if (shown < 0) return false;
        SetStop(FocusStop.Search, announce: false);
        MoveFocus(shown);
        if (action != KumikoSemanticActions.Focus) ToggleFocused();
        return true;
    }

    private void DescribeConditionValue(int row, in PopupLayout layout, ref DrawnSemanticItem info)
    {
        var bounds = row == 0 ? layout.Conditions.Value1 : layout.Conditions.Value2;
        if (UsesTextBox)
        {
            info = DrawnSemanticItem.TextBox(Strings.FilterValuePlaceholder, _texts[row], bounds);
        }
        else
        {
            info = new DrawnSemanticItem
            {
                Role = KumikoSemanticRole.TextBox,
                Name = Strings.FilterValuePlaceholder,
                Value = _dates[row].SelectedDate is null ? string.Empty : ValueName(row),
                Bounds = bounds,
                States = KumikoSemanticStates.Focusable | KumikoSemanticStates.Editable,
                Actions = KumikoSemanticActions.Focus | KumikoSemanticActions.SetValue,
            };
        }
        if (_errorRow == row) info.States |= KumikoSemanticStates.Invalid;
    }

    private bool SetConditionValue(int row, string? text)
    {
        if (UsesTextBox) return DrawnSemanticItem.ReplaceText(_texts[row], text);
        DateTime? date = null;
        if (!string.IsNullOrWhiteSpace(text))
        {
            if (!DateTime.TryParse(text, _dataSource.Comparer.Culture, DateTimeStyles.None, out var parsed)) return false;
            date = parsed;
        }
        _dates[row].SelectedDate = date;
        OnValueEdited(row);
        return true;
    }

    private static DrawnSemanticItem CheckItem(string name, bool isChecked, KumikoRect bounds, int position, int count) => new()
    {
        Role = KumikoSemanticRole.CheckBox,
        Name = name,
        Bounds = bounds,
        States = KumikoSemanticStates.Focusable | DrawnSemanticItem.CheckState(isChecked),
        Actions = KumikoSemanticActions.Activate | KumikoSemanticActions.Toggle | KumikoSemanticActions.Focus,
        PositionInSet = position,
        SetSize = count,
    };

    private static DrawnSemanticItem Choice(KumikoSemanticRole role, string name, bool selected, KumikoRect bounds, int position) => new()
    {
        Role = role,
        Name = name,
        Bounds = bounds,
        States = KumikoSemanticStates.Focusable | KumikoSemanticStates.Selectable |
                 (selected ? KumikoSemanticStates.Selected : KumikoSemanticStates.None),
        Actions = KumikoSemanticActions.Activate | KumikoSemanticActions.Select,
        PositionInSet = position,
        SetSize = 2,
    };
}
