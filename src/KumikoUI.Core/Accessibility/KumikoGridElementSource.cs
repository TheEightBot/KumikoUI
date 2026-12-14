using System.Diagnostics.CodeAnalysis;
using KumikoUI.Core.Components;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Accessibility;

/// <summary>
/// The datagrid as the elements of a <see cref="KumikoSemanticTree"/>: the header row, the rows and their cells, group headers,
/// summary rows, the group panel, the filter row, the new-item row, the filter panel, the pager, the open editor and open
/// popups.
/// </summary>
/// <remarks>
/// <para>
/// A row is identified by its item, a cell by its item and column, so an element keeps its
/// <see cref="KumikoSemanticId"/> when the grid is sorted, filtered, grouped or scrolled.
/// </para>
/// <para>
/// Rows are numbered from the header row (0), through the top summary rows and the grid's rows, to the bottom summary rows.
/// Columns are numbered in on-screen order; hidden columns are not counted. The bands that are no rows of the table (the
/// filter row, the new-item row, the panels) have no row number.
/// </para>
/// <para>
/// Over a <see cref="KumikoSource.VirtualSource"/> every row is counted, but reading elements loads no rows: one that is not
/// loaded reads as <see cref="KumikoStrings.RowLoading"/>.
/// </para>
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed partial class KumikoGridElementSource : IKumikoElementSource
{
    // A popup itself is this index; its items are the numbers the component gives them
    private const int PopupIndex = -1;
    private static readonly object s_loadMoreKey = new();

    private readonly KumikoGridEngine _grid;
    private readonly List<PinnedGroupHeader> _pinned = [];
    private readonly List<int> _items = [];
    private readonly List<int> _selected = [];
    private IKumikoSemanticSink? _sink;
    private string? _name;
    private string? _description;

    /// <summary>Creates the source for a grid.</summary>
    /// <param name="grid">The grid's engine.</param>
    /// <exception cref="ArgumentNullException"><paramref name="grid"/> is null.</exception>
    public KumikoGridElementSource(KumikoGridEngine grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        _grid = grid;
    }

    /// <summary>The grid's name, or null (the default) for <see cref="KumikoStrings.AccessibleGridName"/>.</summary>
    public string? Name
    {
        get => _name;
        set
        {
            if (_name == value) return;
            _name = value;
            Raise(KumikoSemanticsChangeKind.Name, Root);
        }
    }

    /// <summary>The grid's description, or null (the default) for its size and current cell.</summary>
    public string? Description
    {
        get => _description;
        set
        {
            if (_description == value) return;
            _description = value;
            Raise(KumikoSemanticsChangeKind.Name, Root);
        }
    }

    /// <inheritdoc/>
    public KumikoSemanticId Root => new(KumikoSemanticRole.Grid);

    /// <inheritdoc/>
    public IEqualityComparer<object>? KeyComparer => RowKeyComparer.Instance;

    /// <inheritdoc/>
    public KumikoSemanticId Focused
    {
        get
        {
            if (FocusedOverlay(out var component, out int item)) return OverlayId(component, item);
            if (Input.IsPagerFocused && Pager is { } pager) return OverlayId(pager, ((IDrawnSemantics)pager).FocusedSemanticItem);
            if (Input.FocusedHeader is { IsShown: true } header && HeaderRows > 0) return HeaderId(header);
            if (Input.FocusedChip is { } chip) return ChipId(chip);
            if (Input.FilterRowColumn is { } filterColumn && IsFilterRowShown) return FilterCellId(filterColumn);
            if (Selection.IsNewRowCurrent)
            {
                int cell = Selection.NewRowColumn;
                return !_grid.EditSession.IsNewItemPending ? NewRowButtonId
                    : cell >= 0 && cell < Source.Columns.Count ? NewRowCellId(Source.Columns[cell])
                    : NewRowId;
            }
            var current = Selection.CurrentCell;
            if (!current.IsValid || current.Row >= Source.RowCount) return default;
            if (Source.IsGroupHeaderRow(current.Row)) return CellId(current.Row, null);
            return current.Column < Source.Columns.Count && Source.Columns[current.Column] is { IsShown: true } column
                ? CellId(current.Row, column)
                : RowId(current.Row);
        }
    }

    private KumikoSource Source => _grid.Source;

    private KumikoSelectionModel Selection => _grid.Selection;

    private ScrollState Scroll => _grid.Scroll;

    private KumikoStyle Style => _grid.Style;

    private KumikoInputController Input => _grid.InputController;

    private KumikoStrings Strings => _grid.Source.Strings;

    // ── Indexing ─────────────────────────────────────────────────

    private int HeaderRows => Style.HeaderHeight > 0 ? 1 : 0;

    private int BodyStart => HeaderRows + Source.TopSummaryCount;

    private int TotalRows => BodyStart + Source.RowCount + Source.BottomSummaryCount;

    // ── Ids ──────────────────────────────────────────────────────

    private static KumikoSemanticId HeaderRowId => new(KumikoSemanticRole.HeaderRow);

    private static KumikoSemanticId GroupPanelId => new(KumikoSemanticRole.Toolbar);

    private static KumikoSemanticId LoadMoreId => new(KumikoSemanticRole.Button, s_loadMoreKey);

    private static KumikoSemanticId HeaderId(KumikoColumn column) => new(KumikoSemanticRole.ColumnHeader, null, column);

    private static KumikoSemanticId ChipId(GroupDescription group) => new(KumikoSemanticRole.Button, group);

    /// <summary>A summary band is 1, 2, … at the top and -1, -2, … at the bottom, counted from the first of each.</summary>
    private static KumikoSemanticId SummaryRowId(int band) => new(KumikoSemanticRole.Row, null, null, band);

    private static KumikoSemanticId SummaryCellId(int band, KumikoColumn column) => new(KumikoSemanticRole.Cell, null, column, band);

    private KumikoSemanticId RowId(int row) =>
        Source.GetCachedRowKey(row) is { } key ? new KumikoSemanticId(KumikoSemanticRole.Row, key, null, Duplicate(key, row)) : default;

    /// <summary>A cell, or with no column the one cell of a group header row.</summary>
    private KumikoSemanticId CellId(int row, KumikoColumn? column) =>
        Source.GetCachedRowKey(row) is { } key ? new KumikoSemanticId(KumikoSemanticRole.Cell, key, column, Duplicate(key, row)) : default;

    /// <summary>
    /// 0, or for an item that is in the rows more than once its row + 1 for all but the first: nothing else tells those apart.
    /// </summary>
    private int Duplicate(object key, int row) => Source.IndexOfRowKey(key) == row ? 0 : row + 1;

    private KumikoSemanticId CellButtonId(int row, KumikoColumn column, int button) =>
        Source.GetCachedRowKey(row) is { } key
            ? new KumikoSemanticId(KumikoSemanticRole.Button, key, column, ((long)Duplicate(key, row) << 16) | (uint)button)
            : default;

    /// <summary>The link in a hyperlink cell.</summary>
    private KumikoSemanticId LinkId(int row, KumikoColumn column) =>
        Source.GetCachedRowKey(row) is { } key ? new KumikoSemanticId(KumikoSemanticRole.Link, key, column, Duplicate(key, row)) : default;

    private bool HasLink(int row, KumikoColumn column) =>
        KumikoInputController.IsHyperlink(column) && !Source.IsNonDataRow(row) && Source.GetCellDisplayText(row, column).Length > 0;

    private KumikoSemanticId EditorId()
    {
        var edit = _grid.EditSession;
        if (edit is not { IsEditing: true, ActiveEditor: { } editor, EditColumn: { } column }) return default;
        if (edit.EditCell.Row == NewRowLayout.RowIndex) return new KumikoSemanticId(EditorRole(editor), s_newRowKey, column);
        return Source.GetCachedRowKey(edit.EditCell.Row) is { } key
            ? new KumikoSemanticId(EditorRole(editor), key, column, Duplicate(key, edit.EditCell.Row))
            : default;
    }

    private static KumikoSemanticRole EditorRole(DrawnComponent editor) => editor switch
    {
        DrawnComboBox or DrawnDatePicker => KumikoSemanticRole.ComboBox,
        DrawnNumericUpDown or DrawnScrollPicker or DrawnTimePicker => KumikoSemanticRole.SpinButton,
        _ => KumikoSemanticRole.TextBox,
    };

    private static KumikoSemanticId PopupId(DrawnComponent popup) =>
        new((popup as IDrawnSemantics)?.SemanticRole ?? KumikoSemanticRole.Dialog, popup, null, PopupIndex);

    private static KumikoSemanticId ItemId(DrawnComponent component, int item) =>
        component is IDrawnSemantics drawn && drawn.TryGetSemanticItem(item, out var info)
            ? new KumikoSemanticId(info.Role, component, null, item)
            : default;

    // ── Focus ────────────────────────────────────────────────────

    /// <summary>The popup or editor that has the keyboard, and the item of it, or -1 for the component itself.</summary>
    private bool FocusedOverlay([NotNullWhen(true)] out DrawnComponent? component, out int item)
    {
        var popups = Input.PopupManager;
        for (int i = popups.OpenCount - 1; i >= 0; i--)
        {
            component = popups.PopupAt(i);
            // These two stay open while the keyboard is back in the grid
            if (component is DrawnSearchPanel or DrawnColumnChooser && !component.IsFocused) continue;
            item = (component as IDrawnSemantics)?.FocusedSemanticItem ?? -1;
            return true;
        }

        component = _grid.EditSession.IsEditing ? _grid.EditSession.ActiveEditor : null;
        item = (component as IDrawnSemantics)?.FocusedSemanticItem ?? -1;
        return component is not null;
    }

    private KumikoSemanticId OverlayId(DrawnComponent component, int item)
    {
        if (item >= 0 && ItemId(component, item) is { IsEmpty: false } id) return id;
        return ReferenceEquals(component, _grid.EditSession.ActiveEditor) ? EditorId() : PopupId(component);
    }

    // ── What an id stands for ────────────────────────────────────

    private enum ElementKind : byte
    {
        None, Root, HeaderRow, Header, GroupPanel, Chip, LoadMore, SummaryRow, SummaryCell, Row, Cell, CellButton, Editor, Popup,
        PopupItem, FilterRow, FilterCell, NewRow, NewRowButton, NewRowCell, FilterPanel, FilterText, ClearFilters, Link,
    }

    /// <summary>An id resolved against the grid as it is now.</summary>
    /// <param name="Kind">What it is.</param>
    /// <param name="Row">The view row, or the summary band.</param>
    /// <param name="Column">The index in <see cref="KumikoSource.Columns"/>, or -1.</param>
    /// <param name="Index">The chip, button or popup item.</param>
    /// <param name="Component">The popup, or the editor of a drop-down's item.</param>
    private readonly record struct Element(ElementKind Kind, int Row = -1, int Column = -1, int Index = -1, DrawnComponent? Component = null);

    private Element Resolve(in KumikoSemanticId id)
    {
        if (id.IsEmpty || id.Part != 0) return default;
        if (id.Key is DrawnComponent component) return ResolveOverlay(component, (int)id.Index);
        if (IsBandKey(id.Key))
        {
            int at = id.SubKey is KumikoColumn { IsShown: true } of ? IndexOf(Source.Columns, of) : -1;
            return id.SubKey is null || at >= 0 ? ResolveBand(id, at) : default;
        }

        switch (id.Role)
        {
            case KumikoSemanticRole.Grid:
                return new Element(ElementKind.Root);
            case KumikoSemanticRole.HeaderRow:
                return HeaderRows > 0 ? new Element(ElementKind.HeaderRow) : default;
            case KumikoSemanticRole.Toolbar:
                return id.Key is null && KumikoGridGeometry.Compute(Style, Source).GroupPanelHeight > 0 ? new Element(ElementKind.GroupPanel) : default;
            case KumikoSemanticRole.Button when ReferenceEquals(id.Key, s_loadMoreKey):
                return LoadMoreRowLayout.GetHeight(Source, Style) > 0 ? new Element(ElementKind.LoadMore) : default;
            case KumikoSemanticRole.Button when id.Key is GroupDescription group:
                int chip = IndexOf(Source.GroupDescriptions, group);
                return chip >= 0 ? new Element(ElementKind.Chip, Index: chip) : default;
        }

        int column = -1;
        if (id.SubKey is KumikoColumn col)
        {
            column = IndexOf(Source.Columns, col);
            if (column < 0 || !col.IsShown) return default;
        }

        switch (id.Role)
        {
            case KumikoSemanticRole.ColumnHeader:
                return column >= 0 && HeaderRows > 0 ? new Element(ElementKind.Header, Column: column) : default;
            case KumikoSemanticRole.Row or KumikoSemanticRole.Cell when id.Key is null:
                if (SummaryAt((int)id.Index) is null) return default;
                return id.Role == KumikoSemanticRole.Row
                    ? new Element(ElementKind.SummaryRow, (int)id.Index)
                    : column >= 0 ? new Element(ElementKind.SummaryCell, (int)id.Index, column) : default;
        }
        if (id.Key is null) return default;

        int duplicate = (int)(id.Role == KumikoSemanticRole.Button ? id.Index >> 16 : id.Index);
        int row = duplicate == 0 ? Source.IndexOfRowKey(id.Key) : duplicate - 1;
        if (row < 0 || row >= Source.RowCount ||
            duplicate != 0 && (Source.GetCachedRowKey(row) is not { } key || !RowKeyComparer.Instance.Equals(key, id.Key)))
            return default;

        switch (id.Role)
        {
            case KumikoSemanticRole.Row:
                return new Element(ElementKind.Row, row);
            case KumikoSemanticRole.Cell:
                // A group header has one cell without a column, every other row one per column
                return Source.IsGroupHeaderRow(row) == (column < 0) ? new Element(ElementKind.Cell, row, column) : default;
            case KumikoSemanticRole.Link:
                return column >= 0 && HasLink(row, Source.Columns[column]) ? new Element(ElementKind.Link, row, column) : default;
            case KumikoSemanticRole.Button:
                int button = (int)(id.Index & 0xFFFF);
                return column >= 0 && KumikoInputController.ActionButtonsOf(Source.Columns[column]) is { } cell && button < cell.Buttons.Count &&
                       !Source.IsNonDataRow(row)
                    ? new Element(ElementKind.CellButton, row, column, button)
                    : default;
            default:
                return _grid.EditSession is { IsEditing: true, ActiveEditor: { } editor } edit && EditorRole(editor) == id.Role &&
                       edit.EditCell == new CellPosition(row, column)
                    ? new Element(ElementKind.Editor, row, column, Component: editor)
                    : default;
        }
    }

    private Element ResolveOverlay(DrawnComponent component, int item)
    {
        if (ReferenceEquals(component, _grid.EditSession.ActiveEditor) && _grid.EditSession.IsEditing)
            return item >= 0 ? new Element(ElementKind.PopupItem, Index: item, Component: component) : default;
        var popups = Input.PopupManager;
        if (ReferenceEquals(component, Pager))
            return item == PopupIndex ? new Element(ElementKind.Popup, Component: component) : new Element(ElementKind.PopupItem, Index: item, Component: component);
        for (int i = 0; i < popups.OpenCount; i++)
        {
            if (!ReferenceEquals(popups.PopupAt(i), component)) continue;
            return item == PopupIndex
                ? new Element(ElementKind.Popup, Component: component)
                : new Element(ElementKind.PopupItem, Index: item, Component: component);
        }
        return default;
    }

    private ComputedSummaryRow? SummaryAt(int band)
    {
        if (band > 0) return band <= Source.TopSummaryCount ? Source.ComputedTopSummaries[band - 1] : null;
        return band < 0 && -band <= Source.BottomSummaryCount ? Source.ComputedBottomSummaries[-band - 1] : null;
    }

    private int SummaryRowIndex(int band) =>
        band > 0 ? HeaderRows + band - 1 : BodyStart + Source.RowCount - band - 1;

    private static int IndexOf<T>(IReadOnlyList<T> list, T item) where T : class
    {
        for (int i = 0; i < list.Count; i++)
            if (ReferenceEquals(list[i], item)) return i;
        return -1;
    }

    // ── Navigation ───────────────────────────────────────────────

    /// <inheritdoc/>
    public void GetChildren(in KumikoSemanticId parent, List<KumikoSemanticId> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        var element = Resolve(parent);
        switch (element.Kind)
        {
            case ElementKind.Root:
                AddRootChildren(buffer);
                break;
            case ElementKind.GroupPanel:
                for (int i = 0; i < Source.GroupDescriptions.Count; i++) buffer.Add(ChipId(Source.GroupDescriptions[i]));
                break;
            case ElementKind.HeaderRow:
                AddColumns(buffer, element, -1);
                break;
            case ElementKind.SummaryRow:
                AddColumns(buffer, element, -1);
                break;
            case ElementKind.Row when Source.IsGroupHeaderRow(element.Row):
                buffer.Add(CellId(element.Row, null));
                break;
            case ElementKind.Row:
                // The focused cell is always realized
                AddColumns(buffer, element, Selection.CurrentCell.Row == element.Row ? Selection.CurrentCell.Column : -1);
                break;
            case ElementKind.Cell when element.Column >= 0:
                var column = Source.Columns[element.Column];
                if (_grid.EditSession.IsEditing && _grid.EditSession.EditCell == new CellPosition(element.Row, element.Column))
                {
                    if (EditorId() is { IsEmpty: false } editor) buffer.Add(editor);
                }
                else if (!Source.IsNonDataRow(element.Row) && KumikoInputController.ActionButtonsOf(column) is { } buttons)
                {
                    for (int i = 0; i < buttons.Buttons.Count; i++) buffer.Add(CellButtonId(element.Row, column, i));
                }
                else if (element.Kind == ElementKind.Cell && HasLink(element.Row, column))
                {
                    buffer.Add(LinkId(element.Row, column));
                }
                break;
            case ElementKind.FilterRow:
                AddBandCells(buffer, filterRow: true);
                break;
            case ElementKind.NewRow when !_grid.EditSession.IsNewItemPending:
                buffer.Add(NewRowButtonId);
                break;
            case ElementKind.NewRow:
                AddBandCells(buffer, filterRow: false);
                break;
            case ElementKind.NewRowCell:
                if (_grid.EditSession.IsEditing && _grid.EditSession.EditCell == new CellPosition(element.Row, element.Column) &&
                    EditorId() is { IsEmpty: false } newEditor) buffer.Add(newEditor);
                break;
            case ElementKind.FilterPanel:
                buffer.Add(FilterTextId);
                if (Input.CanClearFromPanel(Style, Source)) buffer.Add(ClearFiltersId);
                break;
            case ElementKind.Editor or ElementKind.Popup when element.Component is IDrawnSemantics drawn:
                _items.Clear();
                drawn.GetSemanticItems(_items);
                foreach (int item in _items)
                    if (ItemId(element.Component, item) is { IsEmpty: false } id) buffer.Add(id);
                break;
        }
    }

    private void AddRootChildren(List<KumikoSemanticId> buffer)
    {
        var source = Source;
        if (KumikoGridGeometry.Compute(Style, source).GroupPanelHeight > 0) buffer.Add(GroupPanelId);
        if (HeaderRows > 0) buffer.Add(HeaderRowId);
        if (IsFilterRowShown) buffer.Add(FilterRowId);
        for (int band = 1; band <= source.TopSummaryCount; band++) buffer.Add(SummaryRowId(band));

        // The rows fixed at the top, the group headers pinned above the first scrolling row, the rows on screen, then the rows
        // fixed at the bottom; the current row keeps its place in that order when it is scrolled away
        var layout = MeasureRows();
        if (source.IsNewRowShown && source.NewRowPosition == KumikoNewRowPosition.Top) buffer.Add(NewRowId);
        int current = Selection.CurrentCell.IsValid ? Selection.CurrentCell.Row : -1;
        if (current >= source.RowCount) current = -1;
        int frozen = source.FixedTopRowCount;
        for (int row = 0; row < frozen; row++) AddRow(row);
        foreach (var pinned in _pinned) AddRow(pinned.Row);
        var (first, last) = source.RowLayout.GetVisibleScrollingRows(Scroll.OffsetY, layout.ScrollBottom - layout.FrozenBottom, Style);
        for (int row = first; row <= last; row++)
            if (!IsPinned(row, out _) && !IsEmpty(RowBounds(row, layout))) AddRow(row);
        for (int row = source.RowCount - source.FixedBottomRowCount; row < source.RowCount; row++) AddRow(row);
        if (current >= 0) buffer.Add(RowId(current));

        if (LoadMoreRowLayout.GetHeight(source, Style) > 0 && !IsEmpty(LoadMoreBounds(layout))) buffer.Add(LoadMoreId);
        if (source.IsNewRowShown && source.NewRowPosition == KumikoNewRowPosition.Bottom) buffer.Add(NewRowId);
        for (int band = 1; band <= source.BottomSummaryCount; band++) buffer.Add(SummaryRowId(-band));
        if (KumikoGridGeometry.FilterPanelHeight(Style, source) > 0) buffer.Add(FilterPanelId);
        if (Pager is { } pager) buffer.Add(PopupId(pager));
        var popups = Input.PopupManager;
        for (int i = 0; i < popups.OpenCount; i++) buffer.Add(PopupId(popups.PopupAt(i)));

        void AddRow(int row)
        {
            if (current >= 0 && current <= row)
            {
                if (current < row) buffer.Add(RowId(current));
                current = -1;
            }
            buffer.Add(RowId(row));
        }
    }

    private void AddColumns(List<KumikoSemanticId> buffer, in Element row, int always)
    {
        var shown = Source.DisplayColumns;
        for (int i = 0; i < shown.Count; i++)
        {
            int index = Source.ToColumnIndex(i);
            if (index != always && ColumnBounds(index).Width <= 0) continue;
            buffer.Add(row.Kind switch
            {
                ElementKind.HeaderRow => HeaderId(shown[i]),
                ElementKind.SummaryRow => SummaryCellId(row.Row, shown[i]),
                _ => CellId(row.Row, shown[i]),
            });
        }
    }

    /// <inheritdoc/>
    public bool TryGetCollection(in KumikoSemanticId container, out KumikoCollectionInfo info)
    {
        info = default;
        var element = Resolve(container);
        switch (element.Kind)
        {
            case ElementKind.Root:
                info = new KumikoCollectionInfo
                {
                    RowCount = TotalRows,
                    ColumnCount = Source.DisplayColumns.Count,
                    HeaderRowCount = HeaderRows,
                    IsHierarchical = Source.IsGroupingActive || Source.IsTree,
                    Selection = Selection.Mode switch
                    {
                        KumikoSelectionMode.None => KumikoSelectionKind.None,
                        KumikoSelectionMode.Single => KumikoSelectionKind.Single,
                        _ => KumikoSelectionKind.Multiple,
                    },
                    SelectedCount = Selection.SelectsCells
                        ? (int)Math.Min(int.MaxValue, Selection.CellSelection.CellCount)
                        : Selection.SelectedItems.Count,
                };
                return true;
            case ElementKind.GroupPanel:
                info = new KumikoCollectionInfo { RowCount = 1, ColumnCount = Source.GroupDescriptions.Count };
                return true;
            case ElementKind.Editor or ElementKind.Popup when element.Component is IDrawnSemantics { SemanticItemCount: > 0 } drawn:
                info = new KumikoCollectionInfo { RowCount = drawn.SemanticItemCount, ColumnCount = 1 };
                return true;
            default:
                return false;
        }
    }

    /// <inheritdoc/>
    public KumikoSemanticId GetItem(in KumikoSemanticId container, int row, int column)
    {
        var shown = Source.DisplayColumns;
        if (Resolve(container).Kind != ElementKind.Root || row < 0 || row >= TotalRows || column < -1 || column >= shown.Count)
            return default;

        if (row < HeaderRows) return column < 0 ? HeaderRowId : HeaderId(shown[column]);
        int body = row - BodyStart;
        if (body >= 0 && body < Source.RowCount)
        {
            if (column < 0) return RowId(body);
            return CellId(body, Source.IsGroupHeaderRow(body) ? null : shown[column]);
        }
        int band = body < 0 ? row - HeaderRows + 1 : Source.RowCount - body - 1;
        return column < 0 ? SummaryRowId(band) : SummaryCellId(band, shown[column]);
    }

    /// <inheritdoc/>
    public void GetSelection(in KumikoSemanticId container, int maximum, List<KumikoSemanticId> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (Resolve(container).Kind != ElementKind.Root || maximum <= 0) return;
        if (Selection.SelectsCells)
        {
            var shown = Source.DisplayColumns;
            foreach (int row in Selection.CellSelection.EnumerateRows())
            {
                for (int i = 0; i < shown.Count; i++)
                {
                    if (!Selection.CellSelection.ContainsDisplayCell(row, i)) continue;
                    if (maximum-- <= 0) return;
                    buffer.Add(CellId(row, shown[i]));
                }
            }
            return;
        }
        _selected.Clear();
        _selected.AddRange(Selection.SelectedRows);
        _selected.Sort();
        for (int i = 0; i < _selected.Count && i < maximum; i++)
            if (_selected[i] < Source.RowCount) buffer.Add(RowId(_selected[i]));
    }

    /// <inheritdoc/>
    public void GetHeaders(in KumikoSemanticId item, KumikoHeaderAxis axis, List<KumikoSemanticId> buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (axis != KumikoHeaderAxis.Column || HeaderRows == 0) return;
        var element = Resolve(item);
        if (element.Kind == ElementKind.Root)
        {
            var shown = Source.DisplayColumns;
            for (int i = 0; i < shown.Count; i++) buffer.Add(HeaderId(shown[i]));
        }
        else if (element.Column >= 0 && element.Kind != ElementKind.Header)
        {
            buffer.Add(HeaderId(Source.Columns[element.Column]));
        }
    }

    /// <inheritdoc/>
    /// <remarks>The grid has none: all its actions are in <see cref="KumikoSemanticActions"/>.</remarks>
    public void GetCustomActions(in KumikoSemanticId id, List<KumikoCustomAction> buffer)
    {
    }
}
