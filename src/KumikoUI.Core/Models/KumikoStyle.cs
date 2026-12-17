using KumikoUI.Core.Rendering;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Models;

/// <summary>
/// Theme / style settings for the grid renderer.
/// </summary>
public sealed partial class KumikoStyle
{
    /// <summary>
    /// A counter incremented whenever a property of this style is set to a different value. The renderer
    /// rebuilds its cached paints only when the style instance or its version changes, so a frame drawn with an
    /// unchanged style allocates no paints. A <see cref="KumikoFont"/> is a value, so replacing a font with an
    /// equal one does not change the version, and a different one does.
    /// </summary>
    public int Version { get; private set; }

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Version++;
    }

    // ── Theme tokens (#447) ───────────────────────────────────────

    /// <summary>
    /// Creates a style whose token-backed members come from <paramref name="tokens"/> (see <see cref="ApplyTokens"/>)
    /// and whose other members have their defaults.
    /// </summary>
    /// <param name="tokens">The suite's theme tokens.</param>
    /// <returns>A new style.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tokens"/> is null.</exception>
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public static KumikoStyle FromTokens(KumikoThemeTokens tokens)
    {
        var style = new KumikoStyle();
        style.ApplyTokens(tokens);
        return style;
    }

    /// <summary>
    /// Sets the members this style takes from the suite's theme tokens: <see cref="BackgroundColor"/>
    /// (<see cref="KumikoThemeTokens.Surface"/>), <see cref="HeaderBackgroundColor"/>
    /// (<see cref="KumikoThemeTokens.SurfaceVariant"/>), <see cref="CellTextColor"/> (<see cref="KumikoThemeTokens.Text"/>),
    /// <see cref="EmptyViewTextColor"/> (<see cref="KumikoThemeTokens.TextSecondary"/>), <see cref="AccentColor"/>,
    /// <see cref="GridLineColor"/> and <see cref="GridLineWidth"/> (<see cref="KumikoThemeTokens.Border"/>,
    /// <see cref="KumikoThemeTokens.BorderWidth"/>), <see cref="PlaceholderRowColor"/>, <see cref="SkeletonColor"/> and
    /// <see cref="SkeletonHighlightColor"/> (from the border color), <see cref="SelectionColor"/>, <see cref="CurrentCellBorderColor"/>
    /// and <see cref="CurrentCellBorderWidth"/> (<see cref="KumikoThemeTokens.Focus"/>,
    /// <see cref="KumikoThemeTokens.FocusWidth"/>), <see cref="LoadMoreErrorTextColor"/>
    /// (<see cref="KumikoThemeTokens.Error"/>), <see cref="CellPadding"/>, <see cref="CellFont"/> and
    /// <see cref="HeaderFont"/> (<see cref="KumikoThemeTokens.HeadingFont"/>). The grid-specific members (alternate
    /// rows, frozen panes, group rows, summaries) are left as they are.
    /// </summary>
    /// <param name="tokens">The suite's theme tokens.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tokens"/> is null.</exception>
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void ApplyTokens(KumikoThemeTokens tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        BackgroundColor = tokens.Surface;
        HeaderBackgroundColor = tokens.SurfaceVariant;
        CellTextColor = tokens.Text;
        EmptyViewTextColor = tokens.TextSecondary;
        FilterRowBackgroundColor = tokens.Surface;
        FilterRowTextColor = tokens.Text;
        FilterRowPlaceholderColor = tokens.TextSecondary;
        FilterPanelBackgroundColor = tokens.SurfaceVariant;
        FilterPanelTextColor = tokens.Text;
        BandHeaderBackgroundColor = tokens.SurfaceVariant;
        AccentColor = tokens.Accent;
        GridLineColor = tokens.Border;
        GridLineWidth = tokens.BorderWidth;
        SelectionColor = tokens.Selection;
        CurrentCellBorderColor = tokens.Focus;
        CurrentCellBorderWidth = tokens.FocusWidth;
        LoadMoreErrorTextColor = tokens.Error;
        PlaceholderRowColor = SkeletonColor = tokens.Border;
        SkeletonHighlightColor = Mix(tokens.Border, tokens.Surface, 1, 2);
        CellPadding = tokens.Padding;
        CellFont = tokens.Font;
        HeaderFont = tokens.HeadingFont;
        BandHeaderFont = tokens.HeadingFont;
    }

    // ── Sizing ───────────────────────────────────────────────────
    /// <summary>Height of the header row in pixels. Default: 40.</summary>
    public float HeaderHeight { get; set => Set(ref field, value); } = 40f;
    /// <summary>Height of each data row in pixels. Default: 36.</summary>
    public float RowHeight { get; set => Set(ref field, value); } = 36f;
    /// <summary>Horizontal padding inside data cells in pixels. Default: 8.</summary>
    public float CellPadding { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Padding;

    // ── Row height (#320) ────────────────────────────────────────
    /// <summary>
    /// How data row heights are determined. <see cref="KumikoRowHeightMode.Fixed"/> (the default) makes every data row
    /// <see cref="RowHeight"/> tall; <see cref="KumikoRowHeightMode.Auto"/> makes a data row as tall as its tallest
    /// wrapped cell (<see cref="KumikoColumn.TextWrap"/>) or measurable cell (<see cref="IMeasurableCellRenderer"/>) plus
    /// <see cref="CellVerticalPadding"/> above and below, within <see cref="MinRowHeight"/> and
    /// <see cref="MaxRowHeight"/>. Group header, group summary, table summary and header rows keep their fixed heights
    /// in both modes. A <see cref="RowHeightResolver"/> can set or adjust any data row's height in either mode.
    /// </summary>
    public KumikoRowHeightMode RowHeightMode { get; set => Set(ref field, value); } = KumikoRowHeightMode.Fixed;

    /// <summary>
    /// <see cref="KumikoRowHeightMode.Auto"/> mode: the shortest a data row is laid out, in pixels. <c>null</c> (the
    /// default) means <see cref="RowHeight"/>, so rows without wrapped content look exactly as in
    /// <see cref="KumikoRowHeightMode.Fixed"/> mode. Values below 1 are treated as 1.
    /// </summary>
    public float? MinRowHeight { get; set => Set(ref field, value); }

    /// <summary>
    /// <see cref="KumikoRowHeightMode.Auto"/> mode: the tallest a data row is laid out, in pixels; wrapped text that
    /// needs more ends with an ellipsis on the last line that fits. <c>null</c> (the default) means no limit. A value
    /// below the minimum height is raised to it.
    /// </summary>
    public float? MaxRowHeight { get; set => Set(ref field, value); }

    /// <summary>
    /// <see cref="KumikoRowHeightMode.Auto"/> mode: the space in pixels above and below the tallest cell content of a
    /// data row. Default: 6.
    /// </summary>
    public float CellVerticalPadding { get; set => Set(ref field, value); } = 6f;

    /// <summary>
    /// Sets or adjusts the height of data rows, in either <see cref="RowHeightMode"/>: return a height in pixels, or
    /// <c>null</c> for the height the mode gives the row. The resolver is called only while a frame is drawn, on the
    /// render thread, once per item and content version (not every frame), so it must be fast, must not change the
    /// source, and should depend only on the item: call <see cref="KumikoSource.InvalidateRowHeight(object)"/> or
    /// <see cref="KumikoSource.InvalidateRowHeights"/> when what it reads changes. A result that is NaN, infinite or
    /// below 1 counts as <c>null</c>; a valid result is not clamped to <see cref="MinRowHeight"/> and
    /// <see cref="MaxRowHeight"/>. Exceptions it throws propagate, as for <see cref="CellStyleResolver"/>.
    /// </summary>
    public KumikoRowHeightResolver? RowHeightResolver { get; set => Set(ref field, value); }

    // ── Colors ───────────────────────────────────────────────────
    /// <summary>Background color of the grid canvas.</summary>
    public KumikoColor BackgroundColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Surface;
    /// <summary>Background color of the header row.</summary>
    public KumikoColor HeaderBackgroundColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.SurfaceVariant;
    /// <summary>Text color for header cells.</summary>
    public KumikoColor HeaderTextColor { get; set => Set(ref field, value); } = KumikoColor.Black;
    /// <summary>Default text color for data cells.</summary>
    public KumikoColor CellTextColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Text;
    /// <summary>Color of horizontal and vertical grid lines.</summary>
    public KumikoColor GridLineColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Border;
    /// <summary>
    /// Color of the outline of a Boolean cell's check box. <c>null</c> (the default) draws it in
    /// <see cref="GridLineColor"/>; set it when the grid lines are too faint to outline an unchecked box.
    /// </summary>
    public KumikoColor? CheckBoxBorderColor { get; set => Set(ref field, value); }
    /// <summary>Fill color of selected row/cell highlights.</summary>
    public KumikoColor SelectionColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Selection;
    /// <summary>
    /// Text color of cells in selected rows, drawn over <see cref="SelectionColor"/>. A text color set by
    /// <see cref="CellStyleResolver"/>, the column's <see cref="KumikoColumn.CellStyle"/> or
    /// <see cref="RowStyleResolver"/> takes precedence, so a cell that sets its own color keeps it when
    /// selected. Custom cell renderers read it through <see cref="Rendering.CellRenderContext.TextPaint"/>.
    /// Default: dark text (30, 30, 30), readable on the light preset's translucent selection; the dark and
    /// high-contrast presets use white.
    /// </summary>
    public KumikoColor SelectionTextColor { get; set => Set(ref field, value); } = new(30, 30, 30);
    /// <summary>Subtle highlight color for the focused/current row.</summary>
    public KumikoColor FocusedRowColor { get; set => Set(ref field, value); } = new(0, 120, 215, 30);
    /// <summary>Background color of alternate (even) rows.</summary>
    public KumikoColor AlternateRowColor { get; set => Set(ref field, value); } = new(245, 245, 245);
    /// <summary>Color of the sort direction indicator arrow in the header.</summary>
    public KumikoColor SortIndicatorColor { get; set => Set(ref field, value); } = new(100, 100, 100);
    /// <summary>Border color of the current (focused) cell.</summary>
    public KumikoColor CurrentCellBorderColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Focus;
    /// <summary>Border width of the current cell indicator in pixels.</summary>
    public float CurrentCellBorderWidth { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.FocusWidth;
    /// <summary>
    /// Color of the outline around the active range when cells are selected (<see cref="KumikoSelectionModel.Unit"/>).
    /// <c>null</c> (the default) draws it in <see cref="CurrentCellBorderColor"/>.
    /// </summary>
    public KumikoColor? SelectionBorderColor { get; set => Set(ref field, value); }
    /// <summary>Width in pixels of the outline around the active range; 0 draws none. Default 1.</summary>
    public float SelectionBorderWidth { get; set => Set(ref field, value); } = 1f;

    /// <summary>General accent color used for interactive elements (checkmarks, etc.).</summary>
    public KumikoColor AccentColor { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Accent;

    // ── Search (#317) ────────────────────────────────────────────
    /// <summary>
    /// Fill drawn behind the part of a cell's text that matches <see cref="KumikoSource.SearchText"/>. Default: a
    /// translucent yellow; the dark and high-contrast presets use their own.
    /// </summary>
    public KumikoColor SearchHighlightColor { get; set => Set(ref field, value); } = new(255, 214, 0, 110);
    /// <summary>
    /// Fill drawn behind the match in the current cell, the one <c>FindNext</c> and <c>FindPrevious</c> moved to.
    /// Default: a translucent orange.
    /// </summary>
    public KumikoColor SearchCurrentHighlightColor { get; set => Set(ref field, value); } = new(255, 140, 0, 170);

    // ── Fonts ────────────────────────────────────────────────────
    /// <summary>Font used for header cell text.</summary>
    public KumikoFont HeaderFont { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.HeadingFont;
    /// <summary>Font used for data cell text.</summary>
    public KumikoFont CellFont { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.Font;

    // ── Header ───────────────────────────────────────────────────
    /// <summary>Border color drawn below the header row.</summary>
    public KumikoColor HeaderBorderColor { get; set => Set(ref field, value); } = new(200, 200, 200);
    /// <summary>Padding inside header cells (overrides CellPadding for headers).</summary>
    public float HeaderPadding { get; set => Set(ref field, value); } = 8f;

    // ── Grid lines ───────────────────────────────────────────────
    /// <summary>Width of grid lines in pixels. Default: 1.</summary>
    public float GridLineWidth { get; set => Set(ref field, value); } = KumikoThemeTokens.Light.BorderWidth;
    /// <summary>Whether to draw horizontal grid lines between rows.</summary>
    public bool ShowHorizontalGridLines { get; set => Set(ref field, value); } = true;
    /// <summary>Whether to draw vertical grid lines between columns.</summary>
    public bool ShowVerticalGridLines { get; set => Set(ref field, value); } = true;

    // ── Alternate rows ───────────────────────────────────────────
    /// <summary>Whether to use alternating row background colors.</summary>
    public bool AlternateRowBackground { get; set => Set(ref field, value); } = true;

    // ── Frozen columns ───────────────────────────────────────────
    /// <summary>Divider line color between frozen and scrollable columns.</summary>
    public KumikoColor FrozenColumnDividerColor { get; set => Set(ref field, value); } = new(180, 180, 180);
    /// <summary>Divider line width between frozen and scrollable columns.</summary>
    public float FrozenColumnDividerWidth { get; set => Set(ref field, value); } = 2f;
    /// <summary>Background color for left-frozen column cells.</summary>
    public KumikoColor FrozenColumnBackgroundColor { get; set => Set(ref field, value); } = new(250, 250, 250);
    /// <summary>
    /// The largest share of the column area (the viewport less the row drag handle) the left-frozen and
    /// right-frozen columns may take together, from 0 to 1. Default: two thirds, so at least a third of the width
    /// is left to the scrolling columns. When the columns are wider than the viewport and the frozen ones take
    /// more than this, columns are unpinned until they fit: the right-frozen columns first, from the one nearest
    /// the scrolling columns outward, then the left-frozen ones from the rightmost. An unpinned column scrolls
    /// with the others at the same place in the on-screen order (at the start of the scrolling columns when it
    /// was left-frozen, at their end when it was right-frozen), and is pinned again as soon as the viewport is
    /// wide enough. Columns keep their <see cref="KumikoColumn.FreezeMode"/>. When every column fits in the
    /// viewport nothing is unpinned, whatever the ratio. 1 unpins only what would otherwise overlap; 0 unpins
    /// every frozen column whenever the grid scrolls horizontally. Values outside 0 to 1 are clamped.
    /// </summary>
    public float MaxFrozenColumnsWidthRatio { get; set => Set(ref field, value); } = 2f / 3f;

    // ── Right-frozen columns ─────────────────────────────────────
    /// <summary>Divider line color between scrollable and right-frozen columns.</summary>
    public KumikoColor RightFrozenColumnDividerColor { get; set => Set(ref field, value); } = new(180, 180, 180);
    /// <summary>Divider line width between scrollable and right-frozen columns.</summary>
    public float RightFrozenColumnDividerWidth { get; set => Set(ref field, value); } = 2f;
    /// <summary>Background color for right-frozen column cells.</summary>
    public KumikoColor RightFrozenColumnBackgroundColor { get; set => Set(ref field, value); } = new(250, 250, 250);

    // ── Frozen rows ──────────────────────────────────────────────
    /// <summary>Divider line color below frozen rows.</summary>
    public KumikoColor FrozenRowDividerColor { get; set => Set(ref field, value); } = new(180, 180, 180);
    /// <summary>Divider line width below frozen rows.</summary>
    public float FrozenRowDividerWidth { get; set => Set(ref field, value); } = 2f;
    /// <summary>Background color for frozen row cells.</summary>
    public KumikoColor FrozenRowBackgroundColor { get; set => Set(ref field, value); } = new(250, 250, 250);

    // ── Pinned rows (#356) ───────────────────────────────────────
    /// <summary>
    /// Background color of rows pinned to the top or bottom (<see cref="KumikoSource.Pin"/>), unless the row is selected,
    /// current, an alternate row or colored by <see cref="RowStyleResolver"/>.
    /// </summary>
    public KumikoColor PinnedRowBackgroundColor { get; set => Set(ref field, value); } = new(250, 250, 250);
    /// <summary>
    /// Color of the line between pinned rows and frozen rows, and above rows pinned to the bottom. The line below all the
    /// rows fixed at the top keeps <see cref="FrozenRowDividerColor"/>.
    /// </summary>
    public KumikoColor PinnedRowDividerColor { get; set => Set(ref field, value); } = new(180, 180, 180);
    /// <summary>Width of the pinned row divider lines.</summary>
    public float PinnedRowDividerWidth { get; set => Set(ref field, value); } = 2f;

    // ── Row details (#341) ───────────────────────────────────────
    /// <summary>Background color of the details panel below a row (<see cref="KumikoSource.RowDetails"/>).</summary>
    public KumikoColor RowDetailsBackgroundColor { get; set => Set(ref field, value); } = new(247, 248, 250);
    /// <summary>Color of the line at the bottom of a details panel.</summary>
    public KumikoColor RowDetailsBorderColor { get; set => Set(ref field, value); } = new(200, 200, 200);
    /// <summary>Color of the bar at the left edge of a details panel that ties it to its row.</summary>
    public KumikoColor RowDetailsIndicatorColor { get; set => Set(ref field, value); } = new(0, 120, 215);

    // ── Filter ───────────────────────────────────────────────
    /// <summary>Color of the filter icon in column headers.</summary>
    public KumikoColor FilterIconColor { get; set => Set(ref field, value); } = new(140, 140, 140);
    /// <summary>Color of the filter icon when a filter is active on that column.</summary>
    public KumikoColor FilterActiveIconColor { get; set => Set(ref field, value); } = new(0, 120, 215);

    // ── Grouping ─────────────────────────────────────────────
    /// <summary>Background color of group header rows.</summary>
    public KumikoColor GroupHeaderBackgroundColor { get; set => Set(ref field, value); } = new(240, 240, 240);
    /// <summary>Text color for group header labels.</summary>
    public KumikoColor GroupHeaderTextColor { get; set => Set(ref field, value); } = new(40, 40, 40);
    /// <summary>Color of the item count text displayed in group headers.</summary>
    public KumikoColor GroupHeaderCountColor { get; set => Set(ref field, value); } = new(120, 120, 120);
    /// <summary>Color of the expand/collapse chevron icon in group headers.</summary>
    public KumikoColor GroupChevronColor { get; set => Set(ref field, value); } = new(80, 80, 80);
    /// <summary>Background color behind the group expand/collapse chevron icon.</summary>
    public KumikoColor GroupChevronBackgroundColor { get; set => Set(ref field, value); } = new(220, 225, 235);
    /// <summary>Font for the main text in group header rows.</summary>
    public KumikoFont GroupHeaderFont { get; set => Set(ref field, value); } = new("Default", 13, bold: true);
    /// <summary>Font for the item count portion of group headers.</summary>
    public KumikoFont GroupCountFont { get; set => Set(ref field, value); } = new("Default", 12);
    /// <summary>Width of each grouping indentation level in pixels.</summary>
    public float GroupIndentWidth { get; set => Set(ref field, value); } = 24f;
    /// <summary>Size of the expand/collapse chevron icon in pixels.</summary>
    public float GroupChevronSize { get; set => Set(ref field, value); } = 14f;
    /// <summary>Height of the group-by panel at the top of the grid.</summary>
    public float GroupPanelHeight { get; set => Set(ref field, value); } = 40f;
    /// <summary>
    /// When true (default), the header of the group the top rows belong to stays pinned at the top of the data area
    /// while its rows scroll beneath it; with nested grouping, each level's header stacks below the one outside it.
    /// The next group's header pushes a pinned header up as it arrives. A pinned header works like the real one:
    /// tapping it (or its chevron) expands or collapses that group, and keyboard navigation keeps the current row
    /// below the pinned headers. Collapsing a pinned group scrolls so its header stays where it was pinned.
    /// When false, group headers scroll away with their rows.
    /// </summary>
    public bool StickyGroupHeaders { get; set => Set(ref field, value); } = true;
    /// <summary>Background color of the group-by panel.</summary>
    public KumikoColor GroupPanelBackgroundColor { get; set => Set(ref field, value); } = new(248, 249, 252);
    /// <summary>Text color used in the group-by panel.</summary>
    public KumikoColor GroupPanelTextColor { get; set => Set(ref field, value); } = new(100, 105, 115);
    /// <summary>Color of the "Grouped by:" label in the group-by panel, and of the separators between its chips.</summary>
    public KumikoColor GroupPanelLabelColor { get; set => Set(ref field, value); } = new(130, 135, 145);
    /// <summary>Font for label text in the group-by panel.</summary>
    public KumikoFont GroupPanelLabelFont { get; set => Set(ref field, value); } = new("Default", 11);
    /// <summary>Background color of group-by chips in the panel.</summary>
    public KumikoColor GroupPanelChipBackgroundColor { get; set => Set(ref field, value); } = new(230, 235, 245);
    /// <summary>Border color of group-by chips in the panel.</summary>
    public KumikoColor GroupPanelChipBorderColor { get; set => Set(ref field, value); } = new(180, 190, 210);
    /// <summary>Accent/indicator color on group-by chips.</summary>
    public KumikoColor GroupPanelChipAccentColor { get; set => Set(ref field, value); } = new(60, 120, 215);
    /// <summary>Text color of group-by chips.</summary>
    public KumikoColor GroupPanelChipTextColor { get; set => Set(ref field, value); } = new(40, 45, 55);
    /// <summary>Color of the remove (×) button on group-by chips.</summary>
    public KumikoColor GroupPanelChipRemoveColor { get; set => Set(ref field, value); } = new(140, 145, 155);
    /// <summary>Background color of an action button whose command cannot execute (<see cref="System.Windows.Input.ICommand.CanExecute"/> is false).</summary>
    public KumikoColor ActionButtonDisabledBackgroundColor { get; set => Set(ref field, value); } = new(222, 226, 230);
    /// <summary>Label color of an action button whose command cannot execute.</summary>
    public KumikoColor ActionButtonDisabledTextColor { get; set => Set(ref field, value); } = new(134, 142, 150);
    /// <summary>Font for group-by chip labels in the panel.</summary>
    public KumikoFont GroupPanelFont { get; set => Set(ref field, value); } = new("Default", 12, bold: true);

    // ── Summaries ────────────────────────────────────────────
    /// <summary>Background color of the table summary row.</summary>
    public KumikoColor SummaryRowBackgroundColor { get; set => Set(ref field, value); } = new(235, 240, 248);
    /// <summary>Text color for table summary values.</summary>
    public KumikoColor SummaryRowTextColor { get; set => Set(ref field, value); } = new(30, 30, 30);
    /// <summary>Font for table summary values.</summary>
    public KumikoFont SummaryRowFont { get; set => Set(ref field, value); } = new("Default", 13, bold: true);
    /// <summary>Text color for table summary labels (e.g., "Sum:", "Avg:").</summary>
    public KumikoColor SummaryRowLabelColor { get; set => Set(ref field, value); } = new(100, 100, 100);
    /// <summary>Font for table summary labels.</summary>
    public KumikoFont SummaryRowLabelFont { get; set => Set(ref field, value); } = new("Default", 12);
    /// <summary>Height of table summary rows in pixels.</summary>
    public float SummaryRowHeight { get; set => Set(ref field, value); } = 36f;
    /// <summary>Border color of the table summary row.</summary>
    public KumikoColor SummaryRowBorderColor { get; set => Set(ref field, value); } = new(200, 200, 200);

    /// <summary>
    /// When true (default), Position=Bottom table summary rows are pinned to the bottom edge of the
    /// viewport (a fixed footer that stays visible while the data scrolls). Taps on the footer do not
    /// reach the rows behind it, and keyboard navigation keeps the current row above it.
    /// When false, they are drawn at the end of the scrolling content (a totals row after the last data row).
    /// </summary>
    public bool PinBottomSummaryRows { get; set => Set(ref field, value); } = true;

    /// <summary>
    /// Height of the pinned bottom summary footer for the given number of bottom summary rows,
    /// or 0 when <see cref="PinBottomSummaryRows"/> is false.
    /// </summary>
    internal float GetPinnedBottomSummaryHeight(int bottomSummaryCount)
        => PinBottomSummaryRows && bottomSummaryCount > 0 ? bottomSummaryCount * SummaryRowHeight : 0f;

    // Group summary rows (after each group)
    /// <summary>Background color of group summary rows displayed after each group.</summary>
    public KumikoColor GroupSummaryRowBackgroundColor { get; set => Set(ref field, value); } = new(242, 245, 250);
    /// <summary>Text color for group summary values.</summary>
    public KumikoColor GroupSummaryRowTextColor { get; set => Set(ref field, value); } = new(50, 50, 50);
    /// <summary>Font for group summary row values.</summary>
    public KumikoFont GroupSummaryRowFont { get; set => Set(ref field, value); } = new("Default", 12, bold: true);

    // Caption summary (inline in group header)
    /// <summary>Text color for caption summaries displayed inline within group headers.</summary>
    public KumikoColor CaptionSummaryTextColor { get; set => Set(ref field, value); } = new(100, 100, 100);
    /// <summary>Font for caption summary text in group headers.</summary>
    public KumikoFont CaptionSummaryFont { get; set => Set(ref field, value); } = new("Default", 11);

    // ── Row drag & drop ──────────────────────────────────────────
    /// <summary>Enable row drag &amp; drop reordering. Default is false.</summary>
    public bool AllowRowDragDrop { get; set => Set(ref field, value); }
    /// <summary>Semi-transparent overlay color applied to the row being dragged.</summary>
    public KumikoColor RowDragOverlayColor { get; set => Set(ref field, value); } = new(255, 255, 255, 200);
    /// <summary>Border color around the row being dragged.</summary>
    public KumikoColor RowDragBorderColor { get; set => Set(ref field, value); } = new(0, 120, 215);
    /// <summary>Color of the horizontal line indicating the drop target position.</summary>
    public KumikoColor RowDropIndicatorColor { get; set => Set(ref field, value); } = new(0, 120, 215);
    /// <summary>Width of the drop indicator line in pixels.</summary>
    public float RowDropIndicatorWidth { get; set => Set(ref field, value); } = 2f;

    // ── Row drag handle ──────────────────────────────────────────
    /// <summary>
    /// Show a drag handle icon on each row. When enabled, row dragging only starts
    /// when the user presses and drags the handle. This works independently of
    /// AllowRowDragDrop (which enables full-row drag from any cell). Rows that cannot be put in another order (a page, a
    /// <see cref="KumikoSource.VirtualSource"/>, a hierarchy) keep the space beside them but show no handle.
    /// </summary>
    public bool ShowRowDragHandle { get; set => Set(ref field, value); }

    /// <summary>Which side of the row the drag handle appears on.</summary>
    public DragHandlePosition RowDragHandlePosition { get; set => Set(ref field, value); } = DragHandlePosition.Left;

    /// <summary>Width of the drag handle column in pixels.</summary>
    public float RowDragHandleWidth { get; set => Set(ref field, value); } = 32f;

    /// <summary>Color of the drag handle icon.</summary>
    public KumikoColor RowDragHandleColor { get; set => Set(ref field, value); } = new(160, 160, 160);

    /// <summary>Background color of the drag handle column.</summary>
    public KumikoColor RowDragHandleBackgroundColor { get; set => Set(ref field, value); } = new(248, 248, 248);

    /// <summary>Background color of the drag handle header area.</summary>
    public KumikoColor RowDragHandleHeaderBackgroundColor { get; set => Set(ref field, value); } = new(235, 235, 235);

    // ── Interaction ──────────────────────────────────────────────
    /// <summary>
    /// Width in pixels of a column's resize grip for a mouse or a pen: the band centered on the column's right header
    /// edge where a press starts a resize and the resize cursor shows. Each half reaches at most a quarter of the
    /// column on that side of the edge (at least 3 px), so the middle of a narrow header still sorts. Default: 12.
    /// </summary>
    public float ColumnResizeGripWidth { get; set => Set(ref field, value); } = 12f;

    /// <summary>
    /// Width in pixels of a column's resize grip for a finger (see <see cref="ColumnResizeGripWidth"/>), wider so a
    /// touch can find the edge. Each half reaches at most a fifth of the column on that side of the edge (at least
    /// 8 px), so a narrow header keeps a middle to press and drag for a reorder. Default: 24.
    /// </summary>
    public float TouchColumnResizeGripWidth { get; set => Set(ref field, value); } = 24f;

    /// <summary>
    /// Whether the user can resize a data row by dragging its bottom edge, and fit it to its content with a double-click
    /// there. The heights are kept by item (<see cref="KumikoSource.SetRowHeight"/>). Default: false.
    /// </summary>
    public bool AllowRowResize { get; set => Set(ref field, value); }

    /// <summary>
    /// Height in pixels of a row's resize grip for a mouse or a pen: the band centered on the row's bottom edge, along the
    /// whole row. Each half takes at most a third of the row. Default: 8.
    /// </summary>
    public float RowResizeGripHeight { get; set => Set(ref field, value); } = 8f;

    /// <summary>
    /// Height in pixels of a row's resize grip for a finger. It is only in the drag handle column
    /// (<see cref="ShowRowDragHandle"/>), because a finger that moves on a cell scrolls. Default: 20.
    /// </summary>
    public float TouchRowResizeGripHeight { get; set => Set(ref field, value); } = 20f;

    /// <summary>
    /// Color laid over what the mouse or pen hovers when a click acts on it: a sortable column header, a filter
    /// icon, a grouping panel chip or its remove button, a group header's chevron, a Boolean cell's check box and an
    /// enabled action button. Translucent, so it darkens (or, in the Dark theme, lightens) whatever is under it.
    /// A transparent color turns hover feedback off. Default: black at 6% opacity.
    /// </summary>
    public KumikoColor HoverOverlayColor { get; set => Set(ref field, value); } = new(0, 0, 0, 16);

    /// <summary>
    /// Color laid over the same targets as <see cref="HoverOverlayColor"/> while a press on them is held, with any
    /// pointer (a finger too), as long as the pointer stays on the target. A transparent color turns pressed feedback
    /// off. Default: black at 12% opacity.
    /// </summary>
    public KumikoColor PressedOverlayColor { get; set => Set(ref field, value); } = new(0, 0, 0, 31);

    /// <summary>
    /// Whether the grid plays its short transitions: a group's rows sliding open or shut, a dragged column header
    /// lifting and settling into its slot, and the current row's highlight fading in. False shows every change at once.
    /// The built-in hosts also skip them when the platform asks for reduced motion
    /// (<see cref="Input.KumikoInputController.AnimationsEnabled"/>). Default: true.
    /// </summary>
    public bool EnableAnimations { get; set => Set(ref field, value); } = true;

    // ── Scroll bars ──────────────────────────────────────────────
    /// <summary>
    /// When the vertical scroll bar is drawn, at the right edge of the scrolling rows (below the header, the top
    /// summaries and the frozen rows, above a pinned summary footer). Default: <see cref="KumikoScrollBarVisibility.Auto"/>,
    /// an overlay shown while the grid scrolls or a mouse rests over it.
    /// </summary>
    public KumikoScrollBarVisibility VerticalScrollBarVisibility { get; set => Set(ref field, value); }

    /// <summary>
    /// When the horizontal scroll bar is drawn, at the bottom of the rows (above a pinned summary footer), across the
    /// scrolling columns between the left- and right-frozen panes. Default: <see cref="KumikoScrollBarVisibility.Auto"/>.
    /// </summary>
    public KumikoScrollBarVisibility HorizontalScrollBarVisibility { get; set => Set(ref field, value); }

    /// <summary>
    /// Thickness in pixels of a scroll bar's thumb at rest and while a finger scrolls. Default: 4.
    /// </summary>
    public float ScrollBarThickness { get; set => Set(ref field, value); } = 4f;

    /// <summary>
    /// Thickness in pixels of a scroll bar while a mouse or pen hovers or drags it: its track is drawn this thick, and
    /// this is the width of the edge band a mouse or pen can press (a finger pans through it). Default: 10.
    /// </summary>
    public float ScrollBarExpandedThickness { get; set => Set(ref field, value); } = 10f;

    /// <summary>
    /// The shortest a scroll bar's thumb gets, in pixels, however long the content (never longer than the track).
    /// Default: 32.
    /// </summary>
    public float ScrollBarMinThumbLength { get; set => Set(ref field, value); } = 32f;

    /// <summary>
    /// Color of a scroll bar's thumb; a fading bar scales its alpha. Default: black at 43% opacity (the Dark theme
    /// uses white).
    /// </summary>
    public KumikoColor ScrollBarThumbColor { get; set => Set(ref field, value); } = new(0, 0, 0, 110);

    /// <summary>
    /// Color of a scroll bar's track, drawn only while a mouse or pen hovers or drags the bar. Default: black at 8%
    /// opacity (the Dark theme uses white).
    /// </summary>
    public KumikoColor ScrollBarTrackColor { get; set => Set(ref field, value); } = new(0, 0, 0, 20);

    // ── Tooltips (#344) ──────────────────────────────────────────
    /// <summary>Background color of a tooltip. Default: dark gray (the themes pick colors that contrast with their text).</summary>
    public KumikoColor TooltipBackgroundColor { get; set => Set(ref field, value); } = new(50, 50, 50);

    /// <summary>Text color of a tooltip. Default: white.</summary>
    public KumikoColor TooltipTextColor { get; set => Set(ref field, value); } = KumikoColor.White;

    /// <summary>Font of a tooltip. Default: the default family at 12 px.</summary>
    public KumikoFont TooltipFont { get; set => Set(ref field, value); } = new("Default", 12);

    /// <summary>
    /// The widest a tooltip gets, in pixels; longer text wraps onto more lines. A tooltip is also never wider than the
    /// grid. Default: 320.
    /// </summary>
    public float TooltipMaxWidth { get; set => Set(ref field, value); } = 320f;

    // ── Value flash (#399) ───────────────────────────────────────
    /// <summary>
    /// Color a cell flashes with when its value changes (<see cref="KumikoValueFlashMode.Changed"/>, and
    /// <see cref="KumikoValueFlashMode.UpDown"/> for values that are not numbers). Its alpha is the flash's strength at
    /// the start; it fades to nothing. Default: a translucent blue.
    /// </summary>
    public KumikoColor ValueFlashColor { get; set => Set(ref field, value); } = new(0, 120, 215, 90);

    /// <summary>Color a number's cell flashes with when it rose (<see cref="KumikoValueFlashMode.UpDown"/>). Default: a translucent green.</summary>
    public KumikoColor ValueFlashUpColor { get; set => Set(ref field, value); } = new(46, 160, 67, 100);

    /// <summary>Color a number's cell flashes with when it fell (<see cref="KumikoValueFlashMode.UpDown"/>). Default: a translucent red.</summary>
    public KumikoColor ValueFlashDownColor { get; set => Set(ref field, value); } = new(214, 50, 50, 100);

    /// <summary>How long a value flash takes to fade out. Zero or less shows no flash. Default: 600 ms.</summary>
    public TimeSpan ValueFlashDuration { get; set => Set(ref field, value); } = TimeSpan.FromMilliseconds(600);

    // ── Conditional formatting (#369) ────────────────────────────
    /// <summary>
    /// Turns the colors of conditional formatting scales and data bars off (<see cref="KumikoColorScaleRule"/>,
    /// <see cref="KumikoDataBarRule"/>), so a high-contrast theme keeps the text readable on its own background. Value
    /// rules and icon sets still apply. Default: false; true in the high-contrast theme.
    /// </summary>
    public bool DisableConditionalColors { get; set => Set(ref field, value); }

    // ── Icons ────────────────────────────────────────────────────
    /// <summary>
    /// Draws every built-in glyph of the grid (group chevrons, sort arrows, filter buttons, grouping chip buttons,
    /// drag grips, check marks) and of the editors and filter popup it opens. Glyph colors still come from the
    /// style's color properties. Default: <see cref="KumikoIconProvider.Default"/>, the built-in vector set; use a
    /// <see cref="KumikoFontIconProvider"/> for an icon font, or your own <see cref="IKumikoIconProvider"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when set to <c>null</c>.</exception>
    public IKumikoIconProvider IconProvider
    {
        get;
        set => Set(ref field, value ?? throw new ArgumentNullException(nameof(value)));
    } = KumikoIconProvider.Default;

    // ── Conditional style resolvers ──────────────────────────────
    /// <summary>
    /// Callback invoked for each visible cell to dynamically resolve a KumikoCellStyle
    /// based on the row data item and column. Return null if no override is needed.
    /// Dynamic styles take precedence over per-column KumikoCellStyle.
    /// </summary>
    public Func<object, KumikoColumn, KumikoCellStyle?>? CellStyleResolver { get; set => Set(ref field, value); }

    /// <summary>
    /// Callback invoked for each visible row to dynamically resolve a KumikoRowStyle
    /// based on the row data item. Return null if no override is needed.
    /// </summary>
    public Func<object, KumikoRowStyle?>? RowStyleResolver { get; set => Set(ref field, value); }
}
