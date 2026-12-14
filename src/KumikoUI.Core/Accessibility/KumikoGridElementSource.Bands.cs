using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Accessibility;

/// <summary>
/// The bands around the rows as elements: the filter row (#343), the new-item row (#348), the filter panel (#374) and the
/// pager (#345). None of them is a row of the table, so they have no row index.
/// </summary>
public sealed partial class KumikoGridElementSource
{
    private static readonly object s_filterRowKey = new();
    private static readonly object s_newRowKey = new();
    private static readonly object s_filterPanelKey = new();

    private static KumikoSemanticId FilterRowId => new(KumikoSemanticRole.Group, s_filterRowKey);

    private static KumikoSemanticId FilterCellId(KumikoColumn column) => new(KumikoSemanticRole.TextBox, s_filterRowKey, column);

    private static KumikoSemanticId NewRowId => new(KumikoSemanticRole.Row, s_newRowKey);

    /// <summary>The button that starts an item, the row's only child until it does.</summary>
    private static KumikoSemanticId NewRowButtonId => new(KumikoSemanticRole.Button, s_newRowKey);

    private static KumikoSemanticId NewRowCellId(KumikoColumn column) => new(KumikoSemanticRole.Cell, s_newRowKey, column);

    private static KumikoSemanticId FilterPanelId => new(KumikoSemanticRole.Toolbar, s_filterPanelKey);

    private static KumikoSemanticId FilterTextId => new(KumikoSemanticRole.Text, s_filterPanelKey);

    private static KumikoSemanticId ClearFiltersId => new(KumikoSemanticRole.Button, s_filterPanelKey);

    /// <summary>The pager's bar while it is drawn.</summary>
    private DrawnPager? Pager => KumikoGridGeometry.PagerHeight(Style, Source) > 0 ? Source.PagingOrNull!.Component : null;

    private bool IsFilterRowShown => Style.ShowFilterRow && Style.FilterRowHeight > 0;

    private bool HasFilterCell(KumikoColumn column) => FilterRowCells.KindOf(column, Input.AllowFiltering) != FilterRowCellKind.None;

    // ── Resolving ────────────────────────────────────────────────

    /// <summary>The element of an id made by this part, or None. <paramref name="column"/> is -1 without one.</summary>
    private Element ResolveBand(in KumikoSemanticId id, int column)
    {
        if (ReferenceEquals(id.Key, s_filterRowKey))
        {
            if (!IsFilterRowShown) return default;
            if (id.Role == KumikoSemanticRole.Group) return new Element(ElementKind.FilterRow);
            return column >= 0 && HasFilterCell(Source.Columns[column]) ? new Element(ElementKind.FilterCell, Column: column) : default;
        }
        if (ReferenceEquals(id.Key, s_newRowKey))
        {
            if (!Source.IsNewRowShown) return default;
            bool pending = _grid.EditSession.IsNewItemPending;
            if (id.Role == KumikoSemanticRole.Row) return new Element(ElementKind.NewRow);
            if (id.Role == KumikoSemanticRole.Button) return pending ? default : new Element(ElementKind.NewRowButton);
            if (!pending || column < 0) return default;
            if (id.Role == KumikoSemanticRole.Cell) return new Element(ElementKind.NewRowCell, NewRowLayout.RowIndex, column);
            return _grid.EditSession is { IsEditing: true, ActiveEditor: { } editor } edit && EditorRole(editor) == id.Role &&
                   edit.EditCell == new CellPosition(NewRowLayout.RowIndex, column)
                ? new Element(ElementKind.Editor, NewRowLayout.RowIndex, column, Component: editor)
                : default;
        }
        if (KumikoGridGeometry.FilterPanelHeight(Style, Source) <= 0) return default;
        return id.Role == KumikoSemanticRole.Toolbar ? new Element(ElementKind.FilterPanel)
            : id.Role == KumikoSemanticRole.Text ? new Element(ElementKind.FilterText)
            : Input.CanClearFromPanel(Style, Source) ? new Element(ElementKind.ClearFilters)
            : default;
    }

    private static bool IsBandKey(object? key) =>
        ReferenceEquals(key, s_filterRowKey) || ReferenceEquals(key, s_newRowKey) || ReferenceEquals(key, s_filterPanelKey);

    /// <summary>The columns a band has an element for, those in view and the one that has the keyboard.</summary>
    private void AddBandCells(List<KumikoSemanticId> buffer, bool filterRow)
    {
        var shown = Source.DisplayColumns;
        for (int i = 0; i < shown.Count; i++)
        {
            var column = shown[i];
            int index = Source.ToColumnIndex(i);
            bool current = filterRow ? ReferenceEquals(column, Input.FilterRowColumn) : index == Selection.NewRowColumn;
            if (filterRow ? !HasFilterCell(column) : column.IsChrome) continue;
            if (!current && ColumnBounds(index).Width <= 0) continue;
            buffer.Add(filterRow ? FilterCellId(column) : NewRowCellId(column));
        }
    }

    // ── Nodes ────────────────────────────────────────────────────

    private KumikoRect FilterRowBounds()
    {
        var bands = KumikoGridGeometry.Compute(Style, Source);
        return Band(bands.GroupPanelHeight + bands.ColumnHeaderBottom, bands.FilterRowHeight, 0, Scroll.ViewportHeight);
    }

    private KumikoRect NewRowBounds(in RowBands bands) =>
        Band(NewRowLayout.GetTop(Source, Style, bands.RowsTop, Scroll.OffsetY), Style.RowHeight,
            Source.NewRowPosition == KumikoNewRowPosition.Top ? 0 : bands.FrozenBottom, bands.ClipBottom);

    private KumikoRect FilterPanelBounds()
    {
        float height = KumikoGridGeometry.FilterPanelHeight(Style, Source);
        return Band(Scroll.ViewportHeight - height, height, 0, Scroll.ViewportHeight);
    }

    private KumikoSemanticNode FilterRowNode(in KumikoSemanticId id) => new()
    {
        Id = id,
        Parent = Root,
        Role = KumikoSemanticRole.Group,
        Name = Strings.AccessibleActionFilter,
        Bounds = FilterRowBounds(),
        Orientation = KumikoOrientation.Horizontal,
    };

    private KumikoSemanticNode FilterCellNode(in KumikoSemanticId id, int index)
    {
        var column = Source.Columns[index];
        var bounds = CellBounds(index, FilterRowBounds());
        bool toggles = FilterRowCells.KindOf(column, Input.AllowFiltering) == FilterRowCellKind.Boolean;
        bool current = ReferenceEquals(Input.FilterRowColumn, column);
        var states = KumikoSemanticStates.Focusable | (current ? KumikoSemanticStates.Current : KumikoSemanticStates.None);
        var actions = KumikoSemanticActions.Activate | KumikoSemanticActions.Focus | KumikoSemanticActions.ScrollIntoView;
        string? value = null;
        if (toggles)
        {
            states |= DrawnSemanticItem.CheckState(FilterRowCells.BooleanFilter(column, Source));
            actions |= KumikoSemanticActions.Toggle;
        }
        else
        {
            states |= KumikoSemanticStates.Editable;
            actions |= KumikoSemanticActions.SetValue;
            value = current && Input.FilterRowEditor is ITextInputSession open ? open.Text : FilterRowCells.DisplayText(column, Source);
            if (current && Input.IsFilterRowEditing) states |= KumikoSemanticStates.Editing;
        }
        if (FilterRowCells.ActiveFilter(column) is not null) states |= KumikoSemanticStates.Filtered;
        if (column.Pane != ColumnFreezeMode.None) states |= KumikoSemanticStates.Frozen;
        string? error = current ? Input.FilterRowError : null;
        if (error is not null) states |= KumikoSemanticStates.Invalid;
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = FilterRowId,
            Role = toggles ? KumikoSemanticRole.CheckBox : KumikoSemanticRole.TextBox,
            Name = ColumnName(column),
            Value = value,
            Description = error ?? Strings.AccessibleActionFilter,
            Bounds = bounds,
            States = Gate(states, bounds),
            Actions = Gate(actions),
            ColumnIndex = Source.GetDisplayIndex(column),
            LabeledBy = HeaderRows > 0 ? HeaderId(column) : default,
        };
    }

    private KumikoSemanticNode NewRowNode(in KumikoSemanticId id)
    {
        var bounds = NewRowBounds(MeasureRows());
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = Root,
            Role = KumikoSemanticRole.Row,
            Name = Strings.AnnounceNewRow,
            Bounds = bounds,
            States = Gate(Selection.IsNewRowCurrent ? KumikoSemanticStates.Current : KumikoSemanticStates.None, bounds),
            Actions = Gate(_grid.EditSession.IsNewItemPending
                ? KumikoSemanticActions.ScrollIntoView | KumikoSemanticActions.CommitEdit | KumikoSemanticActions.CancelEdit
                : KumikoSemanticActions.ScrollIntoView),
        };
    }

    private KumikoSemanticNode NewRowButtonNode(in KumikoSemanticId id)
    {
        var bounds = NewRowBounds(MeasureRows());
        bool enabled = !_grid.EditSession.IsReadOnly;
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = NewRowId,
            Role = KumikoSemanticRole.Button,
            Name = Strings.NewRowPlaceholder,
            Bounds = bounds,
            States = Gate(KumikoSemanticStates.Focusable |
                          (Selection.IsNewRowCurrent ? KumikoSemanticStates.Current : KumikoSemanticStates.None) |
                          (enabled ? KumikoSemanticStates.None : KumikoSemanticStates.Disabled), bounds),
            Actions = Gate(KumikoSemanticActions.ScrollIntoView | (enabled ? KumikoSemanticActions.Activate : KumikoSemanticActions.None)),
        };
    }

    private KumikoSemanticNode NewRowCellNode(in KumikoSemanticId id, int index)
    {
        var column = Source.Columns[index];
        object item = _grid.EditSession.PendingNewItem!;
        var bounds = CellBounds(index, NewRowBounds(MeasureRows()));
        object? raw = KumikoSource.ReadItemValue(item, column);
        var states = KumikoSemanticStates.Focusable;
        var actions = KumikoSemanticActions.ScrollIntoView;
        string? value = null, description = null;
        if (column.ColumnType == KumikoColumnType.Boolean) states |= DrawnSemanticItem.CheckState(raw as bool?);
        else value = Source.FormatCellValue(raw, column);
        if (Input.CanEditNewRowCell(Source, column))
        {
            states |= KumikoSemanticStates.Editable;
            actions |= KumikoSemanticActions.Activate | KumikoSemanticActions.Focus |
                       (column.ColumnType == KumikoColumnType.Boolean ? KumikoSemanticActions.Toggle
                           : KumikoSemanticActions.BeginEdit | KumikoSemanticActions.SetValue);
        }
        else states |= KumikoSemanticStates.ReadOnly;
        if (Selection.IsNewRowCurrent && Selection.NewRowColumn == index) states |= KumikoSemanticStates.Current;
        if (column.Pane != ColumnFreezeMode.None) states |= KumikoSemanticStates.Frozen;
        var edit = _grid.EditSession;
        if (edit.IsEditing && edit.EditCell == new CellPosition(NewRowLayout.RowIndex, index))
        {
            states |= KumikoSemanticStates.Editing;
            actions = actions & ~KumikoSemanticActions.BeginEdit | KumikoSemanticActions.CommitEdit | KumikoSemanticActions.CancelEdit;
            if (edit.CurrentValidation is { IsValid: false } invalid)
            {
                states |= KumikoSemanticStates.Invalid;
                description = invalid.ErrorMessage ?? Strings.AccessibleInvalid;
            }
        }
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = NewRowId,
            Role = KumikoSemanticRole.Cell,
            Value = value,
            Description = description,
            Bounds = bounds,
            States = Gate(states, bounds),
            Actions = Gate(actions),
            ColumnIndex = Source.GetDisplayIndex(column),
        };
    }

    private KumikoSemanticNode FilterPanelNode(in KumikoSemanticId id) => new()
    {
        Id = id,
        Parent = Root,
        Role = KumikoSemanticRole.Toolbar,
        Name = Strings.AccessibleActionFilter,
        Bounds = FilterPanelBounds(),
        Orientation = KumikoOrientation.Horizontal,
    };

    /// <summary>The filters in words, as the panel shows them.</summary>
    private KumikoSemanticNode FilterTextNode(in KumikoSemanticId id) => new()
    {
        Id = id,
        Parent = FilterPanelId,
        Role = KumikoSemanticRole.Text,
        Name = Source.IsFiltered ? Source.GetFilterSummary() : Strings.FilterPanelNoFilters,
        Bounds = FilterPanelBounds(),
    };

    private KumikoSemanticNode ClearFiltersNode(in KumikoSemanticId id)
    {
        var bounds = Input.HitTester.RenderedRegions is { } rendered ? Clip(rendered.FilterPanelClear, FilterPanelBounds()) : KumikoRect.Empty;
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = FilterPanelId,
            Role = KumikoSemanticRole.Button,
            Name = Strings.FilterPanelClearAll,
            Bounds = bounds,
            States = Gate(KumikoSemanticStates.None, bounds),
            Actions = Gate(KumikoSemanticActions.Activate),
        };
    }

    /// <summary>The text of a hyperlink cell (#375) as a link.</summary>
    private KumikoSemanticNode LinkNode(in KumikoSemanticId id, int row, int index)
    {
        var column = Source.Columns[index];
        var bounds = CellBounds(index, CellRowBounds(row, MeasureRows()));
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = CellId(row, column),
            Role = KumikoSemanticRole.Link,
            Name = CellText(row, column, !IsEmpty(bounds), out _),
            Bounds = bounds,
            States = Gate(KumikoSemanticStates.None, bounds),
            Actions = Gate(KumikoSemanticActions.Activate | KumikoSemanticActions.ScrollIntoView),
        };
    }

    // ── Actions ──────────────────────────────────────────────────

    private bool PerformOnFilterCell(int column, KumikoSemanticActions action, in KumikoSemanticActionArgs args) => action switch
    {
        KumikoSemanticActions.Focus => Input.FocusFilterRow(Source.Columns[column], Scroll, Style, Source),
        KumikoSemanticActions.Activate or KumikoSemanticActions.Toggle => Input.ActivateFilterRowCell(_grid, column),
        KumikoSemanticActions.SetValue => Input.SetFilterRowText(_grid, column, args.Text, args.Number),
        KumikoSemanticActions.ScrollIntoView => ScrollTo(-1, column),
        _ => false,
    };

    private bool PerformOnNewRow(int column, KumikoSemanticActions action, in KumikoSemanticActionArgs args)
    {
        switch (action)
        {
            case KumikoSemanticActions.ScrollIntoView:
                NewRowLayout.ScrollIntoView(Source, Style, Scroll, column);
                Input.RequestRedraw();
                return true;
            case KumikoSemanticActions.CommitEdit when column < 0:
                return Input.CommitNewRow(_grid);
            case KumikoSemanticActions.CommitEdit:
                return Input.CommitNewRowCell(_grid);
            case KumikoSemanticActions.CancelEdit when column < 0:
                return Input.CancelNewRow(_grid);
            case KumikoSemanticActions.CancelEdit:
                return Input.CancelCellEdit(_grid);
            case KumikoSemanticActions.SetValue when column >= 0:
                return Input.SetNewRowText(_grid, column, args.Text, args.Number);
            case KumikoSemanticActions.Focus or KumikoSemanticActions.Activate or KumikoSemanticActions.BeginEdit or
                KumikoSemanticActions.Toggle when column >= 0:
                return Input.ActivateNewRowCell(_grid, column, openEditor: action != KumikoSemanticActions.Focus,
                    toggle: action is KumikoSemanticActions.Activate or KumikoSemanticActions.Toggle);
            default:
                return false;
        }
    }
}
