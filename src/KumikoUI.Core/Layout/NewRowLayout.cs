using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Layout;

/// <summary>
/// The geometry of the new-item row (#348): a band <see cref="KumikoStyle.RowHeight"/> tall that is not a row of the view
/// (its cells have the row index <see cref="RowIndex"/>). At the top it is one of the fixed bands under the header, after
/// the top summaries (<see cref="GetTopBandsHeight"/>, which everything that needs the top of the rows uses); at the
/// bottom it scrolls after the last row and the load-more row, before the unpinned bottom summaries.
/// </summary>
internal static class NewRowLayout
{
    /// <summary>The row index of the new-item row's cells.</summary>
    public const int RowIndex = -1;

    /// <summary>The band's height at the top, 0 when it is not there.</summary>
    public static float GetTopHeight(KumikoSource source, KumikoStyle style) =>
        source.NewRowPosition == KumikoNewRowPosition.Top && source.IsNewRowShown ? style.RowHeight : 0f;

    /// <summary>The band's height at the bottom, 0 when it is not there.</summary>
    public static float GetBottomHeight(KumikoSource source, KumikoStyle style) =>
        source.NewRowPosition == KumikoNewRowPosition.Bottom && source.IsNewRowShown ? style.RowHeight : 0f;

    /// <summary>The fixed bands between the header and the first row: the top summary rows, then the new-item row.</summary>
    public static float GetTopBandsHeight(KumikoSource source, KumikoStyle style) =>
        source.TopSummaryCount * style.SummaryRowHeight + GetTopHeight(source, style);

    /// <summary>
    /// The band's top edge in viewport coordinates below the group panel, for rows that start at
    /// <paramref name="dataAreaTop"/>. Only meaningful while the row is shown.
    /// </summary>
    public static float GetTop(KumikoSource source, KumikoStyle style, float dataAreaTop, float offsetY) =>
        source.NewRowPosition == KumikoNewRowPosition.Top
            ? dataAreaTop - style.RowHeight
            : LoadMoreRowLayout.GetTop(source, style, dataAreaTop, offsetY) + LoadMoreRowLayout.GetHeight(source, style);

    /// <summary>The viewport rectangle of a cell of the band (group panel included).</summary>
    public static KumikoRect GetCellBounds(KumikoSource source, KumikoStyle style, ScrollState scroll, int columnIndex)
    {
        float groupPanel = source.IsGroupingActive ? style.GroupPanelHeight : 0;
        float top = GetTop(source, style, style.HeaderHeight + GetTopBandsHeight(source, style), scroll.OffsetY);
        float x = KumikoScroller.GetColumnX(source.Columns, style, scroll, columnIndex);
        float width = columnIndex >= 0 && columnIndex < source.Columns.Count ? source.Columns[columnIndex].Width : 0;
        return new KumikoRect(float.IsNaN(x) ? 0 : x, top + groupPanel, width, style.RowHeight);
    }

    /// <summary>Scrolls the least that shows the band, and the cell of <paramref name="columnIndex"/> when it is one.</summary>
    public static void ScrollIntoView(KumikoSource source, KumikoStyle style, ScrollState scroll, int columnIndex)
    {
        KumikoScroller.RefreshContentExtents(scroll, source, style);
        float offsetY = scroll.OffsetY;
        if (source.NewRowPosition == KumikoNewRowPosition.Bottom)
        {
            float frozen = source.RowLayout.GetFrozenHeight(style);
            float top = LoadMoreRowLayout.GetRowsHeight(source, style) + LoadMoreRowLayout.GetHeight(source, style) - frozen;
            float room = KumikoScroller.GetScrollableRowsViewportHeight(scroll, style, source) - scroll.BottomInset;
            if (top + style.RowHeight - offsetY > room) offsetY = top + style.RowHeight - room;
            if (top < offsetY) offsetY = top;
        }
        float offsetX = columnIndex >= 0 && columnIndex < source.Columns.Count
            ? KumikoScroller.GetColumnOffsetX(source.Columns, style, scroll, columnIndex)
            : scroll.OffsetX;
        scroll.ScrollTo(offsetX, offsetY);
    }
}
