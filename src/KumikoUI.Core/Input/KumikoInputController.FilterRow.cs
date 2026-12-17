using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

// The filter row (#343): its keyboard focus, the editor open in one of its cells, and applying what the user types.
// What a cell shows and which filter its text stands for are in Components/FilterRowCells.cs; the drawing is in
// KumikoRenderer.FilterRow.cs.
public sealed partial class KumikoInputController
{
    /// <summary>The default <see cref="FilterRowDelay"/>.</summary>
    internal static readonly TimeSpan DefaultFilterRowDelay = TimeSpan.FromMilliseconds(300);

    private readonly PaintMemo _filterRowPaints = new();

    private KumikoColumn? _filterRowColumn;          // the cell with the keyboard
    private DrawnComponent? _filterRowEditor;        // the editor open in it
    private FilterRowCellKind _filterRowKind;
    private object? _filterRowOperator;              // the operator the editor's value is applied with
    private FilterDescription? _filterBeforeRowEdit; // what Escape goes back to
    private bool _filterRowEdited;                   // the user changed the editor's value
    private int _filterRowGeneration;
    private string? _filterRowError;
    private bool _filterRowEditorCaptured;           // a press that began in the editor
    private bool _filterRowSwallowPress;             // the rest of a press whose start changed the rows under it
    private int _filterRowAnnouncement;

    /// <summary>
    /// How long the filter row (<see cref="KumikoStyle.ShowFilterRow"/>) waits after the last keystroke before it
    /// filters the rows; Enter filters at once. <see cref="TimeSpan.Zero"/> filters on every keystroke. The delay needs a
    /// <see cref="SynchronizationContext"/> to come back on; without one the row filters at once. Default: 300 ms.
    /// </summary>
    public TimeSpan FilterRowDelay { get; set; } = DefaultFilterRowDelay;

    /// <summary>Raised when a filter row editor opens or closes (hosts resync text input and the caret).</summary>
    internal event EventHandler? FilterRowStateChanged;

    /// <summary>The column whose filter row cell has the keyboard, or null while the rows have it.</summary>
    internal KumikoColumn? FilterRowColumn => _filterRowColumn;

    /// <summary>The editor open in the filter row, or null.</summary>
    internal DrawnComponent? FilterRowEditor => _filterRowEditor;

    /// <summary>Whether an editor is open in the filter row.</summary>
    internal bool IsFilterRowEditing => _filterRowEditor != null;

    /// <summary>Whether the open editor shows an error, and its message.</summary>
    internal string? FilterRowError => _filterRowError;

    private ITextInputSession? FilterRowTextInput => _filterRowEditor as ITextInputSession;

    // ── Focus ────────────────────────────────────────────────────

    /// <summary>
    /// Gives the keyboard to the filter row cell of <paramref name="column"/>, or of the first column with a filter
    /// cell, scrolled into view. False when the row is not shown or has no such cell.
    /// </summary>
    internal bool FocusFilterRow(KumikoColumn? column, ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        if (!style.ShowFilterRow || !_isEnabled) return false;
        if (column == null || !HasFilterCell(column, dataSource)) column = NextFilterCell(null, 1, dataSource);
        if (column == null) return false;
        if (!ReferenceEquals(column, _filterRowColumn)) EndFilterRowEdit(apply: true, dataSource);

        _filterRowColumn = column;
        (_focusedHeader, _focusedChip) = (null, null);
        ReportFocusArea(); // KumikoInputController.HeaderFocus.cs
        _animations.StopAll(); // a column sliding in would leave the cell behind
        scroll.ScrollTo(KumikoScroller.GetColumnOffsetX(dataSource.Columns, style, scroll, IndexOfColumn(dataSource, column)), scroll.OffsetY);
        AnnounceFilterRowCell(column, dataSource);
        Redraw();
        return true;
    }

    /// <summary>Takes the keyboard from the filter row, applying an open edit (or dropping it).</summary>
    internal void LeaveFilterRow(KumikoSource? dataSource, bool apply = true)
    {
        if (_filterRowColumn == null && _filterRowEditor == null) return;
        EndFilterRowEdit(apply, dataSource);
        _filterRowColumn = null;
        ReportFocusArea();
        Redraw();
    }

    private bool HasFilterCell(KumikoColumn column, KumikoSource dataSource) =>
        dataSource.GetDisplayIndex(column) >= 0 && FilterRowCells.KindOf(column, AllowFiltering) != FilterRowCellKind.None;

    /// <summary>The next column with a filter cell in on-screen order, after (or before) <paramref name="from"/>; from the end when null.</summary>
    private KumikoColumn? NextFilterCell(KumikoColumn? from, int direction, KumikoSource dataSource)
    {
        var columns = dataSource.DisplayColumns;
        int start = from == null ? (direction > 0 ? -1 : columns.Count) : dataSource.GetDisplayIndex(from);
        for (int d = start + direction; d >= 0 && d < columns.Count; d += direction)
            if (FilterRowCells.KindOf(columns[d], AllowFiltering) != FilterRowCellKind.None) return columns[d];
        return null;
    }

    // ── Editing ──────────────────────────────────────────────────

    /// <summary>
    /// Opens the editor of the cell of <paramref name="column"/>: its text box, date picker or drop-down, holding the
    /// column's filter when the cell can edit it and empty otherwise. Boolean cells have none (they toggle).
    /// </summary>
    internal bool BeginFilterRowEdit(KumikoColumn column, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        var kind = FilterRowCells.KindOf(column, AllowFiltering);
        if (kind is FilterRowCellKind.None or FilterRowCellKind.Boolean || !style.ShowFilterRow) return false;
        if (!CommitEditBeforeViewChange(dataSource, selection)) return false;
        object? op = null;
        if (FilterRowCells.HasOperator(kind) && (op = FilterRowCells.ValueOperator(column)) == null) return false;
        if (!FocusFilterRow(column, scroll, style, dataSource)) return false;
        EndFilterRowEdit(apply: true, dataSource);

        var filter = FilterRowCells.ActiveFilter(column);
        var condition = filter != null && FilterRowCells.IsEditable(filter) &&
            FilterConditionTypes.NeedsValue(FilterRowCells.OperatorOf(column, filter.Condition1!)) ? filter.Condition1 : null;
        var editor = CreateFilterRowEditor(column, kind, filter, condition, dataSource);
        CellEditorFactory.ApplyThemeToEditor(editor, style);
        CellEditorFactory.ApplyFontToEditor(editor, style.CellFont);

        _filterRowEditor = editor;
        _filterRowKind = kind;
        _filterRowOperator = op;
        _filterBeforeRowEdit = column.ActiveFilter;
        _filterRowEdited = false;
        _filterRowError = null;

        editor.StartTrackingChanges();
        editor.RedrawRequested += (_, _) => Redraw();
        if (editor is DrawnTextBox box)
        {
            box.TextChanged += (_, _) => OnFilterRowTextChanged(box, dataSource);
            box.CopyRequested += OnEditorCopyRequested;
            box.PasteRequested += (_, e) =>
                ReadClipboardForPaste(e, box, static (b, text) => b.PasteText(text), static b => b);
        }
        else
        {
            editor.ValueChanged += (_, _) => _filterRowEdited = true;
            // Picked a day or a value: filter, and give the keyboard back to the cell
            editor.EditCompleted += (_, _) =>
            {
                if (ReferenceEquals(editor, _filterRowEditor) && ApplyFilterRowEditor(dataSource))
                    EndFilterRowEdit(apply: false, dataSource);
            };
        }

        PlaceFilterRowEditor(scroll, style, dataSource);
        if (_searchPanel is { IsFocused: true } panel)
        {
            panel.IsFocused = false;
            SearchPanelStateChanged?.Invoke(this, EventArgs.Empty);
        }
        editor.IsFocused = true;
        KeyboardFocusRequested?.Invoke(this, EventArgs.Empty);
        FilterRowStateChanged?.Invoke(this, EventArgs.Empty);
        Redraw();
        return true;
    }

    private static DrawnComponent CreateFilterRowEditor(KumikoColumn column, FilterRowCellKind kind,
        FilterDescription? filter, FilterCondition? condition, KumikoSource dataSource)
    {
        switch (kind)
        {
            case FilterRowCellKind.Date:
                var picker = new DrawnDatePicker { Culture = dataSource.Comparer.Culture };
                if (condition?.Value is { } value)
                {
                    DateTime? date = value switch
                    {
                        DateTime d => d,
                        DateTimeOffset d => d.DateTime,
                        DateOnly d => d.ToDateTime(TimeOnly.MinValue),
                        _ => null,
                    };
                    if (date != null) picker.SelectedDate = date;
                }
                return picker;

            case FilterRowCellKind.Choice:
                var combo = new DrawnComboBox
                {
                    IsFilterable = true, Comparer = dataSource.Comparer, Strings = dataSource.Strings,
                    Placeholder = dataSource.Strings.FilterRowPlaceholder,
                };
                foreach (var entry in dataSource.GetFilterValues(column)) combo.AddItem(entry.DisplayText, entry.Value);
                if (filter is { Condition1: null, SelectedValues: { Count: 1 } selected }) combo.SetSelectedValue(selected.First());
                return combo;

            default:
                return new DrawnTextBox { Text = condition == null ? string.Empty : FilterRowCells.ValueText(column, condition.Value, dataSource) };
        }
    }

    private void OnFilterRowTextChanged(DrawnTextBox box, KumikoSource dataSource)
    {
        if (!ReferenceEquals(box, _filterRowEditor)) return;
        _filterRowEdited = true;
        SetFilterRowError(null);
        // A date or a time is only complete when the user says so: "1/2" is a date on the way to "1/24"
        if (_filterRowKind == FilterRowCellKind.DateText) return;

        int generation = ++_filterRowGeneration;
        var context = SynchronizationContext.Current;
        if (FilterRowDelay <= TimeSpan.Zero || context == null)
        {
            ApplyFilterRowText(box, dataSource);
            return;
        }
        Task.Delay(ToMilliseconds(FilterRowDelay)).ContinueWith(
            _ => context.Post(_ =>
            {
                if (generation == _filterRowGeneration && ReferenceEquals(box, _filterRowEditor))
                    ApplyFilterRowText(box, dataSource);
            }, null),
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    /// <summary>
    /// The delay passed: filter by the text if it is a value. A number half typed leaves the filter as it is, without an
    /// error. Text an input method is still composing counts, as in the search panel: soft keyboards compose every word.
    /// </summary>
    private void ApplyFilterRowText(DrawnTextBox box, KumikoSource dataSource)
    {
        if (_filterRowColumn is { } column &&
            FilterRowCells.TryParse(column, _filterRowKind, _filterRowOperator!, box.Text, dataSource, out var condition, out _))
            SetRowCondition(column, condition, dataSource);
        Redraw();
    }

    /// <summary>
    /// Filters by what the editor holds, now. False when it is not a value: the editor then shows why and the filter
    /// stays as it was. An editor the user did not change changes nothing.
    /// </summary>
    private bool ApplyFilterRowEditor(KumikoSource dataSource)
    {
        if (_filterRowEditor is not { } editor || _filterRowColumn is not { } column) return true;
        _filterRowGeneration++;
        if (editor is DrawnTextBox { Composition: not null } composing) composing.CommitComposition();
        bool dateTyped = editor is DrawnDatePicker && ((IValueEditor)editor).IsDirty;
        if (!_filterRowEdited && !dateTyped) return true;

        switch (editor)
        {
            case DrawnTextBox box:
                if (!FilterRowCells.TryParse(column, _filterRowKind, _filterRowOperator!, box.Text, dataSource, out var condition, out var error))
                {
                    SetFilterRowError(error);
                    return false;
                }
                SetRowCondition(column, condition, dataSource);
                break;

            case DrawnDatePicker picker:
                var value = ((IValueEditor)picker).Value;
                if (value is not null and not DateTime)
                {
                    SetFilterRowError(dataSource.Strings.EnterDate);
                    return false;
                }
                SetRowCondition(column, value is DateTime date ? FilterConditionTypes.Create(_filterRowOperator!, date.Date) : null, dataSource);
                break;

            case DrawnComboBox combo:
                if (combo.SelectedItem != null) SetRowValue(column, combo.SelectedValue as string ?? string.Empty, dataSource);
                break;
        }
        _filterRowEdited = false;
        return true;
    }

    private void SetFilterRowError(string? message)
    {
        _filterRowError = message;
        if (_filterRowEditor is DrawnTextBox box) box.Validation = message == null ? ValidationState.None : ValidationState.Error;
        if (message != null) Announce(message);
    }

    /// <summary>
    /// Closes the editor, after filtering by what it holds when <paramref name="apply"/>; text that is not a value is
    /// dropped then. The cell keeps the keyboard.
    /// </summary>
    private void EndFilterRowEdit(bool apply, KumikoSource? dataSource)
    {
        if (_filterRowEditor is not { } editor) return;
        if (apply && dataSource != null) ApplyFilterRowEditor(dataSource);
        _filterRowGeneration++;
        _filterRowEditor = null;
        _filterRowEdited = false;
        _filterRowEditorCaptured = false;
        _filterRowError = null;
        _filterBeforeRowEdit = null;
        editor.IsFocused = false;
        FilterRowStateChanged?.Invoke(this, EventArgs.Empty);
        Redraw();
    }

    /// <summary>Closes the editor and puts back the filter the column had when it opened.</summary>
    private void RevertFilterRowEdit(KumikoSource dataSource)
    {
        var before = _filterBeforeRowEdit;
        var column = _filterRowColumn;
        EndFilterRowEdit(apply: false, dataSource);
        if (column != null && !ReferenceEquals(column.ActiveFilter, before)) SetRowFilter(column, before, dataSource);
    }

    // ── Filters ──────────────────────────────────────────────────

    private void SetRowCondition(KumikoColumn column, FilterCondition? condition, KumikoSource dataSource)
    {
        if (condition == null)
        {
            SetRowFilter(column, null, dataSource);
            return;
        }

        var op = FilterRowCells.OperatorOf(column, condition);
        if (FilterRowCells.ActiveFilter(column) is { } current && FilterRowCells.IsEditable(current) &&
            Equals(FilterRowCells.OperatorOf(column, current.Condition1!), op) && Equals(current.Condition1!.Value, condition.Value))
            return; // nothing to rebuild
        (column.FilterRowState ??= new FilterRowCellState()).PickedOperator = op;
        SetRowFilter(column, new FilterDescription(column) { Condition1 = condition }, dataSource);
    }

    private void SetRowValue(KumikoColumn column, string displayValue, KumikoSource dataSource)
    {
        if (FilterRowCells.ActiveFilter(column) is { Condition1: null, SelectedValues: { Count: 1 } selected } current &&
            current.PredefinedFilterNames is not { Count: > 0 } && selected.Contains(displayValue)) return;
        SetRowFilter(column, new FilterDescription(column) { SelectedValues = new HashSet<string> { displayValue } }, dataSource);
    }

    private void SetRowFilter(KumikoColumn column, FilterDescription? filter, KumikoSource dataSource)
    {
        if (ReferenceEquals(column.ActiveFilter, filter)) return;
        dataSource.SetColumnFilter(column, filter);
        if (ReferenceEquals(column.ActiveFilter, filter)) AnnounceFilterChange(column, dataSource); // else canceled
        Redraw();
    }

    private void ToggleBooleanFilter(KumikoColumn column, KumikoSource dataSource)
    {
        // No filter, checked rows, unchecked rows, no filter
        bool? keeps = FilterRowCells.BooleanFilter(column, dataSource);
        if (keeps == false) SetRowFilter(column, null, dataSource);
        else SetRowValue(column, dataSource.FormatCellValue(keeps == null, column), dataSource);
    }

    /// <summary>Uses <paramref name="op"/> in a cell: filters again with it, or opens the editor when there is no value yet.</summary>
    private void PickFilterRowOperator(KumikoColumn column, object op, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        var filter = FilterRowCells.ActiveFilter(column);
        object? value = filter != null && FilterRowCells.IsEditable(filter) ? filter.Condition1!.Value : null;
        (column.FilterRowState ??= new FilterRowCellState()).PickedOperator = op;
        if (!FilterConditionTypes.NeedsValue(op))
            SetRowCondition(column, FilterConditionTypes.Create(op, null), dataSource);
        else if (value != null)
            SetRowCondition(column, FilterConditionTypes.Create(op, value), dataSource);
        else
        {
            // An "is empty" filter, or a value list, has no value to keep: it goes, and the new value is typed
            if (filter != null) SetRowFilter(column, null, dataSource);
            BeginFilterRowEdit(column, scroll, selection, style, dataSource);
        }
        Redraw();
    }

    /// <summary>The menu of a cell's operators, below the cell.</summary>
    private bool OpenFilterRowOperatorMenu(KumikoColumn column, KumikoPointerDeviceType device, bool highlightFirst,
        ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (!FilterRowCells.HasOperator(FilterRowCells.KindOf(column, AllowFiltering))) return false;
        EnsurePopupRedrawWired();
        var strings = dataSource.Strings;
        var current = FilterRowCells.CurrentOperator(column);
        var menu = new DrawnMenu
        {
            ItemHeight = device == KumikoPointerDeviceType.Touch ? DrawnMenu.TouchItemHeight : DrawnMenu.DefaultItemHeight,
        };
        menu.ApplyTheme(style);
        foreach (var op in FilterRowCells.Operators(column))
        {
            menu.Items.Add(new DrawnMenuItem($"filter-{op}", strings.FilterOperatorLabel(op),
                () => PickFilterRowOperator(column, op, scroll, selection, style, dataSource))
            {
                IsChecked = Equals(op, current) ? true : null,
            });
        }

        if (_popupManager.HasActivePopups) _popupManager.CloseAll();
        if (!_columnMenuClosedWired)
        {
            _popupManager.PopupClosed += OnColumnMenuPopupClosed; // closes any DrawnMenu
            _columnMenuClosedWired = true;
        }
        menu.RedrawRequested += (_, _) => Redraw();
        menu.CloseRequested += m => _popupManager.Close(m);

        KumikoRect Anchor()
        {
            var viewport = new KumikoRect(0, 0, scroll.ViewportWidth, scroll.ViewportHeight);
            _popupManager.Viewport = viewport;
            var bands = KumikoGridGeometry.Compute(style, dataSource);
            var anchor = new KumikoRect(HeaderScreenX(column, scroll, dataSource, style), bands.ViewportHeaderBottom, column.Width, 0);
            menu.MaxHeight = PopupLayout.RoomFor(anchor, viewport) - ColumnMenuViewportMargin;
            return anchor;
        }

        _popupManager.Show(menu, Anchor, PopupPlacement.Below);
        if (highlightFirst) menu.HighlightFirst();
        Announce(KumikoAnnouncements.MenuOpened(strings,
            KumikoAnnouncements.FilterOperatorMenuName(strings, column, DisplayIndexOrIndex(dataSource, IndexOfColumn(dataSource, column))),
            menu.SelectableCount));
        if (highlightFirst && menu.HighlightedIndex >= 0)
            Announce(KumikoAnnouncements.MenuItem(strings, menu.Items[menu.HighlightedIndex]));
        menu.KeyboardHighlightChanged += entry => Announce(KumikoAnnouncements.MenuItem(strings, entry));
        Redraw();
        return true;
    }

    // ── Screen reader ────────────────────────────────────────────

    private void AnnounceFilterRowCell(KumikoColumn column, KumikoSource dataSource) =>
        Announce(KumikoAnnouncements.FilterRowCell(dataSource.Strings, column,
            DisplayIndexOrIndex(dataSource, IndexOfColumn(dataSource, column)), DescribeFilter(column, dataSource)));

    /// <summary>The filter in words: the operator with the value, or the summary the cell shows. Null without one.</summary>
    private static string? DescribeFilter(KumikoColumn column, KumikoSource dataSource)
    {
        if (FilterRowCells.ActiveFilter(column) is not { } filter) return null;
        string text = FilterRowCells.DisplayText(column, dataSource);
        if (!FilterRowCells.IsEditable(filter)) return text;
        var op = FilterRowCells.OperatorOf(column, filter.Condition1!);
        return op == null || !FilterConditionTypes.NeedsValue(op) ? text : $"{dataSource.Strings.FilterOperatorLabel(op)} {text}";
    }

    /// <summary>Announces the filter with the number of rows left, once a rebuild in the background has finished.</summary>
    private void AnnounceFilterChange(KumikoColumn column, KumikoSource dataSource)
    {
        int announcement = ++_filterRowAnnouncement;
        void Say()
        {
            if (announcement != _filterRowAnnouncement) return; // a later change is announced instead
            Announce(KumikoAnnouncements.FilterChanged(dataSource.Strings, column,
                DisplayIndexOrIndex(dataSource, IndexOfColumn(dataSource, column)), DescribeFilter(column, dataSource),
                dataSource.DataRowCount));
        }

        if (!dataSource.IsViewUpdatePending || SynchronizationContext.Current is not { } context)
        {
            Say();
            return;
        }
        dataSource.WhenViewUpdatedAsync().ContinueWith(
            t => { if (t.IsCompletedSuccessfully) context.Post(_ => Say(), null); },
            CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    // ── Keyboard ─────────────────────────────────────────────────

    /// <summary>
    /// The filter row's keys. Up on the first row, or on the new-item row above it (or with no rows), and Ctrl/Cmd+Shift+F enter it; then Left, Right,
    /// Home, End and Tab move between its cells, Enter, F2 or typing edits one (Space or Enter switches a Boolean cell),
    /// Alt+Down opens the operators, Delete clears, and Down or Escape go back to the rows. While editing, Enter filters
    /// now, Escape puts the old filter back, Tab filters and moves on, and Down filters and goes to the first row.
    /// </summary>
    private bool TryHandleFilterRowKey(KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        if (!style.ShowFilterRow || (_filterRowColumn != null && !HasFilterCell(_filterRowColumn, dataSource)))
            LeaveFilterRow(dataSource, apply: false); // turned off, or the column was hidden or removed
        if (!style.ShowFilterRow) return false;

        if (CommandAlsoDuringEdit(e) == KumikoKeyCommand.FocusFilterRow)
        {
            if (NextFilterCell(null, 1, dataSource) == null) return false;
            if (CommitEditBeforeViewChange(dataSource, selection))
                FocusFilterRow(_filterRowColumn ?? CurrentColumn(selection, dataSource), scroll, style, dataSource);
            e.Handled = true;
            return true;
        }

        if (_editSession is { IsEditing: true })
        {
            LeaveFilterRow(dataSource); // a cell edit started from code has the keyboard
            return false;
        }

        if (_filterRowColumn == null)
        {
            if (_keyBindings.KeyFor(e) != KumikoKey.Up || e.Key == KumikoKey.Up && e.Modifiers != InputModifiers.None) return false;
            if (NextFilterCell(null, 1, dataSource) == null || !IsAtTopOfRows(selection, dataSource)) return false;
            if (!FocusFilterRow(CurrentColumn(selection, dataSource), scroll, style, dataSource)) return false;
            e.Handled = true;
            return true;
        }

        return _filterRowEditor != null
            ? HandleFilterRowEditorKey(_filterRowEditor, e, scroll, selection, style, dataSource)
            : HandleFilterRowCellKey(_filterRowColumn, e, scroll, selection, style, dataSource);
    }

    private static KumikoColumn? CurrentColumn(KumikoSelectionModel selection, KumikoSource dataSource) =>
        selection.CurrentCell.Column is var c && c >= 0 && c < dataSource.Columns.Count ? dataSource.Columns[c] : null;

    private bool HandleFilterRowEditorKey(DrawnComponent editor, KumikoKeyEventArgs e, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (e.Key == KumikoKey.Space && editor is DrawnTextBox textBox)
        {
            textBox.InsertText(" "); // Space arrives as KumikoKey.Space (not Character) on Apple platforms
            e.Handled = true;
            return true;
        }

        if (editor.OnKeyDown(e)) // the editor first: an open calendar or list uses Enter, Escape and the arrows
        {
            e.Handled = true;
            Redraw();
            return true;
        }

        switch (e.Key)
        {
            case KumikoKey.Enter:
                if (ApplyFilterRowEditor(dataSource)) EndFilterRowEdit(apply: false, dataSource);
                e.Handled = true;
                break;

            case KumikoKey.Escape:
                RevertFilterRowEdit(dataSource);
                e.Handled = true;
                break;

            case KumikoKey.Tab:
                if (!ApplyFilterRowEditor(dataSource))
                {
                    e.Handled = true; // not a value: the editor stays open showing why
                    break;
                }
                EndFilterRowEdit(apply: false, dataSource);
                if (MoveInFilterRow(e.HasShift ? -1 : 1, scroll, style, dataSource))
                {
                    BeginFilterRowEdit(_filterRowColumn!, scroll, selection, style, dataSource);
                    e.Handled = true;
                }
                else
                    LeaveFilterRow(dataSource); // past the end: the host moves focus on
                break;

            case KumikoKey.Down:
                if (ApplyFilterRowEditor(dataSource)) MoveFromFilterRowToRows(scroll, selection, style, dataSource);
                e.Handled = true;
                break;

            default:
                // As in a cell editor: nothing reaches the grid's keys, and shortcuts stay with the page (or the
                // grid's own find command)
                if (e.HasCommand || e.HasAlt) return e.Key != KumikoKey.F;
                e.Handled = true;
                break;
        }
        Redraw();
        return true;
    }

    private bool HandleFilterRowCellKey(KumikoColumn column, KumikoKeyEventArgs e, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        var kind = FilterRowCells.KindOf(column, AllowFiltering);
        var key = _keyBindings.KeyFor(e);
        if (key == KumikoKey.Down && e.HasAlt)
        {
            if (!OpenFilterRowOperatorMenu(column, KumikoPointerDeviceType.Mouse, highlightFirst: true, scroll, selection, style, dataSource))
                BeginFilterRowEdit(column, scroll, selection, style, dataSource);
            e.Handled = true;
            return true;
        }
        if (e.HasCommand || e.HasAlt) return false; // Ctrl+F, copy and the page's shortcuts

        switch (key)
        {
            case KumikoKey.Left:
                MoveInFilterRow(-1, scroll, style, dataSource);
                break;
            case KumikoKey.Right:
                MoveInFilterRow(1, scroll, style, dataSource);
                break;
            case KumikoKey.Home:
                FocusFilterRow(NextFilterCell(null, 1, dataSource), scroll, style, dataSource);
                break;
            case KumikoKey.End:
                FocusFilterRow(NextFilterCell(null, -1, dataSource), scroll, style, dataSource);
                break;
            case KumikoKey.Tab:
                if (MoveInFilterRow(e.HasShift ? -1 : 1, scroll, style, dataSource)) break;
                LeaveFilterRow(dataSource);
                return true; // not handled: focus leaves the grid
            case KumikoKey.Down:
                MoveFromFilterRowToRows(scroll, selection, style, dataSource);
                break;
            case KumikoKey.Escape:
                LeaveFilterRow(dataSource);
                break;
            case KumikoKey.Delete or KumikoKey.Backspace:
                SetRowFilter(column, null, dataSource);
                break;
            case KumikoKey.Space or KumikoKey.Enter when kind == FilterRowCellKind.Boolean:
                ToggleBooleanFilter(column, dataSource);
                break;
            case KumikoKey.Enter or KumikoKey.F2:
                BeginFilterRowEdit(column, scroll, selection, style, dataSource);
                break;
            case KumikoKey.Up or KumikoKey.PageUp or KumikoKey.PageDown:
                break; // nowhere to go; the rows do not move either
            default:
                // Typing replaces the filter: the new editor has its text selected
                if (e.EnteredText is not { } typed) return true; // not a key of the row, and not one for the rows either
                if (kind == FilterRowCellKind.Boolean)
                {
                    if (typed == " ") ToggleBooleanFilter(column, dataSource);
                    break;
                }
                if (BeginFilterRowEdit(column, scroll, selection, style, dataSource)) _filterRowEditor?.OnKeyDown(e);
                break;
        }
        e.Handled = true;
        Redraw();
        return true;
    }

    private bool MoveInFilterRow(int direction, ScrollState scroll, KumikoStyle style, KumikoSource dataSource) =>
        NextFilterCell(_filterRowColumn, direction, dataSource) is { } next && FocusFilterRow(next, scroll, style, dataSource);

    /// <summary>
    /// Back to the rows: the current cell becomes the filtered column's cell in the first row, unless a new-item row comes
    /// before it.
    /// </summary>
    private void MoveFromFilterRowToRows(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        int column = _filterRowColumn == null ? -1 : IndexOfColumn(dataSource, _filterRowColumn);
        EndFilterRowEdit(apply: false, dataSource);
        _filterRowColumn = null;
        ReportFocusArea();
        if (TryEnterNewRowFromAbove(scroll, selection, style, dataSource)) return; // #348
        if (dataSource.RowCount > 0 && column >= 0)
        {
            selection.CurrentCell = new CellPosition(0, column);
            if (selection.Mode is KumikoSelectionMode.Single or KumikoSelectionMode.Extended)
                selection.HandleRowSelectionByKey(0, false, false);
            EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
        }
        Redraw();
    }

    // ── Pointer ──────────────────────────────────────────────────

    /// <summary>
    /// The open editor's share of a pointer event: everything over it, its calendar or list included, and the rest of a
    /// press that began there. A press elsewhere filters by what it holds and closes it, then goes on to the grid,
    /// unless filtering moved the rows out from under it.
    /// </summary>
    private bool HandleFilterRowPointer(KumikoPointerEventArgs e, InputAction action, ScrollState scroll, KumikoStyle style,
        KumikoSource dataSource)
    {
        if (action == InputAction.Pressed) _filterRowSwallowPress = false;
        if (_filterRowSwallowPress)
        {
            if (action is InputAction.Released or InputAction.Cancelled) _filterRowSwallowPress = false;
            if (action is not (InputAction.Moved or InputAction.Released or InputAction.Cancelled or InputAction.LongPress)) return false;
            e.Handled = true;
            return true;
        }
        if (_filterRowColumn == null) return false;

        if (_filterRowEditor is { } editor)
        {
            if (_filterRowEditorCaptured && action is InputAction.Moved or InputAction.Released or InputAction.Cancelled or InputAction.LongPress)
            {
                if (action is InputAction.Released or InputAction.Cancelled) _filterRowEditorCaptured = false;
                if (action == InputAction.Moved) editor.OnPointerMove(e);
                else if (action == InputAction.Released) editor.OnPointerUp(e);
                else if (action == InputAction.Cancelled) editor.OnPointerCancel(e);
                e.Handled = true;
                Redraw();
                return true;
            }

            if (editor.HitTest(e.X, e.Y))
            {
                switch (action)
                {
                    case InputAction.Pressed:
                        _filterRowEditorCaptured = true;
                        editor.OnPointerDown(e);
                        KeyboardFocusRequested?.Invoke(this, EventArgs.Empty); // the soft keyboard may have been dismissed
                        // A pick that closed the editor: the release is not the grid's
                        if (_filterRowEditor == null) _filterRowSwallowPress = true;
                        break;
                    case InputAction.Scroll:
                        if (!editor.OnScroll(e)) return false;
                        break;
                    case InputAction.Hover:
                        editor.OnPointerMove(e);
                        SetCursor(KumikoCursor.Default);
                        break;
                    default:
                        return false;
                }
                e.Handled = true;
                Redraw();
                return true;
            }
        }

        if (action != InputAction.Pressed) return false;
        var bands = KumikoGridGeometry.Compute(style, dataSource);
        float y = e.Y - bands.GroupPanelHeight;
        bool inRow = y >= bands.ColumnHeaderBottom && y < bands.HeaderBottom;
        var column = _filterRowColumn;
        var before = column.ActiveFilter;
        EndFilterRowEdit(apply: true, dataSource);
        if (inRow) return false;
        _filterRowColumn = null;
        Redraw();
        if (ReferenceEquals(before, column.ActiveFilter) || !IsInRowsArea(e.Y, scroll, style, dataSource)) return false;
        _filterRowSwallowPress = true;
        e.Handled = true;
        return true;
    }

    /// <summary>A tap released in the filter row, on the part it was pressed on.</summary>
    private bool TryHandleFilterRowRelease(KumikoPointerEventArgs e, KumikoHitTestResult hit, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (hit.Region is not (HitRegion.FilterRowCell or HitRegion.FilterRowOperator or HitRegion.FilterRowClear)) return false;
        e.Handled = true;
        if (_pressRegion != hit.Region || _pressColumnIndex != hit.ColumnIndex || hit.Column is not { } column ||
            !HasFilterCell(column, dataSource) || !CommitEditBeforeViewChange(dataSource, selection)) return true;

        FocusFilterRow(column, scroll, style, dataSource);
        switch (hit.Region)
        {
            case HitRegion.FilterRowClear:
                SetRowFilter(column, null, dataSource);
                break;
            case HitRegion.FilterRowOperator:
                OpenFilterRowOperatorMenu(column, _pressDeviceType, highlightFirst: false, scroll, selection, style, dataSource);
                break;
            default:
                if (FilterRowCells.KindOf(column, AllowFiltering) == FilterRowCellKind.Boolean)
                    ToggleBooleanFilter(column, dataSource);
                else if (BeginFilterRowEdit(column, scroll, selection, style, dataSource))
                {
                    if (_filterRowEditor is DrawnComboBox combo) combo.OpenDropdown();
                    else if (_filterRowEditor is DrawnDatePicker picker) picker.OpenCalendar();
                }
                break;
        }
        return true;
    }

    // ── Placing and drawing the editor ───────────────────────────

    /// <summary>
    /// Puts the editor over its cell's value, right of the operator, and within its pane: a cell partly scrolled under a
    /// frozen pane has a narrower editor, and one scrolled out of view a hidden one, which comes back with it.
    /// </summary>
    private void PlaceFilterRowEditor(ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        if (_filterRowEditor is not { } editor || _filterRowColumn is not { } column) return;
        var columns = dataSource.Columns;
        float x = style.ShowFilterRow ? KumikoScroller.GetColumnX(columns, style, scroll, IndexOfColumn(dataSource, column)) : float.NaN;
        if (float.IsNaN(x))
        {
            editor.IsVisible = false;
            return;
        }

        var bands = KumikoGridGeometry.Compute(style, dataSource);
        var cell = new KumikoRect(x, bands.GroupPanelHeight + bands.ColumnHeaderBottom, column.Width, bands.FilterRowHeight);
        float left = FilterRowCells.OperatorRect(cell, _filterRowKind, style).Right, right = cell.Right;
        if (column.Pane == ColumnFreezeMode.None)
        {
            var (frozen, rightFrozen) = FrozenPanes.GetWidths(columns);
            float handle = style.ShowRowDragHandle ? style.RowDragHandleWidth : 0f;
            bool handleLeft = style.RowDragHandlePosition == DragHandlePosition.Left;
            left = Math.Max(left, frozen + (handleLeft ? handle : 0f));
            right = Math.Min(right, scroll.ViewportWidth - rightFrozen - (handleLeft ? 0f : handle));
        }

        const float inset = 2f, minimum = 12f;
        editor.IsVisible = right - left >= minimum;
        if (!editor.IsVisible) return;
        editor.PopupViewport = new KumikoRect(0, 0, scroll.ViewportWidth, scroll.ViewportHeight);
        editor.Bounds = new KumikoRect(left, cell.Y + inset, right - left - inset, cell.Height - inset * 2);
    }

    private static readonly KumikoFont s_filterRowErrorFont = new("Default", 12);

    /// <summary>Draws the open filter row editor over the grid, with its error under it; called by the renderer.</summary>
    internal void DrawFilterRowEditor(IDrawingContext ctx, ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        if (_filterRowEditor is not { } editor) return;
        PlaceFilterRowEditor(scroll, style, dataSource);
        if (!editor.IsVisible) return;

        ctx.FillRect(editor.Bounds, _filterRowPaints.Get(color: style.FilterRowBackgroundColor));
        editor.OnDraw(ctx);
        if (_filterRowError is not { Length: > 0 } message) return;

        var text = _filterRowPaints.Get(color: KumikoColor.White, font: style.ScaleFont(s_filterRowErrorFont), isAntiAlias: true);
        float width = Math.Max(editor.Bounds.Width, ctx.MeasureText(message, text).Width + 12);
        float left = Math.Max(0, Math.Min(editor.Bounds.X, scroll.ViewportWidth - width));
        var box = new KumikoRect(left, editor.Bounds.Bottom + 2, width, 22 * style.TextScale);
        ctx.FillRoundRect(box, 3, _filterRowPaints.Get(color: new KumikoColor(200, 40, 40), isAntiAlias: true));
        ctx.DrawTextInRect(message, new KumikoRect(box.X + 6, box.Y, box.Width - 12, box.Height), text);
    }
}
