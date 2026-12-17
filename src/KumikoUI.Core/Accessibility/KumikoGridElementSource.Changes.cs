using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Accessibility;

/// <summary>
/// What the grid reports. Changes of the data, the columns and the selection come from their events, subscribed only while a
/// tree is attached. What has no event, or an event that allocates on every frame (the scroll offset, the focus, the open
/// editor and popups), is compared with the last flush in <see cref="Poll"/>.
/// </summary>
public sealed partial class KumikoGridElementSource
{
    // More changed rows than this are reported as a change of the grid's selection
    private const int MaxSelectionRows = 16;

    private KumikoChangeOrigin? _focusOrigin;
    private KumikoSemanticId _lastFocused;
    private ViewportState _lastViewport;
    private OverlayState _lastOverlay;
    private KumikoStrings? _lastStrings;
    private int _lastStyleVersion;
    private int _lastSelectability;
    private bool _lastEnabled;

    /// <summary>What <see cref="Poll"/> compares of the scroll position and the realized rows and columns.</summary>
    private readonly record struct ViewportState(float X, float Y, float Width, float Height, int FirstRow, int LastRow, int Pinned,
        int FirstColumn, int LastColumn, int Bands);

    /// <summary>What <see cref="Poll"/> compares of the open editor and popups.</summary>
    private readonly record struct OverlayState(DrawnComponent? Editor, CellPosition EditCell, CellValidationResult? Validation, bool NewItem,
        DrawnComponent? Popup, int Popups, int Items, int Contents, Data.LoadMoreRowKind LoadMore);

    /// <inheritdoc/>
    public void Attach(IKumikoSemanticSink? sink)
    {
        if (ReferenceEquals(_sink, sink)) return;
        if (_sink is not null) Unsubscribe();
        _sink = sink;
        if (sink is null)
        {
            _lastFocused = default;
            _lastOverlay = default;
            _groupNames.Clear();
            return;
        }

        Subscribe();
        _focusOrigin = null;
        _lastFocused = Focused;
        _lastViewport = ReadViewport();
        _lastOverlay = ReadOverlay();
        _lastStrings = Strings;
        _lastStyleVersion = Style.Version;
        _lastSelectability = Selection.SelectabilityVersion;
        _lastEnabled = Input.IsEnabled;
    }

    private void Subscribe()
    {
        var source = Source;
        source.ViewChanged += OnViewChanged;
        source.SortColumnsChanged += OnSortChanged;
        source.FilterChanged += OnFilterChanged;
        source.GroupExpandedChanged += OnGroupExpandedChanged;
        source.TreeNodeExpanded += OnTreeNodeChanged;
        source.TreeNodeCollapsed += OnTreeNodeChanged;
        source.GroupDescriptionsChanged += OnLayoutChanged;
        source.ColumnsChanged += OnLayoutChanged;
        source.ColumnOrderChanged += OnLayoutChanged;
        source.ColumnsReplaced += OnLayoutChanged;
        source.ColumnWidthChanged += OnWidthChanged;
        source.SummaryChanged += OnSummaryChanged;
        Selection.SelectionChanged += OnSelectionChanged;
        Selection.CurrentCellChanged += OnCurrentCellChanged;
    }

    private void Unsubscribe()
    {
        var source = Source;
        source.ViewChanged -= OnViewChanged;
        source.SortColumnsChanged -= OnSortChanged;
        source.FilterChanged -= OnFilterChanged;
        source.GroupExpandedChanged -= OnGroupExpandedChanged;
        source.TreeNodeExpanded -= OnTreeNodeChanged;
        source.TreeNodeCollapsed -= OnTreeNodeChanged;
        source.GroupDescriptionsChanged -= OnLayoutChanged;
        source.ColumnsChanged -= OnLayoutChanged;
        source.ColumnOrderChanged -= OnLayoutChanged;
        source.ColumnsReplaced -= OnLayoutChanged;
        source.ColumnWidthChanged -= OnWidthChanged;
        source.SummaryChanged -= OnSummaryChanged;
        Selection.SelectionChanged -= OnSelectionChanged;
        Selection.CurrentCellChanged -= OnCurrentCellChanged;
    }

    private void Raise(KumikoSemanticsChangeKind kind, KumikoSemanticId node, KumikoChangeOrigin? origin = null, int first = -1, int last = -1) =>
        _sink?.Invalidate(new KumikoSemanticsChange(kind, node, origin ?? _grid.InputOrigin, first, last));

    private void OnViewChanged(object? sender, KumikoViewChangedEventArgs e)
    {
        // Nobody's input: the data changed
        var origin = _grid.InputOrigin == KumikoChangeOrigin.Programmatic ? KumikoChangeOrigin.Data : _grid.InputOrigin;
        if (!e.IsStructural)
        {
            Raise(KumikoSemanticsChangeKind.Value, Root, origin);
            return;
        }
        bool range = e.Kind is KumikoViewChangeKind.Insert or KumikoViewChangeKind.Remove;
        int first = range ? BodyStart + e.ViewIndex : -1;
        Raise(KumikoSemanticsChangeKind.Structure | KumikoSemanticsChangeKind.Collection | KumikoSemanticsChangeKind.Bounds, Root, origin,
            first, range ? first + e.Count - 1 : -1);
    }

    private void OnSortChanged(object? sender, SortColumnsChangedEventArgs e)
    {
        // Without a column every sort changed
        Raise(KumikoSemanticsChangeKind.State, e.Column is { } column ? HeaderId(column) : HeaderRowId);
    }

    private void OnFilterChanged(object? sender, FilterChangedEventArgs e) =>
        Raise(KumikoSemanticsChangeKind.State, e.Column is { } column ? HeaderId(column) : HeaderRowId);

    private void OnGroupExpandedChanged(object? sender, GroupExpandedChangedEventArgs e)
    {
        if (e.Group.KeyPath is not { } path) return;
        var key = new GroupRowKey(path, -1);
        Raise(KumikoSemanticsChangeKind.State, new KumikoSemanticId(KumikoSemanticRole.Row, key));
    }

    private void OnTreeNodeChanged(object? sender, KumikoTreeNodeEventArgs e) =>
        Raise(KumikoSemanticsChangeKind.State, new KumikoSemanticId(KumikoSemanticRole.Row, e.DataItem));

    private void OnLayoutChanged(object? sender, EventArgs e) =>
        Raise(KumikoSemanticsChangeKind.Structure | KumikoSemanticsChangeKind.Collection | KumikoSemanticsChangeKind.Bounds, Root);

    private void OnWidthChanged(object? sender, EventArgs e) => Raise(KumikoSemanticsChangeKind.Bounds, Root);

    private void OnSummaryChanged(object? sender, EventArgs e) => Raise(KumikoSemanticsChangeKind.Value, Root, KumikoChangeOrigin.Data);

    private void OnSelectionChanged(object? sender, KumikoSelectionChangedEventArgs e)
    {
        if (Selection.SelectsCells || e.AddedItems.Count + e.RemovedItems.Count > MaxSelectionRows)
        {
            Raise(KumikoSemanticsChangeKind.Selection, Root);
            return;
        }
        foreach (object item in e.RemovedItems) Raise(KumikoSemanticsChangeKind.Selection, new KumikoSemanticId(KumikoSemanticRole.Row, item));
        foreach (object item in e.AddedItems) Raise(KumikoSemanticsChangeKind.Selection, new KumikoSemanticId(KumikoSemanticRole.Row, item));
    }

    // Only remembers who moved it: the focus itself is compared in Poll, so a cell that keeps its place in a sort is no change
    private void OnCurrentCellChanged(object? sender, EventArgs e) => _focusOrigin = _grid.InputOrigin;

    /// <inheritdoc/>
    public void Poll()
    {
        if (_sink is null) return;

        var viewport = ReadViewport();
        if (viewport != _lastViewport)
        {
            bool realized = viewport with { X = _lastViewport.X, Y = _lastViewport.Y } != _lastViewport;
            Raise(KumikoSemanticsChangeKind.Bounds | (realized ? KumikoSemanticsChangeKind.Structure : KumikoSemanticsChangeKind.None),
                Root, KumikoChangeOrigin.Viewport);
            _lastViewport = viewport;
        }
        if (Style.Version != _lastStyleVersion || Input.IsEnabled != _lastEnabled)
        {
            Raise(KumikoSemanticsChangeKind.Structure | KumikoSemanticsChangeKind.Bounds | KumikoSemanticsChangeKind.State, Root);
            _lastStyleVersion = Style.Version;
            _lastEnabled = Input.IsEnabled;
        }
        if (Selection.SelectabilityVersion != _lastSelectability)
        {
            // Other rows can be selected now, and the selection raises no event unless it lost some
            Raise(KumikoSemanticsChangeKind.State, Root);
            _lastSelectability = Selection.SelectabilityVersion;
        }
        if (!ReferenceEquals(Strings, _lastStrings))
        {
            Raise(KumikoSemanticsChangeKind.Structure | KumikoSemanticsChangeKind.Name, Root);
            _lastStrings = Strings;
        }
        PollOverlays();

        var focused = Focused;
        if (!RowKeyComparer.Instance.Equals(focused.Key, _lastFocused.Key) || !RestEquals(focused, _lastFocused))
        {
            _lastFocused = focused;
            Raise(KumikoSemanticsChangeKind.Focus, focused, _focusOrigin ?? _grid.LastInputOrigin);
        }
        _focusOrigin = null;

        static bool RestEquals(in KumikoSemanticId a, in KumikoSemanticId b) =>
            a.Role == b.Role && a.Index == b.Index && ReferenceEquals(a.SubKey, b.SubKey);
    }

    private void PollOverlays()
    {
        var overlay = ReadOverlay();
        if (overlay == _lastOverlay) return;
        var last = _lastOverlay;
        _lastOverlay = overlay;
        var origin = _grid.LastInputOrigin;

        if (overlay.Popups != last.Popups || !ReferenceEquals(overlay.Popup, last.Popup) || overlay.LoadMore != last.LoadMore ||
            overlay.NewItem != last.NewItem)
            Raise(KumikoSemanticsChangeKind.Structure, Root, origin);
        if (!ReferenceEquals(overlay.Editor, last.Editor))
        {
            RaiseCell(last.EditCell, last.Editor, KumikoSemanticsChangeKind.State | KumikoSemanticsChangeKind.Structure);
            RaiseCell(overlay.EditCell, overlay.Editor, KumikoSemanticsChangeKind.State | KumikoSemanticsChangeKind.Structure);
        }
        else if (!ReferenceEquals(overlay.Validation, last.Validation))
        {
            RaiseCell(overlay.EditCell, overlay.Editor, KumikoSemanticsChangeKind.State);
        }

        if (overlay.Items == last.Items && overlay.Contents == last.Contents) return;
        var container = overlay.Popup is { } popup ? PopupId(popup) : EditorId();
        if (container.IsEmpty) return;
        Raise((overlay.Items != last.Items ? KumikoSemanticsChangeKind.Structure : KumikoSemanticsChangeKind.None) |
              KumikoSemanticsChangeKind.State | KumikoSemanticsChangeKind.Value, container, origin);

        void RaiseCell(CellPosition cell, DrawnComponent? editor, KumikoSemanticsChangeKind kind)
        {
            if (editor is not null && cell.Row == NewRowLayout.RowIndex && cell.Column >= 0 && cell.Column < Source.Columns.Count)
            {
                Raise(kind, NewRowCellId(Source.Columns[cell.Column]), origin);
                return;
            }
            if (editor is null || !cell.IsValid || cell.Row >= Source.RowCount || cell.Column >= Source.Columns.Count) return;
            var id = CellId(cell.Row, Source.Columns[cell.Column]);
            if (!id.IsEmpty) Raise(kind, id, origin);
        }
    }

    private ViewportState ReadViewport()
    {
        var bands = MeasureRows();
        var (first, last) = Source.RowLayout.GetVisibleScrollingRows(Scroll.OffsetY, bands.ScrollBottom - bands.FrozenBottom, Style);
        int firstColumn = -1, lastColumn = -1;
        for (int i = 0; i < Source.Columns.Count; i++)
        {
            if (ColumnBounds(i).Width <= 0) continue;
            if (firstColumn < 0) firstColumn = i;
            lastColumn = i;
        }
        int pinned = 0;
        foreach (var header in _pinned) pinned = HashCode.Combine(pinned, header.Row);
        return new ViewportState(Scroll.OffsetX, Scroll.OffsetY, Scroll.ViewportWidth, Scroll.ViewportHeight, first, last, pinned,
            firstColumn, lastColumn,
            HashCode.Combine(bands.HeaderTop, bands.RowsTop, bands.ClipBottom, Scroll.PagerHeight, IsFilterRowShown, Source.IsNewRowShown,
                Source.FixedTopRowCount, Source.FixedBottomRowCount));
    }

    /// <summary>The open editor and popups, with a hash of the top one's items: they change on a key or a tap without an event.</summary>
    private OverlayState ReadOverlay()
    {
        var edit = _grid.EditSession;
        var popups = Input.PopupManager;
        var editor = edit.IsEditing ? edit.ActiveEditor : null;
        var popup = popups.TopPopup;
        int items = 0, contents = 0;
        if ((popup ?? editor) is { } top)
        {
            if (top is ITextInputSession text) contents = text.Text.GetHashCode(StringComparison.Ordinal);
            else if (top is DrawnNumericUpDown numeric) contents = numeric.Value.GetHashCode();
            if (top is IDrawnSemantics drawn)
            {
                _items.Clear();
                drawn.GetSemanticItems(_items);
                foreach (int item in _items)
                {
                    items = HashCode.Combine(items, item);
                    if (!drawn.TryGetSemanticItem(item, out var info)) continue;
                    contents = HashCode.Combine(contents, info.States, info.Actions, info.Name?.GetHashCode(StringComparison.Ordinal) ?? 0,
                        info.Value?.GetHashCode(StringComparison.Ordinal) ?? 0);
                }
            }
        }
        return new OverlayState(editor, editor is null ? CellPosition.Invalid : edit.EditCell, editor is null ? null : edit.CurrentValidation, edit.IsNewItemPending,
            popup, popups.OpenCount, items, contents, Source.IncrementalLoaderOrNull?.RowKind ?? Data.LoadMoreRowKind.None);
    }
}
