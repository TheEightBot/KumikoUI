using KumikoUI.Core.Models;

namespace KumikoUI.Core.Layout;

/// <summary>
/// The grid's fixed bands above the rows, computed in one place from the style and the source, so the renderer, the hit
/// tester, the input controller, the scroller and the popups agree on where the header ends and the data area starts.
/// From the top of the viewport: the grouping panel (while grouping, or always: #347), the header bands (#346), the column headers, the
/// filter row (#343, when shown), the top summary rows, then the data area. A value type that reads only counts and style heights: computing it is cheap and allocates nothing.
/// </summary>
/// <remarks>
/// The header and summary edges are measured from the bottom of the grouping panel, the coordinate space the renderer
/// draws in and the hit tester's adjusted y; the <c>Viewport</c> members add the panel. New header bands go here, never
/// into the callers.
/// </remarks>
internal readonly struct KumikoGridGeometry
{
    /// <summary>Height of the grouping panel above the header; 0 while it is not shown (the grid is not grouped, and <see cref="KumikoStyle.ShowGroupPanel"/> is off).</summary>
    public float GroupPanelHeight { get; private init; }

    /// <summary>Top of the column header row, below the header bands; a column without a band above it draws its header from higher up.</summary>
    public float ColumnHeaderTop { get; private init; }

    /// <summary>Bottom of the column header row (<see cref="KumikoStyle.HeaderHeight"/> below its top, or more with <see cref="KumikoStyle.AutoHeaderHeight"/>).</summary>
    public float ColumnHeaderBottom { get; private init; }

    /// <summary>Height of the filter row, directly under the column headers; 0 when it is not shown.</summary>
    public float FilterRowHeight { get; private init; }

    /// <summary>Bottom of the whole header band (the filter row included), where the top summary rows start.</summary>
    public float HeaderBottom { get; private init; }

    /// <summary>Bottom of the top summary rows, where the data area (frozen rows first) starts.</summary>
    public float DataAreaTop { get; private init; }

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

    /// <summary>Height of everything fixed below the rows: the pinned bottom summary rows and, under them, the filter panel.</summary>
    public static float PinnedBottomHeight(KumikoStyle style, KumikoSource? source) =>
        style.GetPinnedBottomSummaryHeight(source?.BottomSummaryCount ?? 0) + FilterPanelHeight(style, source);

    /// <summary>The bands for <paramref name="source"/> drawn with <paramref name="style"/>.</summary>
    /// <param name="style">The band heights.</param>
    /// <param name="source">Grouping, header bands and summary rows; null for a grid with none.</param>
    public static KumikoGridGeometry Compute(KumikoStyle style, KumikoSource? source)
    {
        float filterRow = style.ShowFilterRow ? Math.Max(0f, style.FilterRowHeight) : 0f;
        float columnHeaderTop = source is { BandDepth: > 0 and var bandDepth } ? bandDepth * Math.Max(0f, style.BandHeaderHeight) : 0f;
        float columnHeaderBottom = columnHeaderTop + (source?.GetHeaderRowHeight(style) ?? style.HeaderHeight);
        float headerBottom = columnHeaderBottom + filterRow;
        return new KumikoGridGeometry
        {
            GroupPanelHeight = source is { IsGroupingActive: true } || (style.ShowGroupPanel && source != null) ? style.GroupPanelHeight : 0f,
            ColumnHeaderTop = columnHeaderTop,
            ColumnHeaderBottom = columnHeaderBottom,
            FilterRowHeight = filterRow,
            HeaderBottom = headerBottom,
            DataAreaTop = headerBottom + (source?.TopSummaryCount ?? 0) * style.SummaryRowHeight,
        };
    }

    /// <summary>The height of the header band alone (<see cref="HeaderBottom"/>).</summary>
    public static float HeaderHeight(KumikoStyle style, KumikoSource? source) => Compute(style, source).HeaderBottom;
}
