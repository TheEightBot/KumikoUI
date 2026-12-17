using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>
/// Style settings a host control exposes as bindable properties (row and header height, grid lines, row
/// drag, alternate row color). Each is nullable: null means "not set, keep what the style or theme says", a value overrides it.
/// <see cref="Apply"/> writes the set values into a <see cref="KumikoStyle"/>; a host calls it whenever one
/// changes and again after the style or theme is replaced, so the explicit settings win over the theme.
/// </summary>
public sealed class KumikoStyleOptions
{
    /// <summary>Height of each data row (<see cref="KumikoStyle.RowHeight"/>).</summary>
    public float? RowHeight { get; set; }

    /// <summary>Height of the column header row (<see cref="KumikoStyle.HeaderHeight"/>).</summary>
    public float? HeaderHeight { get; set; }

    /// <summary>Whether horizontal grid lines are drawn (<see cref="KumikoStyle.ShowHorizontalGridLines"/>).</summary>
    public bool? ShowHorizontalGridLines { get; set; }

    /// <summary>Whether vertical grid lines are drawn (<see cref="KumikoStyle.ShowVerticalGridLines"/>).</summary>
    public bool? ShowVerticalGridLines { get; set; }

    /// <summary>Whether a row can be dragged from any cell (<see cref="KumikoStyle.AllowRowDragDrop"/>).</summary>
    public bool? AllowRowDragDrop { get; set; }

    /// <summary>Whether the bottom edge of a row resizes it (<see cref="KumikoStyle.AllowRowResize"/>).</summary>
    public bool? AllowRowResize { get; set; }

    /// <summary>Whether each row shows a drag handle (<see cref="KumikoStyle.ShowRowDragHandle"/>).</summary>
    public bool? ShowRowDragHandle { get; set; }

    /// <summary>
    /// Background of alternate rows. A value sets <see cref="KumikoStyle.AlternateRowColor"/> and turns
    /// <see cref="KumikoStyle.AlternateRowBackground"/> on.
    /// </summary>
    public KumikoColor? AlternateRowBackground { get; set; }

    /// <summary>When the vertical scroll bar is drawn (<see cref="KumikoStyle.VerticalScrollBarVisibility"/>).</summary>
    public KumikoScrollBarVisibility? VerticalScrollBarVisibility { get; set; }

    /// <summary>When the horizontal scroll bar is drawn (<see cref="KumikoStyle.HorizontalScrollBarVisibility"/>).</summary>
    public KumikoScrollBarVisibility? HorizontalScrollBarVisibility { get; set; }

    /// <summary>Whether the grid draws an empty view while the view has no rows (<see cref="KumikoStyle.ShowEmptyView"/>).</summary>
    public bool? ShowEmptyView { get; set; }

    /// <summary>Whether the filter row is shown under the column headers (<see cref="KumikoStyle.ShowFilterRow"/>).</summary>
    public bool? ShowFilterRow { get; set; }

    /// <summary>When the filter panel is shown (<see cref="KumikoStyle.FilterPanelVisibility"/>).</summary>
    public KumikoFilterPanelVisibility? FilterPanelVisibility { get; set; }

    /// <summary>Whether the grouping panel is always shown (<see cref="KumikoStyle.ShowGroupPanel"/>).</summary>
    public bool? ShowGroupPanel { get; set; }

    /// <summary>How column header text wraps (<see cref="KumikoStyle.HeaderTextWrap"/>).</summary>
    public KumikoTextWrap? HeaderTextWrap { get; set; }

    /// <summary>Whether the header row grows to fit its wrapped text (<see cref="KumikoStyle.AutoHeaderHeight"/>).</summary>
    public bool? AutoHeaderHeight { get; set; }

    /// <summary>True when at least one setting is set.</summary>
    public bool HasOverrides =>
        RowHeight.HasValue || HeaderHeight.HasValue || ShowHorizontalGridLines.HasValue || ShowVerticalGridLines.HasValue ||
        AllowRowDragDrop.HasValue || AllowRowResize.HasValue || ShowRowDragHandle.HasValue || AlternateRowBackground.HasValue ||
        VerticalScrollBarVisibility.HasValue || HorizontalScrollBarVisibility.HasValue || ShowEmptyView.HasValue ||
        ShowFilterRow.HasValue || FilterPanelVisibility.HasValue || ShowGroupPanel.HasValue ||
        HeaderTextWrap.HasValue || AutoHeaderHeight.HasValue;

    /// <summary>Write every setting that is set into <paramref name="style"/>; unset ones leave it untouched.</summary>
    public void Apply(KumikoStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);

        if (RowHeight is { } rowHeight) style.RowHeight = rowHeight;
        if (HeaderHeight is { } headerHeight) style.HeaderHeight = headerHeight;
        if (ShowHorizontalGridLines is { } horizontal) style.ShowHorizontalGridLines = horizontal;
        if (ShowVerticalGridLines is { } vertical) style.ShowVerticalGridLines = vertical;
        if (AllowRowDragDrop is { } allowDrag) style.AllowRowDragDrop = allowDrag;
        if (AllowRowResize is { } allowResize) style.AllowRowResize = allowResize;
        if (ShowRowDragHandle is { } handle) style.ShowRowDragHandle = handle;
        if (AlternateRowBackground is { } alternate)
        {
            style.AlternateRowColor = alternate;
            style.AlternateRowBackground = true;
        }
        if (VerticalScrollBarVisibility is { } verticalBar) style.VerticalScrollBarVisibility = verticalBar;
        if (HorizontalScrollBarVisibility is { } horizontalBar) style.HorizontalScrollBarVisibility = horizontalBar;
        if (ShowEmptyView is { } showEmpty) style.ShowEmptyView = showEmpty;
        if (ShowFilterRow is { } showFilterRow) style.ShowFilterRow = showFilterRow;
        if (FilterPanelVisibility is { } filterPanel) style.FilterPanelVisibility = filterPanel;
        if (ShowGroupPanel is { } showGroupPanel) style.ShowGroupPanel = showGroupPanel;
        if (HeaderTextWrap is { } headerWrap) style.HeaderTextWrap = headerWrap;
        if (AutoHeaderHeight is { } autoHeader) style.AutoHeaderHeight = autoHeader;
    }
}
