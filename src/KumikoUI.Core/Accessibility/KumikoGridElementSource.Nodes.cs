using System.Globalization;
using KumikoUI.Core.Components;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Accessibility;

/// <summary>What each element is called, shows and offers. Texts that have to be composed are kept, so reading again is free.</summary>
public sealed partial class KumikoGridElementSource
{
    private const int MaxCachedGroupNames = 4096;
    private readonly Dictionary<GroupHeaderInfo, string> _groupNames = [];
    private readonly string?[] _percentTexts = new string?[101];
    private KumikoStrings? _textStrings;
    private CultureInfo? _textCulture;
    private string? _hint;
    private (int Rows, int Columns, CellPosition Cell) _hintFor;

    /// <inheritdoc/>
    public bool TryGetNode(in KumikoSemanticId id, out KumikoSemanticNode node)
    {
        var element = Resolve(id);
        if (element.Kind == ElementKind.None)
        {
            node = default;
            return false;
        }

        ForgetStaleTexts();
        node = element.Kind switch
        {
            ElementKind.Root => GridNode(id),
            ElementKind.HeaderRow => HeaderRowNode(id),
            ElementKind.Header => HeaderNode(id, element.Column),
            ElementKind.GroupPanel => GroupPanelNode(id),
            ElementKind.Chip => ChipNode(id, element.Index),
            ElementKind.LoadMore => LoadMoreNode(id),
            ElementKind.SummaryRow => SummaryRowNode(id, element.Row),
            ElementKind.SummaryCell => SummaryCellNode(id, element),
            ElementKind.Row => RowNode(id, element.Row),
            ElementKind.Cell when element.Column < 0 => GroupCellNode(id, element.Row),
            ElementKind.Cell => CellNode(id, element.Row, element.Column),
            ElementKind.CellButton => CellButtonNode(id, element),
            ElementKind.Editor => EditorNode(id, element),
            ElementKind.FilterRow => FilterRowNode(id),
            ElementKind.FilterCell => FilterCellNode(id, element.Column),
            ElementKind.NewRow => NewRowNode(id),
            ElementKind.NewRowButton => NewRowButtonNode(id),
            ElementKind.NewRowCell => NewRowCellNode(id, element.Column),
            ElementKind.FilterPanel => FilterPanelNode(id),
            ElementKind.FilterText => FilterTextNode(id),
            ElementKind.ClearFilters => ClearFiltersNode(id),
            ElementKind.Link => LinkNode(id, element.Row, element.Column),
            ElementKind.Popup => PopupNode(id, element.Component!),
            _ => ItemNode(id, element),
        };
        if (node.Id.IsEmpty) return false;
        if (_grid.ContentZoom is not 1f and var zoom) node = node with { Bounds = Zoomed(node.Bounds, zoom) };
        return true;
    }

    // ── Grid, headers, group panel ───────────────────────────────

    private KumikoSemanticNode GridNode(in KumikoSemanticId id)
    {
        var states = KumikoSemanticStates.Focusable;
        if (Selection.Mode != KumikoSelectionMode.None) states |= KumikoSemanticStates.Selectable;
        if (IsMultiSelect) states |= KumikoSemanticStates.MultiSelectable;
        if (_grid.EditSession.IsReadOnly) states |= KumikoSemanticStates.ReadOnly;
        if (Source.IncrementalLoaderOrNull?.RowKind == LoadMoreRowKind.Loading || _grid.Renderer.IsBusy) states |= KumikoSemanticStates.Busy;

        var actions = KumikoSemanticActions.None;
        if (Scroll.OffsetY < Scroll.MaxOffsetY) actions |= KumikoSemanticActions.ScrollForward;
        if (Scroll.OffsetY > 0) actions |= KumikoSemanticActions.ScrollBackward;
        return new KumikoSemanticNode
        {
            Id = id,
            Role = Source.IsGroupingActive || Source.IsTree ? KumikoSemanticRole.TreeGrid : KumikoSemanticRole.Grid,
            Name = _name ?? Strings.AccessibleGridName,
            Description = _description ?? Hint(),
            Bounds = new KumikoRect(0, 0, Scroll.ViewportWidth, Scroll.ViewportHeight + Scroll.PagerHeight),
            States = Gate(states),
            Actions = Gate(actions),
        };
    }

    private KumikoSemanticNode HeaderRowNode(in KumikoSemanticId id) => new()
    {
        Id = id,
        Parent = Root,
        Role = KumikoSemanticRole.HeaderRow,
        Bounds = HeaderRowBounds(),
        RowIndex = 0,
    };

    private KumikoSemanticNode HeaderNode(in KumikoSemanticId id, int index)
    {
        var column = Source.Columns[index];
        var states = KumikoSemanticStates.None;
        var actions = KumikoSemanticActions.ScrollIntoView;
        if (column.ColumnType == KumikoColumnType.Selection)
        {
            if (Selection.HasCheckAll)
            {
                states |= DrawnSemanticItem.CheckState(Selection.KnownCheckAllState);
                actions |= KumikoSemanticActions.Activate | KumikoSemanticActions.Toggle;
            }
        }
        else
        {
            actions |= KumikoSemanticActions.Activate;
            if (Input.AllowSorting && column.AllowSorting)
            {
                states |= KumikoSemanticStates.Sortable;
                actions |= KumikoSemanticActions.Sort;
            }
            if (Input.CanFilter(column))
            {
                states |= KumikoSemanticStates.Filterable;
                actions |= KumikoSemanticActions.OpenFilter;
            }
        }
        if (column.ActiveFilter is { IsActive: true }) states |= KumikoSemanticStates.Filtered;
        if (column.Pane != ColumnFreezeMode.None) states |= KumikoSemanticStates.Frozen;
        if (KumikoInputController.MoveTarget(Source, index, -1) >= 0) actions |= KumikoSemanticActions.MoveBackward;
        if (KumikoInputController.MoveTarget(Source, index, 1) >= 0) actions |= KumikoSemanticActions.MoveForward;
        if (KumikoHitTester.IsResizable(column))
        {
            if (column.Width < column.MaxWidth) actions |= KumikoSemanticActions.Grow;
            if (column.Width > column.MinWidth) actions |= KumikoSemanticActions.Shrink;
        }
        if (Input.IsColumnMenuEnabled) actions |= KumikoSemanticActions.ShowMenu;
        if (Input.AllowHeaderKeyboardNavigation)
        {
            states |= KumikoSemanticStates.Focusable;
            actions |= KumikoSemanticActions.Focus;
        }
        if (ReferenceEquals(Input.FocusedHeader, column)) states |= KumikoSemanticStates.Current;

        var bounds = CellBounds(index, HeaderRowBounds());
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = HeaderRowId,
            Role = KumikoSemanticRole.ColumnHeader,
            Name = column.AccessibleName ?? _grid.Renderer.AccessibleHeaderText(column, index, Style, bounds) ?? ColumnName(column),
            Description = column.ActiveFilter is { IsActive: true } ? Strings.AccessibleFiltered : null,
            Bounds = bounds,
            States = Gate(states, bounds),
            Actions = Gate(actions),
            RowIndex = 0,
            ColumnIndex = Source.GetDisplayIndex(column),
            SortDirection = column.SortDirection,
            SortOrder = column.SortOrder,
        };
    }

    private KumikoSemanticNode GroupPanelNode(in KumikoSemanticId id) => new()
    {
        Id = id,
        Parent = Root,
        Role = KumikoSemanticRole.Toolbar,
        Name = Strings.AccessibleGroupPanel,
        Bounds = Band(0, Style.GroupPanelHeight, 0, Scroll.ViewportHeight),
        Orientation = KumikoOrientation.Horizontal,
        ItemCount = Source.GroupDescriptions.Count,
    };

    private KumikoSemanticNode ChipNode(in KumikoSemanticId id, int index)
    {
        var group = Source.GroupDescriptions[index];
        var bounds = ChipBounds(index);
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = GroupPanelId,
            Role = KumikoSemanticRole.Button,
            Name = KumikoHitTester.ChipText(group, Source.Columns),
            Bounds = bounds,
            States = Gate(KumikoSemanticStates.None, bounds),
            Actions = Gate(KumikoSemanticActions.Activate | KumikoSemanticActions.Remove),
            PositionInSet = index + 1,
            SetSize = Source.GroupDescriptions.Count,
            SortDirection = group.GroupSortDirection,
        };
    }

    private KumikoSemanticNode LoadMoreNode(in KumikoSemanticId id)
    {
        var loader = Source.IncrementalLoaderOrNull!;
        var bounds = LoadMoreBounds(MeasureRows());
        bool failed = loader.RowKind == LoadMoreRowKind.Failed;
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = Root,
            Role = KumikoSemanticRole.Button,
            Name = loader.RowKind switch
            {
                LoadMoreRowKind.Loading => Strings.LoadMoreLoading,
                LoadMoreRowKind.Failed => Strings.LoadMoreRetry,
                _ => Strings.LoadMoreButton,
            },
            Description = failed ? loader.ErrorText ?? Strings.LoadMoreFailed : null,
            Bounds = bounds,
            States = Gate(loader.RowKind == LoadMoreRowKind.Loading ? KumikoSemanticStates.Busy : KumikoSemanticStates.None, bounds),
            Actions = Gate(KumikoInputController.CanLoadMore(Source) ? KumikoSemanticActions.Activate : KumikoSemanticActions.None),
        };
    }

    // ── Rows ─────────────────────────────────────────────────────

    private KumikoSemanticNode RowNode(in KumikoSemanticId id, int row)
    {
        var bounds = RowBounds(row, MeasureRows());
        var states = Source.IsFixedRow(row) ? KumikoSemanticStates.Frozen : KumikoSemanticStates.None;
        if (Selection.CurrentCell.IsValid && Selection.CurrentCell.Row == row) states |= KumikoSemanticStates.Current;

        if (Source.GetGroupHeaderInfo(row) is { } group)
        {
            Source.TryGetGroupPosition(row, out int position, out int setSize);
            return new KumikoSemanticNode
            {
                Id = id,
                Parent = Root,
                Role = KumikoSemanticRole.Row,
                Name = GroupName(group, row, bounds),
                Bounds = bounds,
                States = Gate(states | Expansion(group), bounds),
                Actions = Gate(GroupActions(group)),
                RowIndex = BodyStart + row,
                Level = group.Level + 1,
                PositionInSet = position,
                SetSize = setSize,
                ItemCount = group.ItemCount,
            };
        }

        if (!Source.IsRowLoaded(row))
        {
            return new KumikoSemanticNode
            {
                Id = id,
                Parent = Root,
                Role = KumikoSemanticRole.Row,
                Name = Strings.RowLoading,
                Bounds = bounds,
                States = Gate(states | KumikoSemanticStates.Busy, bounds),
                Actions = Gate(KumikoSemanticActions.Focus | KumikoSemanticActions.ScrollIntoView),
                RowIndex = BodyStart + row,
            };
        }

        int level = Source.IsGroupingActive ? Source.GroupDescriptions.Count + 1 : 0;
        if (Source.IsGroupSummaryRow(row))
        {
            return new KumikoSemanticNode
            {
                Id = id,
                Parent = Root,
                Role = KumikoSemanticRole.Row,
                Name = Source.GetGroupSummaryRow(row)?.Title,
                RoleDescription = Strings.AccessibleSummaryRow,
                Bounds = bounds,
                States = Gate(states, bounds),
                Actions = Gate(KumikoSemanticActions.ScrollIntoView),
                RowIndex = BodyStart + row,
                Level = level,
            };
        }

        var actions = KumikoSemanticActions.Focus | KumikoSemanticActions.ScrollIntoView;
        if (Selection.Mode != KumikoSelectionMode.None)
        {
            // A selected row that the rule rejects by now stays selected until RefreshSelectability: it can only be taken out
            if (Selection.IsRowSelected(row))
            {
                states |= KumikoSemanticStates.Selectable | KumikoSemanticStates.Selected;
                actions |= KumikoSemanticActions.RemoveFromSelection;
            }
            if (Selection.IsSelectableRow(row))
            {
                states |= KumikoSemanticStates.Selectable;
                actions |= KumikoSemanticActions.Select;
                if (IsMultiSelect && (states & KumikoSemanticStates.Selected) == 0) actions |= KumikoSemanticActions.AddToSelection;
            }
        }
        if (KumikoInputController.CanMoveRow(Source, Style, row, -1)) actions |= KumikoSemanticActions.MoveBackward;
        if (KumikoInputController.CanMoveRow(Source, Style, row, 1)) actions |= KumikoSemanticActions.MoveForward;
        if (Input.IsRowMenuEnabled) actions |= KumikoSemanticActions.ShowMenu;
        int place = 0, siblings = 0;
        if (Source.GetTreeNode(row) is { } treeNode)
        {
            level = treeNode.Level + 1;
            (place, siblings) = Source.GetTreePosition(treeNode);
            states |= Expansion(treeNode);
            actions |= ExpansionActions(treeNode);
        }
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = Root,
            Role = KumikoSemanticRole.Row,
            Name = RowName(row, !IsEmpty(bounds)),
            Description = Source.RowDetailsOrNull is { } details && details.ShowsPanel(Source.GetItem(row)) ? details.GetAccessibleText(Source.GetItem(row), Style) : null,
            Bounds = bounds,
            States = Gate(states, bounds),
            Actions = Gate(actions),
            RowIndex = BodyStart + row,
            Level = level,
            PositionInSet = place,
            SetSize = siblings,
        };
    }

    private KumikoSemanticNode SummaryRowNode(in KumikoSemanticId id, int band)
    {
        var bounds = SummaryBounds(band, MeasureRows());
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = Root,
            Role = KumikoSemanticRole.Row,
            Name = SummaryAt(band)!.Title,
            RoleDescription = Strings.AccessibleSummaryRow,
            Bounds = bounds,
            States = Gate(KumikoSemanticStates.None, bounds),
            RowIndex = SummaryRowIndex(band),
        };
    }

    // ── Cells ────────────────────────────────────────────────────

    private KumikoSemanticNode SummaryCellNode(in KumikoSemanticId id, in Element element)
    {
        var column = Source.Columns[element.Column];
        var bounds = CellBounds(element.Column, SummaryBounds(element.Row, MeasureRows()));
        return SummaryCell(id, SummaryRowId(element.Row), column, SummaryAt(element.Row),
            KumikoSummaryRowKind.Table, null, bounds, SummaryRowIndex(element.Row));
    }

    private KumikoSemanticNode SummaryCell(in KumikoSemanticId id, in KumikoSemanticId parent, KumikoColumn column,
        ComputedSummaryRow? summary, KumikoSummaryRowKind kind, GroupHeaderInfo? group, in KumikoRect bounds, int rowIndex) => new()
        {
            Id = id,
            Parent = parent,
            Role = KumikoSemanticRole.Cell,
            // The text holds the aggregate's label ("Sum: 12"), as drawn
            Value = summary is not null && summary.Values.TryGetValue(column.PropertyName, out string? text)
            ? _grid.Renderer.AccessibleSummaryText(summary, group, column, text, kind, Style, bounds) ?? text
            : null,
            Bounds = bounds,
            States = Gate(KumikoSemanticStates.ReadOnly | (column.Pane != ColumnFreezeMode.None ? KumikoSemanticStates.Frozen : 0), bounds),
            Actions = Gate(KumikoSemanticActions.ScrollIntoView),
            RowIndex = rowIndex,
            ColumnIndex = Source.GetDisplayIndex(column),
        };

    /// <summary>The one cell of a group header row.</summary>
    private KumikoSemanticNode GroupCellNode(in KumikoSemanticId id, int row)
    {
        var group = Source.GetGroupHeaderInfo(row)!;
        var bounds = RowBounds(row, MeasureRows());
        var states = Expansion(group) | KumikoSemanticStates.Focusable | KumikoSemanticStates.ReadOnly;
        if (Selection.CurrentCell.IsValid && Selection.CurrentCell.Row == row) states |= KumikoSemanticStates.Current;
        Source.TryGetGroupPosition(row, out int position, out int setSize);
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = RowId(row),
            Role = KumikoSemanticRole.Cell,
            Name = GroupName(group, row, bounds),
            Bounds = bounds,
            States = Gate(states, bounds),
            Actions = Gate(GroupActions(group)),
            RowIndex = BodyStart + row,
            ColumnIndex = 0,
            ColumnSpan = Math.Max(1, Source.DisplayColumns.Count),
            Level = group.Level + 1,
            PositionInSet = position,
            SetSize = setSize,
            ItemCount = group.ItemCount,
        };
    }

    private KumikoSemanticNode CellNode(in KumikoSemanticId id, int row, int index)
    {
        var column = Source.Columns[index];
        var bounds = CellBounds(index, CellRowBounds(row, MeasureRows()));
        if (!Source.IsRowLoaded(row))
        {
            return new KumikoSemanticNode
            {
                Id = id,
                Parent = RowId(row),
                Role = KumikoSemanticRole.Cell,
                Value = Strings.RowLoading,
                Bounds = bounds,
                States = Gate(KumikoSemanticStates.Focusable | KumikoSemanticStates.ReadOnly | KumikoSemanticStates.Busy |
                              (Selection.CurrentCell == new CellPosition(row, index) ? KumikoSemanticStates.Current : KumikoSemanticStates.None), bounds),
                Actions = Gate(KumikoSemanticActions.Focus | KumikoSemanticActions.ScrollIntoView),
                RowIndex = BodyStart + row,
                ColumnIndex = Source.GetDisplayIndex(column),
            };
        }
        if (Source.IsGroupSummaryRow(row))
            return SummaryCell(id, RowId(row), column, Source.GetGroupSummaryRow(row), KumikoSummaryRowKind.Group,
                Source.GetGroupOfSummaryRow(row), bounds, BodyStart + row);

        bool selectionColumn = column.ColumnType == KumikoColumnType.Selection;
        var position = new CellPosition(row, index);
        var states = KumikoSemanticStates.Focusable;
        var actions = KumikoSemanticActions.Focus | KumikoSemanticActions.ScrollIntoView;
        if (!selectionColumn) actions |= KumikoSemanticActions.Activate;
        if (column.Pane != ColumnFreezeMode.None || Source.IsFixedRow(row)) states |= KumikoSemanticStates.Frozen;
        if (Selection.SelectsCells ? Selection.IsCellSelected(row, index) : Selection.IsRowSelected(row)) states |= KumikoSemanticStates.Selected;
        int level = 0;
        if (Source.GetTreeNode(row) is { } treeNode && ReferenceEquals(column, Source.TreeExpanderColumn))
        {
            level = treeNode.Level + 1;
            states |= Expansion(treeNode);
            actions |= ExpansionActions(treeNode);
        }
        if (Selection.CurrentCell == position) states |= KumikoSemanticStates.Current;
        if (Input.IsRowMenuEnabled) actions |= KumikoSemanticActions.ShowMenu;

        string? name = null, value = null, description = null;
        if (selectionColumn)
        {
            name = Strings.SelectRow;
            bool selected = Selection.IsRowSelected(row);
            states |= DrawnSemanticItem.CheckState(selected);
            if (Selection.Mode != KumikoSelectionMode.None)
            {
                // The box is drawn disabled on a row that cannot be selected
                if (selected || Selection.IsSelectableRow(row)) actions |= KumikoSemanticActions.Activate | KumikoSemanticActions.Toggle;
                else states |= KumikoSemanticStates.Disabled;
            }
        }
        else
        {
            value = CellText(row, column, !IsEmpty(bounds), out object? raw);
            if (column.ColumnType == KumikoColumnType.Boolean && column.CustomCellRenderer is null)
            {
                value = null; // said by the state
                states |= DrawnSemanticItem.CheckState(raw as bool?);
                if (Input.CanToggleCell(Source, row, index))
                {
                    states |= KumikoSemanticStates.Editable;
                    actions |= KumikoSemanticActions.Toggle;
                }
                else states |= KumikoSemanticStates.ReadOnly;
            }
            else if (Input.CanEditCell(Source, row, index))
            {
                states |= KumikoSemanticStates.Editable;
                actions |= KumikoSemanticActions.BeginEdit | KumikoSemanticActions.SetValue;
            }
            else states |= KumikoSemanticStates.ReadOnly;
        }

        var edit = _grid.EditSession;
        if (edit.IsEditing && edit.EditCell == position)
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
            Parent = RowId(row),
            Role = KumikoSemanticRole.Cell,
            Name = name,
            Value = value,
            Description = description,
            Bounds = bounds,
            States = Gate(states, bounds),
            Actions = Gate(actions),
            RowIndex = BodyStart + row,
            ColumnIndex = Source.GetDisplayIndex(column),
            Level = level,
        };
    }

    private KumikoSemanticNode CellButtonNode(in KumikoSemanticId id, in Element element)
    {
        var column = Source.Columns[element.Column];
        var cell = KumikoInputController.ActionButtonsOf(column)!;
        var button = cell.Buttons[element.Index];
        var bounds = ButtonBounds(element, cell);
        bool enabled = ActionButtonPainter.IsEnabled(button, Source.GetCellValue(element.Row, column));
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = CellId(element.Row, column),
            Role = KumikoSemanticRole.Button,
            Name = button.Label,
            Bounds = bounds,
            States = Gate(enabled ? KumikoSemanticStates.None : KumikoSemanticStates.Disabled, bounds),
            Actions = Gate(enabled ? KumikoSemanticActions.Activate | KumikoSemanticActions.ScrollIntoView : KumikoSemanticActions.ScrollIntoView),
            PositionInSet = element.Index + 1,
            SetSize = cell.Buttons.Count,
        };
    }

    // ── Editor and popups ────────────────────────────────────────

    private KumikoSemanticNode EditorNode(in KumikoSemanticId id, in Element element)
    {
        var editor = element.Component!;
        var column = Source.Columns[element.Column];
        var edit = _grid.EditSession;
        var states = KumikoSemanticStates.Focusable | KumikoSemanticStates.Editing | KumikoSemanticStates.Editable;
        var actions = KumikoSemanticActions.SetValue | KumikoSemanticActions.CommitEdit | KumikoSemanticActions.CancelEdit;
        var range = default(KumikoSemanticRange);
        string? value;
        switch (editor)
        {
            case DrawnComboBox combo:
                value = combo.SelectedItem?.DisplayText;
                states |= combo.IsDropdownOpen ? KumikoSemanticStates.Expanded : KumikoSemanticStates.Collapsed;
                actions |= combo.IsDropdownOpen ? KumikoSemanticActions.Collapse : KumikoSemanticActions.Expand;
                break;
            case DrawnDatePicker picker:
                value = picker.SelectedDate is { } date ? Source.FormatCellValue(date, column) : null;
                states |= picker.IsCalendarOpen ? KumikoSemanticStates.Expanded : KumikoSemanticStates.Collapsed;
                actions |= picker.IsCalendarOpen ? KumikoSemanticActions.Collapse : KumikoSemanticActions.Expand;
                break;
            case DrawnNumericUpDown numeric:
                value = numeric.Value.ToString(Source.Comparer.Culture);
                range = new KumikoSemanticRange(numeric.Minimum, numeric.Maximum, numeric.Value, numeric.Step);
                actions |= KumikoSemanticActions.Increment | KumikoSemanticActions.Decrement;
                break;
            case DrawnTimePicker time:
                value = time.HasTime ? (DateTime.Today + time.TimeOfDay).ToString("t", Source.Comparer.Culture) : null;
                actions = actions & ~KumikoSemanticActions.SetValue | KumikoSemanticActions.Increment | KumikoSemanticActions.Decrement;
                break;
            case DrawnScrollPicker picker:
                value = picker.SelectedIndex >= 0 && picker.SelectedIndex < picker.Items.Count ? picker.Items[picker.SelectedIndex] : null;
                actions |= KumikoSemanticActions.Increment | KumikoSemanticActions.Decrement;
                break;
            case ITextInputSession text:
                value = text.Text;
                break;
            default: // an app's own editor: its value is not known here, only that it is open
                value = element.Row >= 0 ? Source.GetCellDisplayText(element.Row, column) : null;
                actions &= ~KumikoSemanticActions.SetValue;
                break;
        }

        string? description = null;
        if (edit.CurrentValidation is { IsValid: false } invalid)
        {
            states |= KumikoSemanticStates.Invalid;
            description = invalid.ErrorMessage ?? Strings.AccessibleInvalid;
        }
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = element.Row >= 0 ? CellId(element.Row, column) : NewRowCellId(column),
            Role = id.Role,
            Name = ColumnName(column),
            Value = value,
            Description = description,
            Bounds = editor.Bounds,
            States = Gate(states, editor.Bounds),
            Actions = Gate(actions),
            Range = range,
            LabeledBy = HeaderRows > 0 ? HeaderId(column) : default,
        };
    }

    private KumikoSemanticNode PopupNode(in KumikoSemanticId id, DrawnComponent popup)
    {
        var drawn = popup as IDrawnSemantics;
        bool modal = popup is not (DrawnSearchPanel or DrawnColumnChooser or DrawnPager);
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = Root,
            Role = id.Role,
            Name = drawn?.SemanticName,
            Bounds = popup.Bounds,
            States = KumikoSemanticStates.Focusable | (modal ? KumikoSemanticStates.Modal : KumikoSemanticStates.None),
            Actions = popup is DrawnPager ? KumikoSemanticActions.None : KumikoSemanticActions.CancelEdit,
            ItemCount = drawn?.SemanticItemCount ?? 0,
        };
    }

    private KumikoSemanticNode ItemNode(in KumikoSemanticId id, in Element element)
    {
        // The item under this number may have become another kind (a page of the filter popup): that is another element
        if (element.Component is not IDrawnSemantics drawn || !drawn.TryGetSemanticItem(element.Index, out var item) || item.Role != id.Role)
            return default;
        var states = item.States;
        if (IsEmpty(item.Bounds)) states |= KumikoSemanticStates.Offscreen;
        if (drawn.FocusedSemanticItem == element.Index) states |= KumikoSemanticStates.Current;
        return new KumikoSemanticNode
        {
            Id = id,
            Parent = OverlayId(element.Component, -1),
            Role = item.Role,
            Name = item.Name,
            Value = item.Value,
            Bounds = item.Bounds,
            States = states,
            Actions = item.Actions,
            PositionInSet = item.PositionInSet,
            SetSize = item.SetSize,
        };
    }

    // ── Texts and states ─────────────────────────────────────────

    private bool IsMultiSelect => Selection.Mode is KumikoSelectionMode.Multiple or KumikoSelectionMode.Extended;

    private KumikoSemanticStates Gate(KumikoSemanticStates states) =>
        Input.IsEnabled ? states : states & ~KumikoSemanticStates.Focusable | KumikoSemanticStates.Disabled;

    private KumikoSemanticStates Gate(KumikoSemanticStates states, in KumikoRect bounds) =>
        Gate(IsEmpty(bounds) ? states | KumikoSemanticStates.Offscreen : states);

    private KumikoSemanticActions Gate(KumikoSemanticActions actions) => Input.IsEnabled ? actions : KumikoSemanticActions.None;

    private static KumikoSemanticStates Expansion(GroupHeaderInfo group) =>
        group.IsExpanded ? KumikoSemanticStates.Expanded : KumikoSemanticStates.Collapsed;

    private static KumikoSemanticStates Expansion(Hierarchy.KumikoHierarchyNode node) =>
        !node.HasChildren ? KumikoSemanticStates.None : node.IsExpanded ? KumikoSemanticStates.Expanded : KumikoSemanticStates.Collapsed;

    private static KumikoSemanticActions ExpansionActions(Hierarchy.KumikoHierarchyNode node) =>
        !node.HasChildren ? KumikoSemanticActions.None : node.IsExpanded ? KumikoSemanticActions.Collapse : KumikoSemanticActions.Expand;

    private static KumikoSemanticActions GroupActions(GroupHeaderInfo group) =>
        KumikoSemanticActions.Activate | KumikoSemanticActions.Focus | KumikoSemanticActions.ScrollIntoView |
        (group.IsExpanded ? KumikoSemanticActions.Collapse : KumikoSemanticActions.Expand);

    private string ColumnName(KumikoColumn column) =>
        column.AccessibleName ??
        (column.ColumnType == KumikoColumnType.Selection && string.IsNullOrWhiteSpace(column.Header)
            ? Strings.SelectAllRows
            : KumikoAnnouncements.ColumnLabel(Strings, column, Math.Max(0, Source.GetDisplayIndex(column))));

    private string? RowName(int row, bool visible)
    {
        var shown = Source.DisplayColumns;
        for (int i = 0; i < shown.Count; i++) // by index: the enumerator of an interface allocates
            if (shown[i].ColumnType != KumikoColumnType.Selection) return CellText(row, shown[i], visible, out _);
        return null;
    }

    /// <summary>
    /// What a data cell says. A row on screen reads the text the frame drew, and so does the current row, which is always
    /// realized; another row is formatted on demand, so it does not push a visible cell out of that cache.
    /// </summary>
    private string? CellText(int row, KumikoColumn column, bool visible, out object? value)
    {
        string text;
        if (visible || row == Selection.CurrentCell.Row)
        {
            text = Source.GetCachedCellText(row, Source.GetItem(row), column, out value);
        }
        else
        {
            value = Source.GetCellValue(row, column);
            text = Source.FormatCellValue(value, column);
        }

        var renderer = column.CustomCellRenderer;
        if (renderer?.GetAccessibleText(value, column) is { } own) return own;
        return column.ColumnType == KumikoColumnType.ProgressBar && renderer is null && TryGetPercent(value, column, out int percent)
            ? _percentTexts[percent] ??= string.Format(Source.Comparer.Culture, Strings.AccessibleProgress, percent)
            : text;
    }

    private static bool TryGetPercent(object? value, KumikoColumn column, out int percent)
    {
        percent = 0;
        double range = column.ProgressMaximum - column.ProgressMinimum;
        if (value is not IConvertible number || value is string || range <= 0) return false;
        double fraction;
        try
        {
            fraction = (number.ToDouble(CultureInfo.InvariantCulture) - column.ProgressMinimum) / range;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            return false;
        }
        if (double.IsNaN(fraction)) return false;
        percent = (int)Math.Round(Math.Clamp(fraction, 0, 1) * 100);
        return true;
    }

    private string GroupName(GroupHeaderInfo group, int row, in KumikoRect bounds)
    {
        if (_grid.Renderer.AccessibleGroupText(Source, group, row, IsPinned(row, out _), Style, bounds) is { } own) return own;
        if (_groupNames.TryGetValue(group, out string? name)) return name;
        name = string.Format(Source.Comparer.Culture, Strings.AccessibleGroupHeader, group.HeaderText, group.DisplayText, group.ItemCount);
        if (!string.IsNullOrEmpty(group.CaptionText)) name = $"{name}, {group.CaptionText}";
        if (_groupNames.Count >= MaxCachedGroupNames) _groupNames.Clear();
        return _groupNames[group] = name;
    }

    private string Hint()
    {
        var current = Selection.CurrentCell;
        if (current.IsValid)
        {
            int display = current.Column < Source.Columns.Count ? Source.GetDisplayIndex(Source.Columns[current.Column]) : -1;
            current = display >= 0 ? new CellPosition(current.Row, display) : CellPosition.Invalid;
        }
        var now = (Source.RowCount, Source.DisplayColumns.Count, current);
        if (_hint is not null && _hintFor == now) return _hint;
        _hintFor = now;
        return _hint = KumikoAnnouncements.GridHint(Strings, now.RowCount, now.Count, current);
    }

    private void ForgetStaleTexts()
    {
        var culture = Source.Comparer.Culture;
        if (ReferenceEquals(_textStrings, Strings) && ReferenceEquals(_textCulture, culture)) return;
        _textStrings = Strings;
        _textCulture = culture;
        _groupNames.Clear();
        Array.Clear(_percentTexts);
        _hint = null;
    }
}
