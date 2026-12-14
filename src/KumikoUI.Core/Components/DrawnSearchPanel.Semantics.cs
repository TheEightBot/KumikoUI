using KumikoUI.Core.Accessibility;

namespace KumikoUI.Core.Components;

/// <summary>How the search panel describes its parts to the accessibility tree (#456).</summary>
internal sealed partial class DrawnSearchPanel : IDrawnSemantics
{
    private const int BoxPart = 0, PreviousPart = 1, NextPart = 2, ClosePart = 3, PartCount = 4;

    KumikoSemanticRole IDrawnSemantics.SemanticRole => KumikoSemanticRole.Dialog;

    string? IDrawnSemantics.SemanticName => _source.Strings.SearchPlaceholder;

    int IDrawnSemantics.SemanticItemCount => 0;

    // Open but not focused, the panel leaves the focus to the grid
    int IDrawnSemantics.FocusedSemanticItem => IsFocused ? BoxPart : -1;

    void IDrawnSemantics.GetSemanticItems(List<int> buffer)
    {
        for (int i = 0; i < PartCount; i++) buffer.Add(i);
    }

    bool IDrawnSemantics.TryGetSemanticItem(int item, out DrawnSemanticItem info)
    {
        var layout = Layout();
        var strings = _source.Strings;
        switch (item)
        {
            case BoxPart:
                info = DrawnSemanticItem.TextBox(strings.SearchPlaceholder, _box, layout.Box);
                return true;
            case PreviousPart:
                info = DrawnSemanticItem.Button(strings.AccessibleSearchPrevious, layout.Previous);
                return true;
            case NextPart:
                info = DrawnSemanticItem.Button(strings.AccessibleSearchNext, layout.Next);
                return true;
            case ClosePart:
                info = DrawnSemanticItem.Button(strings.ColumnChooserClose, layout.Close);
                return true;
            default:
                info = default;
                return false;
        }
    }

    bool IDrawnSemantics.PerformSemanticItem(int item, KumikoSemanticActions action, in KumikoSemanticActionArgs args)
    {
        switch (item)
        {
            case BoxPart when action == KumikoSemanticActions.SetValue:
                return DrawnSemanticItem.ReplaceText(_box, args.Text);
            case BoxPart:
                KeyboardFocusRequested?.Invoke(this, EventArgs.Empty);
                return true;
            case PreviousPart:
                PreviousRequested?.Invoke(this, EventArgs.Empty);
                return true;
            case NextPart:
                NextRequested?.Invoke(this, EventArgs.Empty);
                return true;
            case ClosePart:
                CloseRequested?.Invoke(this, EventArgs.Empty);
                return true;
            default:
                return false;
        }
    }
}
