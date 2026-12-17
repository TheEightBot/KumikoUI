using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Layout;

/// <summary>
/// The geometry of the new-item row (#348): a band <see cref="KumikoStyle.RowHeight"/> tall that is not a row of the view
/// (its cells have the row index <see cref="RowIndex"/>). Its place among the other bands, at the top and at the bottom,
/// is defined in <see cref="KumikoGridGeometry"/>.
/// </summary>
internal static class NewRowLayout
{
    /// <summary>The row index of the new-item row's cells.</summary>
    public const int RowIndex = -1;

    /// <summary>
    /// The band's top edge in viewport coordinates below the group panel, for rows that start at
    /// <paramref name="dataAreaTop"/>. Only meaningful while the row is shown.
    /// </summary>
    public static float GetTop(KumikoSource source, KumikoStyle style, float dataAreaTop, float offsetY) =>
        source.NewRowPosition == KumikoNewRowPosition.Top
            ? dataAreaTop - style.RowHeight
            : LoadMoreRowLayout.GetTop(source, style, dataAreaTop, offsetY) + KumikoGridGeometry.NewRowOffset(style, source);

    /// <summary>The viewport rectangle of a cell of the band (group panel included).</summary>
    public static KumikoRect GetCellBounds(KumikoSource source, KumikoStyle style, ScrollState scroll, int columnIndex)
    {
        var bands = KumikoGridGeometry.Compute(style, source);
        float top = GetTop(source, style, bands.DataAreaTop, scroll.OffsetY);
        float x = KumikoScroller.GetColumnX(source.Columns, style, scroll, columnIndex);
        float width = columnIndex >= 0 && columnIndex < source.Columns.Count ? source.Columns[columnIndex].Width : 0;
        return new KumikoRect(float.IsNaN(x) ? 0 : x, top + bands.GroupPanelHeight, width, style.RowHeight);
    }

    /// <summary>Scrolls the least that shows the band, and the cell of <paramref name="columnIndex"/> when it is one.</summary>
    public static void ScrollIntoView(KumikoSource source, KumikoStyle style, ScrollState scroll, int columnIndex)
    {
        KumikoScroller.RefreshContentExtents(scroll, source, style);
        float offsetY = scroll.OffsetY;
        if (source.NewRowPosition == KumikoNewRowPosition.Bottom)
        {
            float frozen = source.RowLayout.GetFrozenHeight(style);
            float top = LoadMoreRowLayout.GetRowsHeight(source, style) + KumikoGridGeometry.NewRowOffset(style, source) - frozen;
            float room = KumikoScroller.GetScrollableRowsViewportHeight(scroll, style, source)
                + source.RowLayout.GetFixedBottomHeight(style) - scroll.BottomInset; // the row follows the rows fixed at the bottom (#356)
            if (top + style.RowHeight - offsetY > room) offsetY = top + style.RowHeight - room;
            if (top < offsetY) offsetY = top;
        }
        float offsetX = columnIndex >= 0 && columnIndex < source.Columns.Count
            ? KumikoScroller.GetColumnOffsetX(source.Columns, style, scroll, columnIndex)
            : scroll.OffsetX;
        scroll.ScrollTo(offsetX, offsetY);
    }
}
