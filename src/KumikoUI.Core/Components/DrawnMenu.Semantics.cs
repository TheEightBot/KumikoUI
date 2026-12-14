using KumikoUI.Core.Accessibility;

namespace KumikoUI.Core.Components;

/// <summary>How the menu describes itself to the accessibility tree (#456): one item per command, by index.</summary>
public sealed partial class DrawnMenu : IDrawnSemantics
{
    /// <summary>The menu's accessible name, set by whoever opens it.</summary>
    internal string? AccessibleName { get; set; }

    KumikoSemanticRole IDrawnSemantics.SemanticRole => KumikoSemanticRole.Menu;

    string? IDrawnSemantics.SemanticName => AccessibleName;

    int IDrawnSemantics.FocusedSemanticItem => _highlightedIndex;

    int IDrawnSemantics.SemanticItemCount => CountItems(_items.Count);

    void IDrawnSemantics.GetSemanticItems(List<int> buffer)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i].IsSeparator) continue;
            var bounds = ItemBounds(i);
            if (bounds.Bottom > Bounds.Y && bounds.Y < Bounds.Bottom) buffer.Add(i);
        }
    }

    bool IDrawnSemantics.TryGetSemanticItem(int item, out DrawnSemanticItem info)
    {
        info = default;
        if (item < 0 || item >= _items.Count || _items[item].IsSeparator) return false;
        var command = _items[item];
        info = new DrawnSemanticItem
        {
            Role = KumikoSemanticRole.MenuItem,
            Name = command.Text,
            Bounds = ItemBounds(item),
            States = command.IsSelectable ? KumikoSemanticStates.Focusable : KumikoSemanticStates.Disabled,
            Actions = command.IsSelectable
                ? KumikoSemanticActions.Activate | KumikoSemanticActions.Focus
                : KumikoSemanticActions.None,
            PositionInSet = CountItems(item + 1),
            SetSize = CountItems(_items.Count),
        };
        if (command.IsChecked is { } isChecked) info.States |= DrawnSemanticItem.CheckState(isChecked);
        return true;
    }

    bool IDrawnSemantics.PerformSemanticItem(int item, KumikoSemanticActions action, in KumikoSemanticActionArgs args)
    {
        if (item < 0 || item >= _items.Count || !_items[item].IsSelectable) return false;
        if (action == KumikoSemanticActions.Focus) MoveHighlightTo(item, fromKeyboard: false);
        else if (action == KumikoSemanticActions.Activate) InvokeItem(item);
        else return false;
        return true;
    }

    private int CountItems(int end)
    {
        int count = 0;
        for (int i = 0; i < end; i++)
            if (!_items[i].IsSeparator) count++;
        return count;
    }
}
