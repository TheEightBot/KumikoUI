using KumikoUI.Core.Components;
using KumikoUI.Core.Data;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Editing;

/// <summary>
/// Manages inline cell editing. Tracks the active edit session,
/// creates/positions editors, and handles commit/cancel.
/// </summary>
public sealed partial class EditSession
{
    private readonly PaintMemo _paints = new();

    private readonly DrawnFocusManager _focusManager = new();

    // Edit state. The edit belongs to an item and a column; _editCell is where they are shown now, kept
    // current by ApplyViewChange (rows move with sort, filter, grouping; columns with reordering).
    private bool _isEditing;
    private CellPosition _editCell = CellPosition.Invalid;
    private object? _editItem;
    private bool _isCommitting;
    private object? _originalValue;
    private DrawnComponent? _activeEditor;
    private KumikoColumn? _editColumn;
    private KumikoSource? _editDataSource;
    private bool _warningShown;     // a warning was shown for _warnedValue; committing it again accepts it
    private object? _warnedValue;
    private bool _pointerCaptured;  // the editor took the press: moves and the release go to it

    /// <summary>Whether a cell is currently being edited.</summary>
    public bool IsEditing => _isEditing;

    /// <summary>The visible cell currently being edited (it moves with its item and column).</summary>
    public CellPosition EditCell => _editCell;

    /// <summary>The data item being edited, or null when not editing.</summary>
    public object? EditItem => _editItem;

    /// <summary>The column being edited, or null when not editing.</summary>
    public KumikoColumn? EditColumn => _editColumn;

    /// <summary>The active editor component (null if not editing).</summary>
    public DrawnComponent? ActiveEditor => _activeEditor;

    /// <summary>The focus manager holding the active editor: exactly one editor while editing, none otherwise.</summary>
    internal DrawnFocusManager FocusManager => _focusManager;

    /// <summary>
    /// The active editor's text-input surface for a host's native text-input adapter, or null when not
    /// editing or the editor takes no text (a check box, a picker).
    /// </summary>
    public ITextInputSession? ActiveTextInput => _activeEditor as ITextInputSession;

    /// <summary>
    /// Edit trigger configuration. Default: DoubleTap + F2 + Typing.
    /// </summary>
    public EditTrigger EditTriggers { get; set; } = EditTrigger.Default;

    /// <summary>
    /// Grid-level read-only switch. While true no cell can be edited: <see cref="BeginEdit"/> returns false
    /// and Boolean cells do not toggle. It combines with the per-column <see cref="KumikoColumn.IsReadOnly"/>:
    /// a cell is editable only when neither is set. Setting it to true cancels an edit that is open.
    /// </summary>
    public bool IsReadOnly
    {
        get => _isReadOnly;
        set
        {
            if (_isReadOnly == value) return;
            _isReadOnly = value;
            if (value && _isEditing) CancelEdit();
            if (value && _rowSource is { } rowSource) CancelRowEdit(rowSource); // EditSession.Row.cs
            IsReadOnlyChanged?.Invoke();
        }
    }
    private bool _isReadOnly;

    /// <summary>
    /// Controls how text is selected when a cell enters edit mode.
    /// Default: SelectAll.
    /// </summary>
    public EditTextSelectionMode TextSelectionMode { get; set; } = EditTextSelectionMode.SelectAll;

    /// <summary>
    /// When true, pressing Enter while editing will commit the edit, dismiss the
    /// keyboard, and end editing. When false, pressing Enter commits the current
    /// cell and automatically begins editing the cell below.
    /// Default: true.
    /// </summary>
    public bool DismissKeyboardOnEnter { get; set; } = true;

    /// <summary>
    /// Optional validator, called with the visible row (-1 for an item being added), the column index and the value converted to the
    /// property type, before the value is written. An error keeps the editor open; the item's own
    /// validation (<see cref="System.ComponentModel.IDataErrorInfo"/>,
    /// <see cref="System.ComponentModel.INotifyDataErrorInfo"/>) still runs after this one passes.
    /// </summary>
    public Func<int, int, object?, CellValidationResult>? CellValidator { get; set; }

    /// <summary>
    /// Whether a commit or a Boolean toggle is checked against the DataAnnotations validation attributes of the edited
    /// property (<c>[Required]</c>, <c>[Range]</c>, <c>[StringLength]</c>, <c>[RegularExpression]</c>, custom
    /// <c>ValidationAttribute</c> subclasses). Default <see cref="KumikoAnnotationValidation.Off"/>.
    /// </summary>
    /// <remarks>
    /// The check runs after <see cref="CellValidator"/> and before the write, so a refused value never reaches the
    /// item. The rules come from <see cref="KumikoPropertyAccessor.Validator"/> of the column's last path segment:
    /// the <c>[KumikoGridItem]</c> source generator emits them, so they work under trimming and Native AOT; other
    /// types fall back to reading the attributes through reflection when
    /// <see cref="KumikoAccessorRegistry.IsReflectionPropertyAccessSupported"/>. Columns written through
    /// <see cref="KumikoColumn.ValueSetter"/> are not checked. Only property attributes are checked, not class-level
    /// rules.
    /// </remarks>
    public KumikoAnnotationValidation AnnotationValidation { get; set; } = KumikoAnnotationValidation.Off;

    /// <summary>
    /// The validation result the open editor shows (an error, or a warning awaiting confirmation), or
    /// null.
    /// </summary>
    public CellValidationResult? CurrentValidation { get; private set; }

    /// <summary>
    /// The current grid style. When set, newly created editors will have
    /// their theme colors applied automatically; assigning a style while an editor is open re-themes it at
    /// once (a theme switch), keeping its text, selection and focus.
    /// </summary>
    public KumikoStyle? Style
    {
        get => _style;
        set
        {
            _style = value;
            if (_isEditing && _activeEditor != null && value != null)
            {
                CellEditorFactory.ApplyThemeToEditor(_activeEditor, value);
                if (_editItem != null && _editColumn != null &&
                    (value.CellStyleResolver?.Invoke(_editItem, _editColumn)?.Font ?? _editColumn.CellStyle?.Font) is { } font)
                    CellEditorFactory.ApplyFontToEditor(_activeEditor, value.ScaleFont(font));
                _activeEditor.InvalidateVisual();
                NeedsRedraw?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    private KumikoStyle? _style;

    /// <summary>
    /// The visible area of the grid, in the coordinates of the cell bounds passed to <see cref="BeginEdit"/>.
    /// New editors get it as their <see cref="DrawnComponent.PopupViewport"/>, so a dropdown or calendar opens
    /// above the cell when there is no room below, slides sideways into view, and a list shrinks to the room
    /// left. Empty (the default) leaves popups unconstrained.
    /// </summary>
    public KumikoRect Viewport { get; set; }

    // ── Events ──────────────────────────────────────────────────

    /// <summary>Fires before a cell enters edit mode. Set Cancel to prevent.</summary>
    public event EventHandler<CellBeginEditEventArgs>? CellBeginEdit;

    /// <summary>Fires after a cell exits edit mode.</summary>
    public event EventHandler<CellEndEditEventArgs>? CellEndEdit;

    /// <summary>Fires when a cell value is changed via editing.</summary>
    public event EventHandler<CellValueChangedEventArgs>? CellValueChanged;

    /// <summary>Raised when the editor component needs to be redrawn.</summary>
    public event EventHandler? NeedsRedraw;

    /// <summary>
    /// Raised when a commit produces an error, a warning or an informational message, with the message
    /// for the user. See <see cref="CommitEdit"/> for the validation order.
    /// </summary>
    public event EventHandler<CellValidationEventArgs>? ValidationFailed;

    /// <summary>
    /// Raised with text the active editor wants a screen reader to hear (the item a combo box's keyboard highlight moved
    /// to, or that its search found nothing). The hosts pass it to the platform's announcements.
    /// </summary>
    internal event Action<string>? EditorAnnouncementRequested;

    /// <summary>
    /// Raised when the active editor copies or cuts text (Ctrl/Cmd+C, Ctrl/Cmd+X): the host puts
    /// <see cref="ClipboardTextEventArgs.Text"/> on the system clipboard.
    /// </summary>
    public event EventHandler<ClipboardTextEventArgs>? ClipboardCopyRequested;

    /// <summary>
    /// Raised when the active editor pastes (Ctrl/Cmd+V): the host sets
    /// <see cref="ClipboardRequestEventArgs.Text"/> to the system clipboard's text, synchronously.
    /// </summary>
    public event EventHandler<ClipboardRequestEventArgs>? ClipboardPasteRequested;

    /// <summary>
    /// Pastes <paramref name="text"/> into the active text editor (see <see cref="ClipboardRequestEventArgs.IsPending"/>).
    /// Does nothing when no text editor is open.
    /// </summary>
    /// <param name="text">The text to paste.</param>
    public void PasteText(string? text) => (_activeEditor as DrawnTextBox)?.PasteText(text);

    // ── Edit lifecycle ──────────────────────────────────────────

    /// <summary>
    /// Try to begin editing a cell.
    /// </summary>
    /// <remarks>
    /// An edit that is already open is committed first (<see cref="CommitEdit"/>). When that commit is
    /// refused, nothing else happens: the open editor stays, with its message, and this returns false. When
    /// it succeeds, the old editor is ended (and unregistered from focus) before the new one is created, so
    /// at most one editor exists at a time.
    /// <para>
    /// While <see cref="EditMode"/> is <see cref="KumikoEditMode.Form"/> no cell editor opens: the row's item is
    /// reported through <see cref="EditFormRequested"/> (the host shows its form) and this returns false.
    /// </para>
    /// </remarks>
    /// <returns>True if the cell is now being edited.</returns>
    public bool BeginEdit(
        int rowIndex, int columnIndex,
        KumikoColumn column, KumikoSource dataSource,
        KumikoRect cellBounds, char? initialCharacter = null)
    {
        if (_isReadOnly) return false;

        var target = UsesRowEdits ? RowKeyAt(dataSource, rowIndex) : null;
        if (_isEditing && !CommitEdit(_editDataSource ?? dataSource))
            return false;

        // A CellEndEdit handler may have started another edit while the commit finished: it ends here
        if (_isEditing)
            CancelEdit();

        // An edit of another row commits the open row edit first (#351); its row may have moved meanwhile
        if (UsesRowEdits)
        {
            if (!LeaveRowFor(EditMode == KumikoEditMode.Form ? null : target)) return false;
            if (target != null && !ReferenceEquals(RowKeyAt(dataSource, rowIndex), target)) rowIndex = dataSource.IndexOfRowKey(target);
        }

        // Form edit mode (#364): the trigger opens the record's form instead (EditSession.Form.cs)
        if (EditMode == KumikoEditMode.Form)
        {
            RequestEditForm(rowIndex, columnIndex, column, dataSource);
            return false;
        }

        if (column.IsReadOnly) return false;
        if (!TryGetRowItem(dataSource, rowIndex, out var item)) return false; // EditSession.NewRow.cs
        if (column.IsComputedReadOnly(item)) return false; // an expression or computer without a write-back (#378)
        if (IsLockedByResolver(item, column)) return false; // a per-cell rule (#358)
        var cellValue = KumikoSource.ReadItemValue(item, column);

        // Raise begin-edit event (cancelable)
        var args = new CellBeginEditEventArgs(rowIndex, columnIndex, column, cellValue, item);
        CellBeginEdit?.Invoke(this, args);
        if (args.Cancel) return false;

        _isEditing = true;
        _editCell = new CellPosition(rowIndex, columnIndex);
        _editItem = item;
        _editColumn = column;
        _originalValue = cellValue;
        // The message of a refused row (#351) goes on in the editor opened to correct it
        CurrentValidation = _rowValidation != null && ReferenceEquals(item, _rowItem) && ReferenceEquals(column, _rowErrorColumn) ? _rowValidation : null;

        // Create the editor
        _activeEditor = CellEditorFactory.CreateEditor(column, cellValue, cellBounds, initialCharacter, TextSelectionMode,
            dataSource.Comparer.Culture);
        if (_activeEditor == null)
        {
            _isEditing = false;
            _editCell = CellPosition.Invalid;
            _editItem = null;
            _editColumn = null;
            return false;
        }

        // Apply theme colors to the new editor
        if (Style != null)
        {
            CellEditorFactory.ApplyThemeToEditor(_activeEditor, Style);

            // The font the cell is drawn with: a dynamic style, the column's style, the grid's cell font
            var cellFont = Style.CellStyleResolver?.Invoke(item, column)?.Font ?? column.CellStyle?.Font;
            if (cellFont is { } font)
                CellEditorFactory.ApplyFontToEditor(_activeEditor, Style.ScaleFont(font));
        }

        CellEditorFactory.ApplyViewportToEditor(_activeEditor, Viewport);

        _activeEditor.RedrawRequested += OnEditorRedrawRequested;
        _activeEditor.EditCompleted += OnEditorEditCompleted;
        _activeEditor.ValueChanged += OnEditorValueChanged;
        if (_activeEditor is DrawnTextBox textBox)
        {
            textBox.CopyRequested += OnEditorCopyRequested;
            textBox.PasteRequested += OnEditorPasteRequested;
        }
        if (_activeEditor is DrawnComboBox comboBox)
        {
            // The grid's text comparison and strings: what typing matches, the search rows, what a screen reader hears
            comboBox.Comparer = dataSource.Comparer;
            comboBox.Strings = dataSource.Strings;
            comboBox.AnnouncementRequested += OnEditorAnnouncementRequested;
        }
        _editDataSource = dataSource;
        dataSource.ViewChanged += OnViewChanged;
        dataSource.Paging.PageChanging += OnPageChanging; // EditSession.Paging.cs
        dataSource.VirtualRowsDropping += OnVirtualRowsDropping; // EditSession.Virtual.cs
        dataSource.HoldItem(item);
        _focusManager.Register(_activeEditor);
        _focusManager.SetFocus(_activeEditor);

        NeedsRedraw?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>
    /// Commit the current edit, writing the value to the edited item (wherever its row is now).
    /// </summary>
    /// <remarks>
    /// <para>In order:</para>
    /// <list type="number">
    /// <item>nothing is written when the editor has no value (<see cref="IValueEditor.HasValue"/>), the user
    /// didn't change it (<see cref="IValueEditor.IsDirty"/>), or it converts to the original value;</item>
    /// <item>a masked text editor (<see cref="KumikoColumn.EditorMask"/>) with unfilled positions is an error
    /// (<see cref="KumikoStrings.EnterCompleteValue"/>); an empty one is a cleared value;</item>
    /// <item>the editor's value is converted to the property type in the source's culture
    /// (<see cref="KumikoValueConverter"/>); text that doesn't convert is an error;</item>
    /// <item><see cref="CellValidator"/> checks the converted value;</item>
    /// <item>with <see cref="AnnotationValidation"/> on, the property's validation attributes check it;</item>
    /// <item>the value is written; a setter that throws is an error, with its message;</item>
    /// <item>the item validates itself with the new value in place
    /// (<see cref="System.ComponentModel.IDataErrorInfo"/>, <see cref="System.ComponentModel.INotifyDataErrorInfo"/>);
    /// on an error the original value is written back.</item>
    /// </list>
    /// <para>
    /// An error keeps the editor open with the message (<see cref="CurrentValidation"/>,
    /// <see cref="ValidationFailed"/>) and raises no <see cref="CellValueChanged"/>. A warning is shown
    /// once the same way; committing the same value again accepts it. Informational messages never block.
    /// </para>
    /// </remarks>
    /// <returns>True if the value was committed; false when nothing is being edited or the value was refused.</returns>
    public bool CommitEdit(KumikoSource dataSource)
    {
        if (!_isEditing || _activeEditor == null || _editColumn == null || _editItem == null) return false;

        // A virtual source loads the row again only after the handlers, which save the value, have run (#360)
        var item = _editItem;
        dataSource.HoldItem(item);
        try { return CommitEditCore(dataSource, item, _editColumn); }
        finally { dataSource.LetItem(item); }
    }

    private bool CommitEditCore(KumikoSource dataSource, object item, KumikoColumn column)
    {
        // Text still being composed by an input method is part of the value
        (_activeEditor as DrawnTextBox)?.CommitComposition();
        var editedCell = _editCell;

        // Nothing to write: an editor without a value (action buttons, a custom editor that isn't an
        // IValueEditor), nothing chosen (a combo box whose value isn't in its list, an empty date), no change
        // by the user, or a column with nothing to write to. The cell keeps its value and the edit just ends.
        if (_activeEditor is not IValueEditor { HasValue: true, IsDirty: true } ||
            !column.HasWriteTarget)
            return EndUnchanged(editedCell, column);

        // A masked editor with unfilled positions has no value yet; an empty one clears the cell
        if (_activeEditor is DrawnTextBox { IsMaskComplete: false, Text.Length: > 0 } masked)
            return Refuse(CellValidationResult.Error(dataSource.Strings.EnterCompleteValue), masked.Text);

        var editorValue = CellEditorFactory.GetEditorValue(_activeEditor, column);

        // 1. Convert to the property type
        object? newValue = editorValue;
        if (TargetType(item, column, _originalValue) is { } targetType &&
            !KumikoValueConverter.TryConvert(editorValue, targetType, dataSource.Comparer.Culture, dataSource.Strings, out newValue, out var conversionError))
        {
            return Refuse(CellValidationResult.Error(conversionError ?? dataSource.Strings.EnterValidValue), editorValue);
        }

        // The user changed the value back: nothing to write
        if (Equals(newValue, _originalValue))
            return EndUnchanged(editedCell, column);

        // 2. The grid's validator
        var result = CellValidator?.Invoke(editedCell.Row, editedCell.Column, newValue);
        if (result is { IsValid: false })
            return Refuse(result, newValue);

        // 3. The property's validation attributes, before anything is written
        var annotationResult = ValidateAnnotations(item, column, newValue, dataSource.Strings);
        if (annotationResult is { IsValid: false })
            return Refuse(annotationResult, newValue);
        result = MoreSevere(result, annotationResult);

        // 4. Write, then 5. let the item validate itself with the new value in place. The write raises
        // ViewChanged, which may move the row (ApplyViewChange); the events report the row the edit was made on.
        _isCommitting = true;
        bool rowOpened = BeginRowWrite(dataSource, item); // EditSession.Row.cs (#351)
        bool written = false;
        try
        {
            if (!dataSource.TrySetItemValue(item, column, newValue, out var writeError))
                return Refuse(CellValidationResult.Error(writeError ?? dataSource.Strings.ValueCouldNotBeSaved), newValue);

            var modelResult = ValidateItem(item, column);
            if (modelResult is { IsValid: false })
            {
                dataSource.TrySetItemValue(item, column, _originalValue, out _);
                return Refuse(modelResult, newValue);
            }
            result = MoreSevere(result, modelResult);

            // A warning is shown once; committing the same value again accepts it
            if (result is { Severity: ValidationSeverity.Warning } && !(_warningShown && Equals(_warnedValue, newValue)))
            {
                dataSource.TrySetItemValue(item, column, _originalValue, out _);
                _warningShown = true;
                _warnedValue = newValue;
                return Refuse(result, newValue);
            }
            written = true;
        }
        finally
        {
            _isCommitting = false;
            EndRowWrite(rowOpened, written, item, column, _originalValue, newValue);
        }

        var oldValue = _originalValue;

        // The edit ends first, so handlers see a session that is no longer editing (and may start the next
        // edit): CellEndEdit, then CellValueChanged, then a message that goes with the value.
        EndEdit();
        CellEndEdit?.Invoke(this, new CellEndEditEventArgs(
            editedCell.Row, editedCell.Column, column, oldValue, newValue, committed: true));

        if (!Equals(oldValue, newValue))
        {
            CellValueChanged?.Invoke(this, new CellValueChangedEventArgs(
                editedCell.Row, editedCell.Column, column, oldValue, newValue)
            { DataItem = item });
        }

        // A warning (accepted) or an informational message goes with the committed value
        if (result is { ErrorMessage: { Length: > 0 } })
            ValidationFailed?.Invoke(this, new CellValidationEventArgs(
                editedCell.Row, editedCell.Column, column, item, newValue, result, committed: true));

        AfterRowWrite();
        return true;
    }

    /// <summary>End the edit without writing: committed, with the original value as old and new.</summary>
    private bool EndUnchanged(CellPosition editedCell, KumikoColumn column)
    {
        var unchanged = _originalValue;
        EndEdit();
        CellEndEdit?.Invoke(this, new CellEndEditEventArgs(
            editedCell.Row, editedCell.Column, column, unchanged, unchanged, committed: true));
        return true;
    }

    /// <summary>Keep the editor open showing <paramref name="result"/>, and report it.</summary>
    private bool Refuse(CellValidationResult result, object? value)
    {
        CurrentValidation = result;
        ValidationFailed?.Invoke(this, new CellValidationEventArgs(
            _editCell.Row, _editCell.Column, _editColumn!, _editItem!, value, result, committed: false));
        NeedsRedraw?.Invoke(this, EventArgs.Empty);
        return false;
    }

    /// <summary>
    /// The type an edited value converts to: the property's declared type, else the column's
    /// <see cref="KumikoColumn.ValueType"/>, else the type of the value being replaced, else one implied by the
    /// column type; null to write the editor's value as it is.
    /// </summary>
    internal static Type? TargetType(object item, KumikoColumn column, object? originalValue)
    {
        if (column.WritesToPropertyPath &&
            column.ResolvePath(item.GetType()).ValueType is { } declared && declared != typeof(object))
            return declared;
        if (column.ValueType != null)
            return column.ValueType;
        if (originalValue != null)
            return originalValue.GetType();
        return column.ColumnType switch
        {
            KumikoColumnType.Numeric or KumikoColumnType.ProgressBar => typeof(decimal?),
            KumikoColumnType.Date or KumikoColumnType.DateTime => typeof(DateTime?),
            KumikoColumnType.Time => typeof(TimeOnly?),
            KumikoColumnType.Boolean => typeof(bool?),
            _ => null,
        };
    }

    internal static CellValidationResult? MoreSevere(CellValidationResult? a, CellValidationResult? b)
    {
        static int Rank(CellValidationResult? r) => r == null || string.IsNullOrEmpty(r.ErrorMessage) && r.IsValid ? 0
            : !r.IsValid ? 3
            : r.Severity == ValidationSeverity.Warning ? 2
            : 1;
        return Rank(b) > Rank(a) ? b : a;
    }

    /// <summary>
    /// Cancel the current edit, discarding changes.
    /// </summary>
    public void CancelEdit()
    {
        if (!_isEditing) return;

        var endArgs = new CellEndEditEventArgs(
            _editCell.Row, _editCell.Column, _editColumn!,
            _originalValue, _originalValue, committed: false);

        EndEdit();
        CellEndEdit?.Invoke(this, endArgs);
    }

    /// <summary>
    /// Toggle a boolean cell directly (no editor needed). The new value goes through the same pipeline as
    /// <see cref="CommitEdit"/>: <see cref="CellValidator"/>, the property's validation attributes (with
    /// <see cref="AnnotationValidation"/> on), the write, then the item's own validation,
    /// rolling the value back on an error and reporting it through <see cref="ValidationFailed"/>. Events
    /// follow a successful write in the order <see cref="CellEndEdit"/>, <see cref="CellValueChanged"/>; a
    /// refused toggle raises <see cref="CellEndEdit"/> with <c>Committed</c> false and no
    /// <see cref="CellValueChanged"/>. A warning does not block (there is no editor to keep open): it is
    /// reported and the value kept. An edit that is open is committed first, and the toggle is skipped when
    /// that commit is refused.
    /// </summary>
    /// <param name="rowIndex">The view row of the cell.</param>
    /// <param name="columnIndex">The index of the cell's column.</param>
    /// <param name="column">The cell's column.</param>
    /// <param name="dataSource">The source the row belongs to.</param>
    public void ToggleBooleanCell(int rowIndex, int columnIndex, KumikoColumn column, KumikoSource dataSource)
    {
        if (_isReadOnly || column.IsReadOnly) return;
        if (!TryGetRowItem(dataSource, rowIndex, out _)) return;

        if (_isEditing && !CommitEdit(_editDataSource ?? dataSource)) return;
        // The commit may have moved rows (sort, grouping): the row is checked again
        if (!TryGetRowItem(dataSource, rowIndex, out var item)) return;
        if (_rowItem != null && !ReferenceEquals(_rowItem, item)) // the row edit of another row commits first (#351)
        {
            if (!LeaveRowFor(item)) return;
            rowIndex = dataSource.IndexOfRowKey(item);
            if (rowIndex < 0) return;
        }
        if (column.IsComputedReadOnly(item)) return; // an expression or computer without a write-back (#378)
        if (IsLockedByResolver(item, column)) return; // a per-cell rule (#358)
        var currentValue = KumikoSource.ReadItemValue(item, column);
        var newValue = NextBooleanValue(currentValue, column.IsThreeState);

        // Raise begin-edit (cancelable)
        var beginArgs = new CellBeginEditEventArgs(rowIndex, columnIndex, column, currentValue, item);
        CellBeginEdit?.Invoke(this, beginArgs);
        if (beginArgs.Cancel) return;

        CellValidationResult? result = CellValidator?.Invoke(rowIndex, columnIndex, newValue);
        if (result is { IsValid: false })
        {
            RefuseToggle(rowIndex, columnIndex, column, item, currentValue, newValue, result);
            return;
        }

        var annotationResult = ValidateAnnotations(item, column, newValue, dataSource.Strings);
        if (annotationResult is { IsValid: false })
        {
            RefuseToggle(rowIndex, columnIndex, column, item, currentValue, newValue, annotationResult);
            return;
        }
        result = MoreSevere(result, annotationResult);

        bool rowOpened = BeginRowWrite(dataSource, item);
        if (!dataSource.TrySetItemValue(item, column, newValue, out var writeError))
        {
            EndRowWrite(rowOpened, written: false, item, column, currentValue, newValue);
            RefuseToggle(rowIndex, columnIndex, column, item, currentValue, newValue,
                CellValidationResult.Error(writeError ?? "The value could not be saved."));
            return;
        }

        var modelResult = ValidateItem(item, column);
        if (modelResult is { IsValid: false })
        {
            dataSource.TrySetItemValue(item, column, currentValue, out _);
            EndRowWrite(rowOpened, written: false, item, column, currentValue, newValue);
            RefuseToggle(rowIndex, columnIndex, column, item, currentValue, newValue, modelResult);
            return;
        }
        result = MoreSevere(result, modelResult);
        EndRowWrite(rowOpened, written: true, item, column, currentValue, newValue);

        NeedsRedraw?.Invoke(this, EventArgs.Empty);
        CellEndEdit?.Invoke(this, new CellEndEditEventArgs(
            rowIndex, columnIndex, column, currentValue, newValue, committed: true));
        CellValueChanged?.Invoke(this, new CellValueChangedEventArgs(
            rowIndex, columnIndex, column, currentValue, newValue)
        { DataItem = item });
        if (result is { ErrorMessage: { Length: > 0 } })
            ValidationFailed?.Invoke(this, new CellValidationEventArgs(
                rowIndex, columnIndex, column, item, newValue, result, committed: true));
        AfterRowWrite();
    }

    /// <summary>
    /// The value a toggle writes: the opposite of the current one, or for a three-state column the next of
    /// unchecked, checked, indeterminate (<c>null</c>).
    /// </summary>
    internal static object? NextBooleanValue(object? current, bool isThreeState)
    {
        if (!isThreeState) return current is not true;
        // checked -> indeterminate, unchecked -> checked, indeterminate (or anything else) -> unchecked
        if (current is true) return null;
        return current is false;
    }

    private void RefuseToggle(int row, int col, KumikoColumn column, object item, object? oldValue, object? attempted,
        CellValidationResult result)
    {
        ValidationFailed?.Invoke(this, new CellValidationEventArgs(
            row, col, column, item, attempted, result, committed: false));
        CellEndEdit?.Invoke(this, new CellEndEditEventArgs(
            row, col, column, oldValue, oldValue, committed: false));
        NeedsRedraw?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Keep an active edit on its item after the grid's view changes: the edited cell follows the item's row
    /// (sort, insert, removal above it) and the column's position (column reorder), and the edit is canceled
    /// when the item is no longer visible (filtered out, collapsed, removed) or its column was removed. A
    /// later commit writes to the item wherever it is. The session subscribes to the edited source's
    /// <see cref="KumikoSource.ViewChanged"/> while an edit is open, so callers need not call this.
    /// </summary>
    public void ApplyViewChange(KumikoViewChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (!_isEditing || _editItem == null || _editColumn == null || _editDataSource == null) return;

        int row = e.IsStructural ? e.GetViewRow(_editItem) : _editCell.Row;
        int column = IndexOfColumn(_editDataSource, _editColumn);
        bool isNew = ReferenceEquals(_editItem, PendingNewItem); // not a row of the view (#348)
        if (isNew) row = Layout.NewRowLayout.RowIndex;
        if ((row >= 0 || isNew) && column >= 0)
            _editCell = new CellPosition(row, column);
        else if (!_isCommitting)
            CancelEdit();
    }

    private static int IndexOfColumn(KumikoSource dataSource, KumikoColumn column)
    {
        var columns = dataSource.Columns;
        for (int i = 0; i < columns.Count; i++)
        {
            if (ReferenceEquals(columns[i], column)) return i;
        }
        return -1;
    }

    /// <summary>
    /// Update the editor bounds (e.g., when scrolling while editing).
    /// </summary>
    public void UpdateEditorBounds(KumikoRect cellBounds)
    {
        if (_activeEditor != null)
            _activeEditor.Bounds = cellBounds;
    }

    /// <summary>
    /// Place the editor over its cell for this frame, or hide it while the cell is scrolled out of view
    /// (<paramref name="cellBounds"/> null). A hidden editor keeps its value and focus and reappears when the
    /// cell scrolls back. Called by the renderer every frame.
    /// </summary>
    internal void PlaceEditor(KumikoRect? cellBounds)
    {
        if (_activeEditor == null) return;
        if (cellBounds is { } bounds)
            _activeEditor.Bounds = bounds;
        _activeEditor.IsVisible = cellBounds.HasValue;
    }

    /// <summary>
    /// Check if the given cell is currently being edited.
    /// </summary>
    /// <param name="rowIndex">The view row of the cell.</param>
    /// <param name="columnIndex">The index of the cell's column.</param>
    /// <returns>True while that cell has an open editor.</returns>
    public bool IsCellBeingEdited(int rowIndex, int columnIndex) =>
        _isEditing && _editCell.Row == rowIndex && _editCell.Column == columnIndex;

    // ── Rendering ───────────────────────────────────────────────

    /// <summary>
    /// Draw the active editor (call after main grid rendering).
    /// </summary>
    public void DrawEditor(IDrawingContext ctx)
    {
        if (!_isEditing || _activeEditor == null || !_activeEditor.IsVisible) return;

        var bounds = _activeEditor.Bounds;

        // Resolve frame colors from theme or fall back to defaults
        var bgColor = Style?.BackgroundColor ?? KumikoColor.White;
        var shadowColor = Style != null
            ? new KumikoColor(Style.CellTextColor.R, Style.CellTextColor.G, Style.CellTextColor.B, 30)
            : new KumikoColor(0, 0, 0, 30);

        // Draw subtle drop shadow for depth effect
        var shadowBounds = bounds.Offset(1, 1).Inflate(1, 1);
        ctx.FillRect(shadowBounds, _paints.Get(color: shadowColor));

        // Background to cover cell content underneath
        ctx.FillRect(bounds, _paints.Get(color: bgColor));
        _activeEditor.OnDraw(ctx);

        // Validation state: an outline, an icon, and the message under the editor
        if (CurrentValidation is { } validation && (!validation.IsValid || !string.IsNullOrEmpty(validation.ErrorMessage)))
            DrawValidation(ctx, bounds, validation);
    }

    /// <summary>The red (error) or orange (warning) outline, the "!" icon, and the message below (or above) the editor.</summary>
    private void DrawValidation(IDrawingContext ctx, KumikoRect bounds, CellValidationResult validation)
    {
        var color = !validation.IsValid && validation.Severity != ValidationSeverity.Warning
            ? new KumikoColor(220, 50, 50)    // red
            : new KumikoColor(255, 165, 0);   // orange

        ctx.DrawRect(bounds, _paints.Get(color: color, strokeWidth: 2f, isAntiAlias: true));

        const float iconRadius = 6f;
        var icon = new KumikoRect(bounds.Right - iconRadius * 2 - 4, bounds.Y + bounds.Height / 2 - iconRadius,
            iconRadius * 2, iconRadius * 2);
        ctx.FillRoundRect(icon, iconRadius, _paints.Get(color: color, isAntiAlias: true));
        var onColor = _paints.Get(color: KumikoColor.White, font: new KumikoFont("Default", 10, bold: true), isAntiAlias: true);
        ctx.DrawTextInRect("!", icon, onColor, KumikoTextAlignment.Center, KumikoVerticalAlignment.Center);

        if (string.IsNullOrEmpty(validation.ErrorMessage)) return;
        var messagePaint = _paints.Get(color: KumikoColor.White, font: new KumikoFont("Default", 12), isAntiAlias: true);
        float width = Math.Max(bounds.Width, ctx.MeasureText(validation.ErrorMessage, messagePaint).Width + 12);
        // Below the cell, or above it when the grid ends there (the last row, the new-item row)
        float x = bounds.X, height = 22;
        var wrap = KumikoTextWrap.None;
        if (Viewport.Width > 0)
        {
            // Inside the grid: moved left where it would run off the right edge, on more lines where it is wider than the grid
            if (width > Viewport.Width)
            {
                width = Viewport.Width;
                wrap = KumikoTextWrap.Word;
                height = Math.Max(height, ctx.MeasureText(validation.ErrorMessage, messagePaint, width - 12, wrap).Height + 6);
            }
            x = Math.Max(Viewport.X, Math.Min(x, Viewport.Right - width));
        }
        bool above = Viewport.Height > 0 && bounds.Bottom + height + 2 > Viewport.Bottom && bounds.Y - height - 2 >= Viewport.Y;
        var message = new KumikoRect(x, above ? bounds.Y - height - 2 : bounds.Bottom + 2, width, height);
        ctx.FillRoundRect(message, 3, _paints.Get(color: color, isAntiAlias: true));
        ctx.DrawTextInRect(validation.ErrorMessage, new KumikoRect(message.X + 6, message.Y, message.Width - 12, message.Height),
            messagePaint, KumikoTextAlignment.Left, KumikoVerticalAlignment.Center, clip: true, wrap);
    }

    // ── Input forwarding ────────────────────────────────────────

    /// <summary>
    /// Forward a key event to the active editor.
    /// Returns true if the editor handled it.
    /// </summary>
    public bool HandleKeyEvent(KumikoKeyEventArgs e)
    {
        if (!_isEditing) return false;
        return _focusManager.DispatchKey(e);
    }

    /// <summary>
    /// Forward a pointer event to the active editor: a press, move, release or wheel scroll over it (its
    /// dropdown or calendar included). A press the editor handles captures the pointer: the moves and the
    /// release that follow go to the editor wherever they are, so a drag that starts in a dropdown list keeps
    /// scrolling it past its edge instead of panning the grid.
    /// Returns true if the editor handled it.
    /// </summary>
    public bool HandlePointerEvent(KumikoPointerEventArgs e)
    {
        if (!_isEditing || _activeEditor == null) return false;

        if (e.Action == InputAction.Pressed)
            _pointerCaptured = false;
        else if (_pointerCaptured && e.Action is InputAction.Moved or InputAction.Released or InputAction.Cancelled)
        {
            var editor = _activeEditor;
            if (e.Action == InputAction.Moved)
                editor.OnPointerMove(e);
            else
            {
                _pointerCaptured = false;
                if (e.Action == InputAction.Released)
                    editor.OnPointerUp(e);
                else
                    editor.OnPointerCancel(e);
            }
            return true;
        }

        // Check if click is inside editor
        if (_activeEditor.HitTest(e.X, e.Y))
        {
            bool handled = _focusManager.DispatchPointer(e);
            if (handled && e.Action == InputAction.Pressed && _isEditing)
                _pointerCaptured = true;
            return handled;
        }

        return false;
    }

    /// <summary>
    /// Whether the active editor is animating (a scroll picker coasting or snapping to an item). While it
    /// is, the host calls <see cref="UpdateAnimation"/> from its frame timer.
    /// </summary>
    public bool IsAnimating => _isEditing && _activeEditor is { IsAnimating: true };

    /// <summary>
    /// Advance the active editor's animation by one frame (<see cref="DrawnComponent.UpdateAnimation"/>).
    /// An editor may complete the edit when its animation settles (a scroll picker confirms the item it
    /// stops on), which commits it like any other completion.
    /// </summary>
    /// <param name="frameIntervalMs">Time since the previous frame, in milliseconds.</param>
    /// <returns>True while the editor is still animating.</returns>
    public bool UpdateAnimation(float frameIntervalMs = 16f)
    {
        if (!_isEditing || _activeEditor is not { } editor) return false;
        return editor.UpdateAnimation(frameIntervalMs) && _isEditing;
    }

    /// <summary>
    /// Immediately forwards the activating tap to an editor that has
    /// <see cref="DrawnComponent.ActivatesImmediately"/> set to <c>true</c>
    /// (e.g. <c>DrawnActionButtons</c>).
    /// Synthesizes a <c>Pressed</c> event at the same coordinates and then
    /// dispatches the original <c>Released</c> event so the editor sees a
    /// complete press–release cycle without requiring a second tap.
    /// Does nothing if the session is not currently editing or the active
    /// editor does not have <c>ActivatesImmediately == true</c>.
    /// </summary>
    /// <param name="releasedEvent">
    /// The original <c>Released</c> pointer event that triggered <c>BeginEdit</c>.
    /// </param>
    internal void TryForwardInitialTap(KumikoPointerEventArgs releasedEvent)
    {
        if (!_isEditing || _activeEditor == null) return;
        if (!_activeEditor.ActivatesImmediately) return;
        if (!_activeEditor.HitTest(releasedEvent.X, releasedEvent.Y)) return;

        var syntheticDown = new KumikoPointerEventArgs
        {
            X = releasedEvent.X,
            Y = releasedEvent.Y,
            Action = InputAction.Pressed,
            Button = releasedEvent.Button,
            Modifiers = releasedEvent.Modifiers
        };

        _focusManager.DispatchPointer(syntheticDown);
        _focusManager.DispatchPointer(releasedEvent);
    }

    // ── Validation ──────────────────────────────────────────────

    /// <summary>
    /// The DataAnnotations check of <paramref name="value"/> for the column's property, before it is written: null
    /// when <see cref="AnnotationValidation"/> is off, the column writes through a delegate, or the property has no
    /// rules.
    /// </summary>
    private CellValidationResult? ValidateAnnotations(object item, KumikoColumn column, object? value, KumikoStrings strings) =>
        AnnotationValidation == KumikoAnnotationValidation.On ? CheckAnnotations(item, column, value, strings) : null;

    /// <summary>
    /// Runs the property validator of the column's last path segment on <paramref name="value"/>. Shared by every
    /// path that writes an edited value, so they all apply the same rules.
    /// </summary>
    internal static CellValidationResult? CheckAnnotations(object item, KumikoColumn column, object? value, KumikoStrings strings)
    {
        if (column.ValueSetter != null || string.IsNullOrEmpty(column.PropertyName)) return null;
        if (!column.ResolvePath(item.GetType()).TryGetLastSegment(item, out var target, out var accessor)) return null;
        if (KumikoAccessorRegistry.GetValidator(target.GetType(), accessor) is not { } validator) return null;

        try
        {
            return validator.Validate(target, value, strings);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
        {
            // A misconfigured attribute (an invalid pattern, a Range over an unknown type) does not block the edit
            System.Diagnostics.Trace.TraceWarning(
                $"KumikoUI: validating {column.PropertyName} of {target.GetType().FullName} threw: {ex.Message}");
            return null;
        }
    }

    /// <summary>The item's own validation of the edited property (the new value is already in place).</summary>
    internal static CellValidationResult? ValidateItem(object item, KumikoColumn column)
    {
        string property = column.PropertyName;
        try
        {
            if (item is System.ComponentModel.IDataErrorInfo errorInfo &&
                errorInfo[property] is { Length: > 0 } error)
                return CellValidationResult.Error(error);

            if (item is System.ComponentModel.INotifyDataErrorInfo notifyErrorInfo && notifyErrorInfo.HasErrors)
            {
                foreach (var err in notifyErrorInfo.GetErrors(property) ?? Array.Empty<object>())
                {
                    if (err?.ToString() is { Length: > 0 } message)
                        return CellValidationResult.Error(message);
                }
            }
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
        {
            // An item whose validation throws is not blocked by it
        }

        return null;
    }

    private void EndEdit()
    {
        if (_editDataSource != null)
        {
            _editDataSource.ViewChanged -= OnViewChanged;
            _editDataSource.Paging.PageChanging -= OnPageChanging;
            _editDataSource.VirtualRowsDropping -= OnVirtualRowsDropping;
            _editDataSource.LetItem(_editItem!);
        }
        if (_activeEditor != null)
        {
            _activeEditor.RedrawRequested -= OnEditorRedrawRequested;
            _activeEditor.EditCompleted -= OnEditorEditCompleted;
            _activeEditor.ValueChanged -= OnEditorValueChanged;
            if (_activeEditor is DrawnTextBox textBox)
            {
                textBox.CopyRequested -= OnEditorCopyRequested;
                textBox.PasteRequested -= OnEditorPasteRequested;
            }
            if (_activeEditor is DrawnComboBox comboBox)
                comboBox.AnnouncementRequested -= OnEditorAnnouncementRequested;
            // Blur first, then unregister: the editor loses focus properly and the manager keeps none
            _focusManager.ClearFocus();
            _focusManager.Unregister(_activeEditor);
            _activeEditor = null;
        }
        _isEditing = false;
        _editCell = CellPosition.Invalid;
        _editItem = null;
        _editColumn = null;
        _editDataSource = null;
        _originalValue = null;
        _warningShown = false;
        _warnedValue = null;
        _pointerCaptured = false;
        CurrentValidation = null;
        NeedsRedraw?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Called when an editor signals that its value is finalized
    /// (e.g. date picked, combo item selected). Auto-commits the edit.
    /// </summary>
    private void OnEditorRedrawRequested(object? sender, EventArgs e) => NeedsRedraw?.Invoke(this, EventArgs.Empty);

    private void OnViewChanged(object? sender, KumikoViewChangedEventArgs e) => ApplyViewChange(e);

    /// <summary>A changed value is a new attempt: the message shown for the previous one goes away.</summary>
    private void OnEditorValueChanged(object? sender, ComponentValueChangedEventArgs e)
    {
        if (CurrentValidation == null) return;
        CurrentValidation = null;
        NeedsRedraw?.Invoke(this, EventArgs.Empty);
    }

    private void OnEditorAnnouncementRequested(string text) => EditorAnnouncementRequested?.Invoke(text);

    private void OnEditorCopyRequested(object? sender, ClipboardTextEventArgs e) => ClipboardCopyRequested?.Invoke(this, e);

    private void OnEditorPasteRequested(object? sender, ClipboardRequestEventArgs e) => ClipboardPasteRequested?.Invoke(this, e);

    private void OnEditorEditCompleted(object? sender, EventArgs e)
    {
        if (!_isEditing || _editDataSource == null) return;
        CommitEdit(_editDataSource);
    }
}
