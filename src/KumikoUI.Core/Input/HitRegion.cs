using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

/// <summary>
/// Identifies what region of the grid a point falls in.
/// </summary>
public enum HitRegion
{
    /// <summary>No part of the grid (outside all content).</summary>
    None,
    /// <summary>A data cell.</summary>
    Cell,
    /// <summary>A column header cell.</summary>
    HeaderCell,
    /// <summary>The draggable resize grip on a column header edge.</summary>
    HeaderResizeGrip,
    /// <summary>The filter icon in a column header.</summary>
    HeaderFilterIcon,
    /// <summary>The drag handle used to reorder a row.</summary>
    RowDragHandle,
    /// <summary>Empty space below the last row or right of the last column.</summary>
    EmptyArea,
    /// <summary>A group header row.</summary>
    GroupHeaderRow,
    /// <summary>The expand/collapse chevron of a group header row.</summary>
    GroupChevron,
    /// <summary>A column chip in the group panel.</summary>
    GroupPanelChip,
    /// <summary>The remove button on a group panel chip.</summary>
    GroupPanelChipRemove,
    /// <summary>A group summary row.</summary>
    GroupSummaryRow,
    /// <summary>A table summary row.</summary>
    TableSummaryRow,
    /// <summary>The thumb of the vertical scroll bar (a mouse or pen only; a finger pans through the bar).</summary>
    VerticalScrollBarThumb,
    /// <summary>The track of the vertical scroll bar, above or below its thumb (a mouse or pen only).</summary>
    VerticalScrollBarTrack,
    /// <summary>The thumb of the horizontal scroll bar (a mouse or pen only; a finger pans through the bar).</summary>
    HorizontalScrollBarThumb,
    /// <summary>The track of the horizontal scroll bar, left or right of its thumb (a mouse or pen only).</summary>
    HorizontalScrollBarTrack,
    /// <summary>The column menu button in a column header (see <see cref="KumikoInputController.ShowColumnMenuButton"/>).</summary>
    HeaderMenuButton,
    /// <summary>
    /// The load-more row after the last row (#318): loading, "Load more" or a failed load's retry. It is not a row of
    /// the view, so the hit's row index is -1.
    /// </summary>
    LoadMoreRow,
    /// <summary>
    /// An item revealed beside a row swiped open (#329, see <see cref="KumikoInputController.AllowSwiping"/>); the hit's
    /// row index is the swiped row.
    /// </summary>
    SwipeItem,
    /// <summary>
    /// A column's cell in the filter row (#343, see <see cref="KumikoUI.Core.Models.KumikoStyle.ShowFilterRow"/>),
    /// outside its operator and its clear button.
    /// </summary>
    FilterRowCell,
    /// <summary>The operator of a filter row cell, which opens the list of operators.</summary>
    FilterRowOperator,
    /// <summary>The clear button of a filter row cell whose column is filtered.</summary>
    FilterRowClear,
    /// <summary>
    /// The header cell of a column band (#346); the hit's <see cref="KumikoHitTestResult.Band"/> is the band and its
    /// column index the first column of the band's cell.
    /// </summary>
    BandHeader,
    /// <summary>The right edge of a column band's header cell, which resizes the band's columns.</summary>
    BandResizeGrip,
    /// <summary>The filter panel at the bottom of the grid (#374, see <see cref="KumikoUI.Core.Models.KumikoStyle.FilterPanelVisibility"/>), outside its button.</summary>
    FilterPanel,
    /// <summary>The button of the filter panel that clears every filter.</summary>
    FilterPanelClearAll,
    /// <summary>
    /// The new-item row (#348, see <see cref="Models.KumikoSource.NewRowPosition"/>). It is not a row of the view, so the
    /// hit's row index is -1.
    /// </summary>
    NewItemRow,
    /// <summary>
    /// The chevron of a tree grid row that has children (#463): a tap expands or collapses it. The hit's row and column
    /// are those of its cell.
    /// </summary>
    TreeExpander,
    /// <summary>
    /// The header above the row drag handles at the left, when cells are selected
    /// (<see cref="Models.KumikoSelectionModel.Unit"/>): a click selects everything.
    /// </summary>
    SelectAllCorner,
    /// <summary>
    /// The chevron cell of a <see cref="Models.KumikoRowDetailsColumn"/> (#341), on a row that has details. On other rows, and
    /// while details are off, the cell is a <see cref="Cell"/>.
    /// </summary>
    RowDetailsToggle,
    /// <summary>
    /// The details panel below the cells of a row (#341); the hit's row index is that row, and
    /// <see cref="KumikoHitTestResult.DetailsBounds"/> is the panel.
    /// </summary>
    RowDetails,
    /// <summary>The bottom edge of a data row, where a drag resizes it (<see cref="Models.KumikoStyle.AllowRowResize"/>, #403).</summary>
    RowResizeGrip,
    /// <summary>The pager, the bar below the rows while paging is on (#345).</summary>
    Pager,
    /// <summary>
    /// The line beside the left-frozen or right-frozen columns, over the rows (#381). A mouse or pen hovering it shows
    /// the resize cursor while <see cref="KumikoInputController.AllowColumnFreezing"/> is on.
    /// <see cref="KumikoHitTester"/> never reports it: its answer there is the cell below.
    /// </summary>
    FrozenDivider
}
