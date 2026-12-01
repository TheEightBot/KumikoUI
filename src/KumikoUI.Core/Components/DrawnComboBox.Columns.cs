using System.Globalization;
using System.Text;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

// The multi-column drop-down (#377): a header row and one cell per column per item, the texts read once when the items
// are set, and what a screen reader hears for an item.
public sealed partial class DrawnComboBox
{
    /// <summary>The width a column that shares the remaining width (<see cref="DrawnComboBoxColumn.Width"/> of zero or less) counts for in the default <see cref="DropdownMinWidth"/>.</summary>
    private const float SharedColumnMinWidth = 80f;

    private readonly List<DrawnComboBoxColumn> _dropdownColumns = new();

    /// <summary>
    /// The columns of a multi-column drop-down. When it has any, the drop-down draws a header row with their
    /// <see cref="DrawnComboBoxColumn.Header"/>s and one cell per column for each item, and typing in a filterable combo
    /// box (<see cref="IsFilterable"/>) matches every <see cref="DrawnComboBoxColumn.IsSearchable"/> column as well as
    /// the display text. The box itself still shows the selected item's display text. Add the columns before setting the
    /// items: <see cref="SetItemsFromSource"/> reads each item's column texts once (see
    /// <see cref="DrawnComboBoxItem.ColumnTexts"/>). In a grid, set from <see cref="KumikoColumn.EditorDropdownColumns"/>.
    /// </summary>
    public IList<DrawnComboBoxColumn> DropdownColumns => _dropdownColumns;

    /// <summary>
    /// The least width of the open drop-down, which is otherwise as wide as the box. Zero or less (the default) uses the
    /// sum of the <see cref="DropdownColumns"/>' widths, a column that shares the remaining width counting 80. The
    /// drop-down never grows past the viewport (<see cref="DrawnComponent.PopupViewport"/>).
    /// </summary>
    public float DropdownMinWidth { get; set; }

    /// <summary>Background color of the multi-column drop-down's header row.</summary>
    public KumikoColor DropdownHeaderBackgroundColor { get; set; } = new(230, 230, 230);

    /// <summary>Text color of the multi-column drop-down's header row.</summary>
    public KumikoColor DropdownHeaderTextColor { get; set; } = new(30, 30, 30);

    /// <summary>The open drop-down's width before the viewport limits it.</summary>
    private float DropdownWidth
    {
        get
        {
            float min = DropdownMinWidth;
            if (min <= 0 && _dropdownColumns.Count > 0)
            {
                min = 0;
                foreach (var column in _dropdownColumns)
                    min += column.Width > 0 ? column.Width : SharedColumnMinWidth;
            }
            return Math.Max(Bounds.Width, min);
        }
    }

    /// <summary>The width of each column that shares what the fixed-width columns leave of <paramref name="total"/>.</summary>
    private float SharedColumnWidth(float total)
    {
        float fixedWidth = 0;
        int shared = 0;
        foreach (var column in _dropdownColumns)
        {
            if (column.Width > 0) fixedWidth += column.Width;
            else shared++;
        }
        return shared == 0 ? 0 : Math.Max(0, (total - fixedWidth) / shared);
    }

    /// <summary>The header row: each column's header in its cell, a line under it.</summary>
    private void DrawColumnHeader(IDrawingContext ctx, KumikoRect header)
    {
        if (header.Height <= 0) return;
        ctx.FillRect(header, Paints.Get(color: DropdownHeaderBackgroundColor));

        var paint = Paints.Get(color: DropdownHeaderTextColor, font: Font with { IsBold = true });
        float sharedWidth = SharedColumnWidth(header.Width);
        float x = header.X;
        foreach (var column in _dropdownColumns)
        {
            float width = column.Width > 0 ? column.Width : sharedWidth;
            DrawCellText(ctx, column.Header, x, header.Y, width, header.Height, paint);
            x += width;
        }

        ctx.DrawLine(header.X, header.Bottom, header.Right, header.Bottom, Paints.Get(color: BorderColor, strokeWidth: 1));
    }

    /// <summary>One item's row of cells: its text per column (its display text when it has no column texts).</summary>
    private void DrawItemColumns(IDrawingContext ctx, DrawnComboBoxItem item, float left, float y, float sharedWidth,
        KumikoPaint paint)
    {
        var texts = item.Texts;
        float x = left;
        for (int i = 0; i < _dropdownColumns.Count; i++)
        {
            var column = _dropdownColumns[i];
            float width = column.Width > 0 ? column.Width : sharedWidth;
            string text = i < texts.Length ? texts[i] : i == 0 ? item.DisplayText : string.Empty;
            DrawCellText(ctx, text, x, y, width, ItemHeight, paint);
            x += width;
        }
    }

    /// <summary>A cell's text, inset by <see cref="Padding"/>, centered vertically and clipped to the cell.</summary>
    private void DrawCellText(IDrawingContext ctx, string text, float x, float y, float width, float height, KumikoPaint paint)
    {
        if (string.IsNullOrEmpty(text) || width <= Padding * 2) return;
        ctx.DrawTextInRect(text, new KumikoRect(x + Padding, y, width - Padding * 2, height), paint,
            KumikoTextAlignment.Left, KumikoVerticalAlignment.Center, true);
    }

    /// <summary>A source item's text for each of the <see cref="DropdownColumns"/>: its selector, its member path, or the display text.</summary>
    private string[] ReadColumnTexts(object item, string displayText)
    {
        var texts = new string[_dropdownColumns.Count];
        for (int i = 0; i < texts.Length; i++)
        {
            var column = _dropdownColumns[i];
            texts[i] = column.Selector != null
                ? column.Selector(item) ?? string.Empty
                : column.MemberPath != null
                    ? Convert.ToString(GetPropertyValue(item, column.MemberPath), _comparer.Culture) ?? string.Empty
                    : displayText;
        }
        return texts;
    }

    // ── Accessibility ───────────────────────────────────────────

    /// <summary>
    /// Raised with the text a screen reader should hear: the item the keyboard highlighted (each column's text with its
    /// header, see <see cref="KumikoStrings.ComboBoxColumnText"/>), or that a search found nothing. The grid's edit
    /// session passes it on to the host's announcements.
    /// </summary>
    internal event Action<string>? AnnouncementRequested;

    private void Announce(string text)
    {
        if (!string.IsNullOrEmpty(text)) AnnouncementRequested?.Invoke(text);
    }

    /// <summary>What a screen reader hears for <paramref name="item"/>: its display text, or each column's header and text.</summary>
    internal string AccessibleText(DrawnComboBoxItem item)
    {
        var texts = item.Texts;
        if (_dropdownColumns.Count == 0 || texts.Length == 0) return item.DisplayText;

        var builder = new StringBuilder();
        for (int i = 0; i < texts.Length && i < _dropdownColumns.Count; i++)
        {
            if (string.IsNullOrEmpty(texts[i])) continue;
            if (builder.Length > 0) builder.Append(", ");
            string header = _dropdownColumns[i].Header;
            builder.Append(string.IsNullOrEmpty(header)
                ? texts[i]
                : string.Format(CultureInfo.CurrentCulture, _strings.ComboBoxColumnText, header, texts[i]));
        }
        return builder.Length > 0 ? builder.ToString() : item.DisplayText;
    }
}
