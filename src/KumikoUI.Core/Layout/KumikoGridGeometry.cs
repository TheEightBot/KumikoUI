using KumikoUI.Core.Models;

namespace KumikoUI.Core.Layout;

/// <summary>
/// The grid's fixed bands above the rows, computed in one place from the style and the source, so the renderer, the hit
/// tester, the input controller, the scroller and the popups agree on where the header ends and the data area starts.
/// From the top of the viewport: the grouping panel (while grouping, or always: #347), the header bands (#346), the column headers, the
/// filter row (#343, when shown), the top summary rows, the new-item row (#348, when it is at the top), then the data area.
/// The rows themselves are in view order: pinned to the top, frozen, scrolling, frozen at the bottom, pinned to the bottom
/// (#356); the last two kinds stay at the bottom of the data area while the scrolling rows reach below them.
/// After the last row, scrolling with the rows: the load-more row (#318), the new-item row (when it is at the bottom),
/// the bottom summary rows (unless pinned). Fixed at the bottom of the viewport: the pinned bottom summary rows, then the
/// filter panel (#374). Below the viewport, at the bottom of the surface: the pager (#345), which <see cref="PagerLayout"/>
/// takes off <see cref="ScrollState.ViewportHeight"/> before anything is laid out. A value type that reads only counts and style heights: computing it is cheap and allocates nothing.
/// </summary>
/// <remarks>
/// The header and summary edges are measured from the bottom of the grouping panel, the coordinate space the renderer
/// draws in and the hit tester's adjusted y; the <c>Viewport</c> members add the panel. New bands, above or below
/// the rows, go here, never into the callers.
/// </remarks>
internal readonly struct KumikoGridGeometry
{
    /// <summary>Height of the grouping panel above the header; 0 while it is not shown (the grid is not grouped, and <see cref="KumikoStyle.ShowGroupPanel"/> is off or its rows cannot be grouped).</summary>
    public float GroupPanelHeight { get; private init; }

    /// <summary>Top of the column header row, below the header bands; a column without a band above it draws its header from higher up.</summary>
    public float ColumnHeaderTop { get; private init; }

    /// <summary>Bottom of the column header row (<see cref="KumikoStyle.HeaderHeight"/> below its top, or more with <see cref="KumikoStyle.AutoHeaderHeight"/>).</summary>
    public float ColumnHeaderBottom { get; private init; }

    /// <summary>Height of the filter row, directly under the column headers; 0 when it is not shown.</summary>
    public float FilterRowHeight { get; private init; }

    /// <summary>Bottom of the whole header band (the filter row included), where the top summary rows start.</summary>
    public float HeaderBottom { get; private init; }

    /// <summary>Bottom of the top summary rows, where the new-item row starts when it is at the top.</summary>
    public float TopSummaryBottom { get; private init; }

    /// <summary>Bottom of the bands above the rows, where the data area (frozen rows first) starts.</summary>
    public float DataAreaTop { get; private init; }

    /// <summary>Height of the bands between the header and the data area: the top summary rows and the new-item row at the top.</summary>
    public float TopBandsHeight => DataAreaTop - HeaderBottom;

    /// <summary>The header band's bottom in viewport coordinates, grouping panel included.</summary>
    public float ViewportHeaderBottom => GroupPanelHeight + HeaderBottom;

    /// <summary>The data area's top in viewport coordinates, grouping panel included.</summary>
    public float ViewportDataAreaTop => GroupPanelHeight + DataAreaTop;

    /// <summary>Height of the filter panel at the bottom of the viewport (#374); 0 while it is not shown.</summary>
    public static float FilterPanelHeight(KumikoStyle style, KumikoSource? source) => style.FilterPanelVisibility switch
    {
        KumikoFilterPanelVisibility.Always => Math.Max(0f, style.FilterPanelHeight),
        KumikoFilterPanelVisibility.WhenFiltered when source is { IsFiltered: true } => Math.Max(0f, style.FilterPanelHeight),
        _ => 0f,
    };

    /// <summary>Height of the pager at the bottom of the surface (#345): 0 while paging is off or the app shows its own pager.</summary>
    public static float PagerHeight(KumikoStyle style, KumikoSource? source) =>
        source?.PagingOrNull is { IsActive: true, Position: Data.KumikoPagerPosition.Bottom } ? Math.Max(0f, style.PagerHeight) : 0f;

    /// <summary>Height of everything fixed below the rows: the pinned bottom summary rows and, under them, the filter panel.</summary>
    public static float PinnedBottomHeight(KumikoStyle style, KumikoSource? source) =>
        style.GetPinnedBottomSummaryHeight(source?.BottomSummaryCount ?? 0) + FilterPanelHeight(style, source);

    /// <summary>Height of the new-item row (#348) when it is shown at <paramref name="position"/>; 0 otherwise.</summary>
    public static float NewRowHeight(KumikoStyle style, KumikoSource? source, KumikoNewRowPosition position) =>
        source is { IsNewRowShown: true } && source.NewRowPosition == position ? style.RowHeight : 0f;

    /// <summary>How far below the last row's bottom the new-item row starts when it is at the bottom: after the load-more row.</summary>
    public static float NewRowOffset(KumikoStyle style, KumikoSource source) => LoadMoreRowLayout.GetHeight(source, style);

    /// <summary>How far below the last row's bottom the unpinned bottom summary rows start: after the load-more row and the new-item row.</summary>
    public static float BottomSummaryOffset(KumikoStyle style, KumikoSource source) =>
        NewRowOffset(style, source) + NewRowHeight(style, source, KumikoNewRowPosition.Bottom);

    /// <summary>
    /// Height of everything there is to scroll over: every band above, between and below the rows, fixed or not, and the
    /// rows as laid out now. The vertical extent of the renderer and of a scroll before the first frame.
    /// </summary>
    public static float GetContentHeight(KumikoStyle style, KumikoSource source) =>
        Compute(style, source).ViewportDataAreaTop + LoadMoreRowLayout.GetRowsHeight(source, style)
        + BottomSummaryOffset(style, source) + source.BottomSummaryCount * style.SummaryRowHeight
        + FilterPanelHeight(style, source);

    /// <summary>The bands for <paramref name="source"/> drawn with <paramref name="style"/>.</summary>
    /// <param name="style">The band heights.</param>
    /// <param name="source">Grouping, header bands and summary rows; null for a grid with none.</param>
    public static KumikoGridGeometry Compute(KumikoStyle style, KumikoSource? source)
    {
        float filterRow = style.ShowFilterRow ? Math.Max(0f, style.FilterRowHeight) : 0f;
        float columnHeaderTop = source is { BandDepth: > 0 and var bandDepth } ? bandDepth * Math.Max(0f, style.BandHeaderHeight) : 0f;
        float columnHeaderBottom = columnHeaderTop + (source?.GetHeaderRowHeight(style) ?? style.HeaderHeight);
        float headerBottom = columnHeaderBottom + filterRow;
        float topSummaryBottom = headerBottom + (source?.TopSummaryCount ?? 0) * style.SummaryRowHeight;
        return new KumikoGridGeometry
        {
            GroupPanelHeight = source is { IsGroupingActive: true } || (style.ShowGroupPanel && source is { CanGroup: true }) ? style.GroupPanelHeight : 0f,
            ColumnHeaderTop = columnHeaderTop,
            ColumnHeaderBottom = columnHeaderBottom,
            FilterRowHeight = filterRow,
            HeaderBottom = headerBottom,
            TopSummaryBottom = topSummaryBottom,
            DataAreaTop = topSummaryBottom + NewRowHeight(style, source, KumikoNewRowPosition.Top),
        };
    }

    /// <summary>The height of the header band alone (<see cref="HeaderBottom"/>).</summary>
    public static float HeaderHeight(KumikoStyle style, KumikoSource? source) => Compute(style, source).HeaderBottom;
}
