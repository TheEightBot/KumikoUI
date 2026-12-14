using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>How the open drop-down describes its items to the accessibility tree (#456), by their place in <see cref="Items"/>.</summary>
public sealed partial class DrawnComboBox : IDrawnSemantics
{
    KumikoSemanticRole IDrawnSemantics.SemanticRole => KumikoSemanticRole.ComboBox;

    string? IDrawnSemantics.SemanticName => null;

    int IDrawnSemantics.FocusedSemanticItem =>
        _isDropdownOpen && _highlightedIndex >= 0 && _highlightedIndex < GetVisibleItems().Count
            ? _items.IndexOf(GetVisibleItems()[_highlightedIndex])
            : -1;

    int IDrawnSemantics.SemanticItemCount => _isDropdownOpen ? GetVisibleItems().Count : 0;

    void IDrawnSemantics.GetSemanticItems(List<int> buffer)
    {
        if (!_isDropdownOpen || ItemHeight <= 0) return;
        var visible = GetVisibleItems();
        int first = Math.Max(0, (int)(DropdownScrollOffset / ItemHeight));
        int last = Math.Min(visible.Count - 1, (int)((DropdownScrollOffset + ListHeight - 0.5f) / ItemHeight));
        for (int i = first; i <= last; i++)
            if (_items.IndexOf(visible[i]) is var index and >= 0) buffer.Add(index);
    }

    bool IDrawnSemantics.TryGetSemanticItem(int item, out DrawnSemanticItem info)
    {
        info = default;
        int shown = _isDropdownOpen ? FilteredIndexOf(item) : -1;
        if (shown < 0) return false;
        var list = ListBounds(GetDropdownBounds());
        info = new DrawnSemanticItem
        {
            Role = KumikoSemanticRole.ListItem,
            Name = AccessibleText(_items[item]),
            Bounds = Clip(new KumikoRect(list.X, list.Y + shown * ItemHeight - DropdownScrollOffset, list.Width, ItemHeight), list),
            States = KumikoSemanticStates.Selectable |
                     (ReferenceEquals(_items[item], SelectedItem) ? KumikoSemanticStates.Selected : KumikoSemanticStates.None),
            Actions = KumikoSemanticActions.Activate | KumikoSemanticActions.Select | KumikoSemanticActions.Focus,
            PositionInSet = shown + 1,
            SetSize = GetVisibleItems().Count,
        };
        return true;
    }

    bool IDrawnSemantics.PerformSemanticItem(int item, KumikoSemanticActions action, in KumikoSemanticActionArgs args)
    {
        int shown = _isDropdownOpen ? FilteredIndexOf(item) : -1;
        if (shown < 0) return false;
        _highlightedIndex = shown;
        SelectItemFromFiltered(shown);
        EnsureHighlightVisible();
        InvalidateVisual();
        if (action != KumikoSemanticActions.Activate) return true;

        // A tap on an item picks it and ends the edit
        CloseDropdown();
        RaiseEditCompleted();
        return true;
    }

    /// <summary>The part of <paramref name="rect"/> inside <paramref name="area"/>; empty when there is none.</summary>
    private static KumikoRect Clip(KumikoRect rect, KumikoRect area)
    {
        float top = MathF.Max(rect.Y, area.Y), bottom = MathF.Min(rect.Bottom, area.Bottom);
        return bottom > top ? new KumikoRect(rect.X, top, rect.Width, bottom - top) : KumikoRect.Empty;
    }
}
