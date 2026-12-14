using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>How the column chooser describes its parts to the accessibility tree (#456): its controls, then the listed columns.</summary>
public sealed partial class DrawnColumnChooser : IDrawnSemantics
{
    // The numbers of the panel's parts; a column is EntryPart + its place in the whole list
    private const int ClosePart = 0, SearchPart = 1, ShowAllPart = 2, ResetPart = 3, EntryPart = 1000;

    KumikoSemanticRole IDrawnSemantics.SemanticRole => KumikoSemanticRole.Dialog;

    string? IDrawnSemantics.SemanticName => AccessibleName;

    int IDrawnSemantics.SemanticItemCount
    {
        get
        {
            EnsureEntries();
            return _visible.Count;
        }
    }

    int IDrawnSemantics.FocusedSemanticItem => _stop switch
    {
        Stop.Search => SearchPart,
        Stop.List => _focusIndex >= 0 && _focusIndex < _visible.Count ? EntryPart + _visible[_focusIndex] : -1,
        Stop.ShowAll => ShowAllPart,
        Stop.Reset => ResetPart,
        _ => ClosePart,
    };

    void IDrawnSemantics.GetSemanticItems(List<int> buffer)
    {
        EnsureEntries();
        buffer.Add(ClosePart);
        buffer.Add(SearchPart);
        var list = Layout().List;
        for (int i = 0; i < _visible.Count; i++)
        {
            var bounds = EntryBounds(i);
            if (bounds.Bottom > list.Y && bounds.Y < list.Bottom) buffer.Add(EntryPart + _visible[i]);
        }
        buffer.Add(ResetPart);
        buffer.Add(ShowAllPart);
    }

    bool IDrawnSemantics.TryGetSemanticItem(int item, out DrawnSemanticItem info)
    {
        EnsureEntries();
        var strings = _source.Strings;
        info = default;
        switch (item)
        {
            case ClosePart:
                info = DrawnSemanticItem.Button(strings.ColumnChooserClose, CloseBounds);
                return true;
            case SearchPart:
                info = DrawnSemanticItem.TextBox(strings.ColumnChooserSearchPlaceholder, _search, SearchBounds);
                return true;
            case ShowAllPart:
                info = DrawnSemanticItem.Button(strings.ColumnChooserShowAll, ShowAllBounds, CanShowAll());
                return true;
            case ResetPart:
                info = DrawnSemanticItem.Button(strings.ColumnChooserReset, ResetBounds, CanReset);
                return true;
        }

        int entry = item - EntryPart;
        int shown = entry < 0 ? -1 : _visible.IndexOf(entry);
        if (shown < 0) return false;
        var column = _all[entry];
        var list = Layout().List;
        var bounds = EntryBounds(shown);
        float top = MathF.Max(bounds.Y, list.Y), bottom = MathF.Min(bounds.Bottom, list.Bottom);
        bool canToggle = !column.IsVisible || _source.CanHideColumn(column);
        info = new DrawnSemanticItem
        {
            Role = KumikoSemanticRole.CheckBox,
            Name = _labels[entry],
            Bounds = bottom > top ? new KumikoRect(bounds.X, top, bounds.Width, bottom - top) : KumikoRect.Empty,
            States = (canToggle ? KumikoSemanticStates.Focusable : KumikoSemanticStates.Disabled) |
                     DrawnSemanticItem.CheckState(column.IsVisible),
            Actions = canToggle ? KumikoSemanticActions.Activate | KumikoSemanticActions.Toggle : KumikoSemanticActions.None,
            PositionInSet = shown + 1,
            SetSize = _visible.Count,
        };
        return true;
    }

    bool IDrawnSemantics.PerformSemanticItem(int item, KumikoSemanticActions action, in KumikoSemanticActionArgs args)
    {
        EnsureEntries();
        switch (item)
        {
            case ClosePart:
                CloseRequested?.Invoke(this, EventArgs.Empty);
                return true;
            case SearchPart:
                if (action == KumikoSemanticActions.SetValue) return DrawnSemanticItem.ReplaceText(_search, args.Text);
                KeyboardFocusRequested?.Invoke(this, EventArgs.Empty);
                return true;
            case ShowAllPart:
                ShowAll();
                return true;
            case ResetPart:
                Reset();
                return true;
        }

        int entry = item - EntryPart;
        int shown = entry < 0 ? -1 : _visible.IndexOf(entry);
        if (shown < 0) return false;
        bool visible = _all[entry].IsVisible;
        var column = _all[entry];
        Toggle(shown, fromKeyboard: true);
        return column.IsVisible != visible;
    }
}
