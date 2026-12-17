using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>
/// The filter popup's predefined filters (#409): one check row per <see cref="KumikoColumn.PredefinedFilters"/> entry
/// in a section between the Values | Conditions switch and the page, on both pages. The checks are pending state: OK
/// applies them with the rest, Cancel drops them, Clear unchecks them. The section is absent when the column defines none.
/// </summary>
/// <remarks>
/// A press toggles a row. From the keyboard, Tab reaches the section as one stop; Up and Down move between its rows and
/// Space toggles the current one.
/// </remarks>
public sealed partial class DrawnFilterPopup
{
    private float QuickRowHeight => 24f * _textScale;

    private readonly QuickItem[] _quick = Array.Empty<QuickItem>();
    private int _quickFocus;
    private int _pressQuick = -1;

    private sealed class QuickItem(string name, string text, bool isChecked)
    {
        public string Name { get; } = name;
        public string Text { get; } = text;
        public bool IsChecked { get; set; } = isChecked;
    }

    /// <summary>The labels of the predefined filters the popup shows, in order (empty when the column defines none).</summary>
    public IReadOnlyList<string> PredefinedFilterTexts
    {
        get
        {
            var texts = new string[_quick.Length];
            for (int i = 0; i < texts.Length; i++) texts[i] = _quick[i].Text;
            return texts;
        }
    }

    /// <summary>The names of the predefined filters that are checked, in order.</summary>
    public IReadOnlyList<string> CheckedPredefinedFilters
    {
        get
        {
            var names = new List<string>();
            foreach (var item in _quick)
                if (item.IsChecked) names.Add(item.Name);
            return names;
        }
    }

    /// <summary>Checks or unchecks the predefined filter named <paramref name="name"/> (not applied until OK). Unknown names are ignored.</summary>
    /// <param name="name">The <see cref="KumikoPredefinedFilter.Name"/>.</param>
    /// <param name="isChecked">Whether it is checked.</param>
    public void SetPredefinedFilterChecked(string name, bool isChecked)
    {
        foreach (var item in _quick)
            if (item.Name == name) item.IsChecked = isChecked;
        InvalidateVisual();
    }

    private static QuickItem[] LoadQuickItems(KumikoColumn column)
    {
        if (column.PredefinedFiltersOrNull is not { } defined) return Array.Empty<QuickItem>();
        var names = column.ActiveFilter?.PredefinedFilterNames;
        var items = new List<QuickItem>(defined.Count);
        foreach (var filter in defined)
            items.Add(new QuickItem(filter.Name, filter.Text, names != null && names.Contains(filter.Name)));
        return items.ToArray();
    }

    /// <summary>The height of the section with its separator, or 0 when there is none.</summary>
    private float QuickSectionHeight => _quick.Length == 0 ? 0 : _quick.Length * QuickRowHeight + SeparatorMargin * 2 + 1;

    /// <summary>The checked names, or null when none is checked.</summary>
    private HashSet<string>? CheckedQuickNames()
    {
        HashSet<string>? names = null;
        foreach (var item in _quick)
            if (item.IsChecked) (names ??= new HashSet<string>(StringComparer.Ordinal)).Add(item.Name);
        return names;
    }

    private void UncheckQuick()
    {
        foreach (var item in _quick) item.IsChecked = false;
    }

    private int QuickAt(KumikoRect section, float y)
    {
        if (_quick.Length == 0 || y < section.Y || y >= section.Bottom) return -1;
        int index = (int)((y - section.Y) / QuickRowHeight);
        return index >= 0 && index < _quick.Length ? index : -1;
    }

    private void ToggleQuick(int index)
    {
        var item = _quick[index];
        item.IsChecked = !item.IsChecked;
        Announce(item.Text);
        InvalidateVisual();
    }

    /// <summary>A key on the predefined filters' stop: Up and Down move between the rows, Space toggles. Null when not handled.</summary>
    private bool? HandleQuickKey(KumikoKeyEventArgs e)
    {
        switch (e.Key)
        {
            case KumikoKey.Down:
                _quickFocus = Math.Min(_quick.Length - 1, _quickFocus + 1);
                InvalidateVisual();
                return true;
            case KumikoKey.Up:
                _quickFocus = Math.Max(0, _quickFocus - 1);
                InvalidateVisual();
                return true;
            case KumikoKey.Space:
                ToggleQuick(_quickFocus);
                return true;
            case KumikoKey.Character when e.Character == ' ' && string.IsNullOrEmpty(e.Text):
                ToggleQuick(_quickFocus);
                return true;
            case KumikoKey.Left or KumikoKey.Right:
                return true;
        }
        // Other typing on Values goes back to the search box
        return _mode == KumikoFilterPopupMode.Values ? null : IsPlainKey(e);
    }

    private void DrawQuick(IDrawingContext ctx, in PopupLayout layout)
    {
        var section = layout.Quick;
        var textPaint = Paints.Get(color: TextColor, font: SmallFont, isAntiAlias: true);
        var checkPaint = Paints.Get(color: ButtonTextColor, strokeWidth: 2f, isAntiAlias: true);
        for (int i = 0; i < _quick.Length; i++)
        {
            var item = _quick[i];
            float rowY = section.Y + i * QuickRowHeight;
            var rowRect = new KumikoRect(section.X, rowY, section.Width, QuickRowHeight);
            if (_hoveredItemIndex == -3000 - i)
                ctx.FillRect(rowRect, Paints.Get(color: HoverColor));
            if (IsFocused && _stop == FocusStop.Quick && _quickFocus == i)
                ctx.DrawRect(new KumikoRect(rowRect.X + 0.5f, rowRect.Y + 0.5f, rowRect.Width - 1, rowRect.Height - 1),
                    Paints.Get(color: KeyboardFocusColor, strokeWidth: 1));

            float cbX = section.X + 4;
            float cbY = rowY + (QuickRowHeight - CheckboxSize) / 2;
            var box = new KumikoRect(cbX, cbY, CheckboxSize, CheckboxSize);
            ctx.DrawRect(box, Paints.Get(color: item.IsChecked ? CheckmarkColor : BorderColor, strokeWidth: 1.5f, isAntiAlias: true));
            if (item.IsChecked)
            {
                ctx.FillRect(new KumikoRect(cbX + 2, cbY + 2, CheckboxSize - 4, CheckboxSize - 4), Paints.Get(color: CheckmarkColor));
                IconProvider.DrawIcon(ctx, KumikoIcon.Check, box, checkPaint);
            }
            ctx.DrawTextInRect(item.Text, new KumikoRect(cbX + CheckboxSize + 6, rowY, section.Width - CheckboxSize - 14, QuickRowHeight),
                textPaint, KumikoTextAlignment.Left, KumikoVerticalAlignment.Center);
        }

        float lineY = section.Bottom + SeparatorMargin;
        ctx.DrawLine(section.X, lineY, section.Right, lineY, Paints.Get(color: SeparatorColor, strokeWidth: 1));
    }
}
