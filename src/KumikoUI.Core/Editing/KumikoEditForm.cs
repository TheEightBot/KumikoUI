using System.ComponentModel;
using System.Windows.Input;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Editing;

/// <summary>
/// The model of a form that edits one record, or adds a new one, with a labeled editor per column (#364). Both hosts show
/// it (the built-in form, an <c>EditFormTemplate</c>, or the app's own UI), and all of them share its rules: which
/// fields there are, which are read-only, how values convert and validate, and how the record is written.
/// </summary>
/// <remarks>
/// <para>
/// <b>Fields.</b> One <see cref="KumikoEditFormField"/> per visible column, in on-screen order, except columns with nothing
/// to show or edit: image, progress bar and selection columns, columns of action buttons (an interactive cell renderer),
/// and columns with no property path, accessor or setter. Template columns are edited as text. A field is read-only when
/// its column is, when the grid is read-only, when <see cref="EditSession.CellReadOnlyResolver"/> locks the cell, or when
/// its value cannot be written.
/// </para>
/// <para>
/// <b>Commit.</b> <see cref="TryCommit(out IReadOnlyList{KumikoEditFormField})"/> takes every changed field, converts its
/// value to the property type in the grid's culture (as an in-cell edit does), and runs the grid's
/// <see cref="EditSession.CellValidator"/> with the item's view row (-1 for a new record or a hidden row), the column's
/// index and the converted value. A refused field gets its <see cref="KumikoEditFormField.Error"/> and nothing is written.
/// Otherwise every value is written in one batch (<see cref="KumikoSource.BeginUpdate"/>, one view rebuild), bracketed by
/// <see cref="IEditableObject"/> when the item implements it, and the item validates itself
/// (<see cref="System.ComponentModel.IDataErrorInfo"/>, <see cref="INotifyDataErrorInfo"/>); an error there writes every
/// original value back. A new record is then added to the items source. On success
/// <see cref="EditSession.CellValueChanged"/> is raised once per changed field, so an app that saves on that event saves
/// form edits too, and the form closes.
/// </para>
/// <para>
/// <b>Virtual source.</b> An open form keeps the row of its item loaded (<see cref="KumikoSource.VirtualSource"/>). A sort, a
/// filter or anything else that takes the row away first saves the form, or cancels it when nothing was changed. If a field
/// is refused then, the form stays open with its input and <see cref="Error"/> says that it can no longer be saved.
/// </para>
/// </remarks>
public sealed class KumikoEditForm : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs IsOpenChangedArgs = new(nameof(IsOpen));
    private static readonly PropertyChangedEventArgs ErrorChangedArgs = new(nameof(Error));
    private static readonly PropertyChangedEventArgs HasErrorsChangedArgs = new(nameof(HasErrors));

    private readonly EditSession _session;
    private readonly KumikoEditFormField[] _fields;
    private readonly bool _holdsRow; // the item is a row of a virtual source (#360)
    private bool _committing;
    private string? _error;

    internal KumikoEditForm(EditSession session, KumikoSource dataSource, object item, bool isNewItem)
    {
        _session = session;
        DataSource = dataSource;
        DataItem = item;
        IsNewItem = isNewItem;
        _fields = BuildFields(session, dataSource, item);
        SaveCommand = new FormCommand(() => TryCommit(), () => IsOpen);
        CancelCommand = new FormCommand(Cancel, () => IsOpen);
        foreach (var field in _fields) field.PropertyChanged += OnFieldPropertyChanged;
        _holdsRow = !isNewItem && dataSource.VirtualRowOf(item) >= 0;
        if (!_holdsRow) return;
        dataSource.HoldItem(item);
        dataSource.VirtualRowsDropping += OnVirtualRowsDropping;
    }

    /// <summary>The record the form edits, or the new record it adds.</summary>
    public object DataItem { get; }

    /// <summary>Whether the form adds <see cref="DataItem"/> to the items source when it saves (a new record).</summary>
    public bool IsNewItem { get; }

    /// <summary>The grid's source: the columns the fields come from, the culture values convert in, the strings.</summary>
    public KumikoSource DataSource { get; }

    /// <summary>The form's fields, in the on-screen order of their columns.</summary>
    public IReadOnlyList<KumikoEditFormField> Fields => _fields;

    /// <summary>
    /// The field of the column whose <see cref="KumikoColumn.PropertyName"/> is <paramref name="propertyName"/>, or null.
    /// A MAUI template binds to a field with it: <c>{Binding [Name].Text}</c>.
    /// </summary>
    /// <param name="propertyName">The column's property name.</param>
    /// <returns>The field, or null when no field has that property.</returns>
    [System.Runtime.CompilerServices.IndexerName("Field")]
    public KumikoEditFormField? this[string propertyName] => GetField(propertyName);

    /// <summary>The field of the column whose <see cref="KumikoColumn.PropertyName"/> is <paramref name="propertyName"/>, or null.</summary>
    /// <param name="propertyName">The column's property name.</param>
    /// <returns>The field, or null when no field has that property.</returns>
    public KumikoEditFormField? GetField(string propertyName)
    {
        foreach (var field in _fields)
        {
            if (string.Equals(field.Column.PropertyName, propertyName, StringComparison.Ordinal)) return field;
        }
        return null;
    }

    /// <summary>
    /// The form's title: <see cref="KumikoStrings.EditFormNewTitle"/> for a new record, otherwise
    /// <see cref="KumikoStrings.EditFormTitle"/>.
    /// </summary>
    public string Title => IsNewItem ? DataSource.Strings.EditFormNewTitle : DataSource.Strings.EditFormTitle;

    /// <summary>The first field that is not read-only, the one a host focuses when the form opens; null when there is none.</summary>
    public KumikoEditFormField? FirstEditableField
    {
        get
        {
            foreach (var candidate in _fields)
            {
                if (!candidate.IsReadOnly) return candidate;
            }
            return null;
        }
    }

    /// <summary>Whether the form is still open: true until it commits or is canceled.</summary>
    public bool IsOpen { get; private set; } = true;

    /// <summary>
    /// A message about the whole form (a new record that cannot be added to the items source, a row of a virtual source that
    /// was replaced), or null. Field messages are on the fields (<see cref="KumikoEditFormField.Error"/>).
    /// </summary>
    public string? Error => _error;

    /// <summary>Whether <see cref="Error"/> or any field's <see cref="KumikoEditFormField.Error"/> is set.</summary>
    public bool HasErrors
    {
        get
        {
            if (_error != null) return true;
            foreach (var candidate in _fields)
            {
                if (candidate.HasError) return true;
            }
            return false;
        }
    }

    /// <summary>Calls <see cref="TryCommit()"/>; a template's Save button binds to it. It can execute while the form is open.</summary>
    public ICommand SaveCommand { get; }

    /// <summary>Calls <see cref="Cancel"/>; a template's Cancel button binds to it. It can execute while the form is open.</summary>
    public ICommand CancelCommand { get; }

    /// <summary>Raised once when the form closes: it committed, or it was canceled.</summary>
    public event EventHandler<KumikoEditFormClosedEventArgs>? Closed;

    /// <summary>Raised when <see cref="IsOpen"/>, <see cref="Error"/> or <see cref="HasErrors"/> changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Converts, validates and writes every changed field as one change, then closes the form (see the remarks of
    /// <see cref="KumikoEditForm"/>). Nothing is written when any field is refused.
    /// </summary>
    /// <returns>Whether the form committed. False when it was already closed or a field was refused.</returns>
    public bool TryCommit() => TryCommit(out _);

    /// <summary>
    /// Converts, validates and writes every changed field as one change, then closes the form (see the remarks of
    /// <see cref="KumikoEditForm"/>). Nothing is written when any field is refused.
    /// </summary>
    /// <param name="invalidFields">The fields that were refused, each with its <see cref="KumikoEditFormField.Error"/>;
    /// empty on success.</param>
    /// <returns>Whether the form committed. False when it was already closed or a field (or the form) was refused.</returns>
    public bool TryCommit(out IReadOnlyList<KumikoEditFormField> invalidFields)
    {
        invalidFields = Array.Empty<KumikoEditFormField>();
        if (!IsOpen) return false;
        if (!_holdsRow) return Commit(out invalidFields);

        if (DataSource.VirtualRowOf(DataItem) < 0)
        {
            SetError(DataSource.Strings.EditFormRowGone); // the grid has another item for the row, or none
            return false;
        }
        // The row is loaded again only after the handlers of everything the save raises
        DataSource.HoldItem(DataItem);
        _committing = true;
        try
        {
            return Commit(out invalidFields);
        }
        finally
        {
            _committing = false;
            DataSource.LetItem(DataItem);
        }
    }

    /// <summary>
    /// The virtual row goes: the form saves what was changed while the item is still a row. A refused form stays open, so
    /// nothing that was typed is lost, and says that it can no longer be saved.
    /// </summary>
    private void OnVirtualRowsDropping(int firstRow)
    {
        if (_committing || !IsOpen || DataSource.VirtualRowOf(DataItem) < firstRow) return;
        if (!_fields.Any(field => field is { IsReadOnly: false, IsDirty: true })) Cancel();
        else if (!TryCommit()) SetError(DataSource.Strings.EditFormRowGone);
    }

    private bool Commit(out IReadOnlyList<KumikoEditFormField> invalidFields)
    {
        invalidFields = Array.Empty<KumikoEditFormField>();
        SetError(null);
        var invalid = new List<KumikoEditFormField>();
        var changes = new List<(KumikoEditFormField Field, object? Value)>();
        var culture = DataSource.Comparer.Culture;
        var strings = DataSource.Strings;
        int row = IsNewItem ? -1 : DataSource.IndexOfItem(DataItem);

        // 1. Convert and validate every changed field; nothing is written yet
        foreach (var field in _fields)
        {
            field.SetError(null);
            if (field.IsReadOnly || !field.IsDirty) continue;

            var raw = ToPropertyShape(field);
            object? newValue = raw;
            if (EditSession.TargetType(DataItem, field.Column, field.OriginalValue) is { } targetType &&
                !KumikoValueConverter.TryConvert(raw, targetType, culture, strings, out newValue, out var conversionError))
            {
                Refuse(field, conversionError ?? strings.EnterValidValue, invalid);
                continue;
            }
            if (Equals(newValue, field.OriginalValue)) continue;

            var result = _session.CellValidator?.Invoke(row, field.ColumnIndex, newValue);
            if (result is { IsValid: false })
            {
                Refuse(field, result.ErrorMessage ?? strings.EnterValidValue, invalid);
                continue;
            }
            if (result is { Severity: ValidationSeverity.Warning, ErrorMessage: { Length: > 0 } warning } &&
                !(field.WarningShown && Equals(field.WarnedValue, newValue)))
            {
                // Shown once; saving the same value again accepts it
                field.WarningShown = true;
                field.WarnedValue = newValue;
                Refuse(field, warning, invalid);
                continue;
            }
            // The property's validation attributes (#352), before anything is written, as a cell commit does
            if (_session.AnnotationValidation == KumikoAnnotationValidation.On &&
                EditSession.CheckAnnotations(DataItem, field.Column, newValue, strings) is { IsValid: false } annotation)
            {
                Refuse(field, annotation.ErrorMessage ?? strings.EnterValidValue, invalid);
                continue;
            }
            changes.Add((field, newValue));
        }
        if (invalid.Count > 0)
        {
            invalidFields = invalid;
            return false;
        }

        // 2. Write everything as one change, then let the item validate itself with the new values in place
        if (changes.Count > 0 || IsNewItem)
        {
            var editable = DataItem as IEditableObject;
            editable?.BeginEdit();
            bool written = false;
            using (DataSource.BeginUpdate())
            {
                try
                {
                    int done = 0;
                    for (; done < changes.Count; done++)
                    {
                        var (field, value) = changes[done];
                        if (!DataSource.TrySetItemValue(DataItem, field.Column, value, out var writeError))
                        {
                            Refuse(field, writeError ?? strings.ValueCouldNotBeSaved, invalid);
                            break;
                        }
                    }
                    if (invalid.Count == 0)
                    {
                        foreach (var (field, _) in changes)
                        {
                            if (EditSession.ValidateItem(DataItem, field.Column) is { IsValid: false } modelResult)
                                Refuse(field, modelResult.ErrorMessage ?? strings.EnterValidValue, invalid);
                        }
                    }
                    if (invalid.Count == 0)
                        ValidateRow(row, changes, invalid); // a rule over several fields (#351)
                    if (invalid.Count == 0 && _error == null && IsNewItem && !DataSource.TryAddItem(DataItem))
                        SetError(strings.EditFormCannotAdd);

                    if (invalid.Count > 0 || _error != null)
                        RollBack(changes, done);
                    else
                        written = true;
                }
                finally
                {
                    if (written) editable?.EndEdit();
                    else editable?.CancelEdit();
                }
            }
            if (!written)
            {
                invalidFields = invalid;
                return false;
            }
        }

        // 3. Report each change as an in-cell commit does, then close
        if (changes.Count > 0)
        {
            int viewRow = DataSource.IndexOfItem(DataItem);
            if (!IsNewItem) _session.UndoStack.RecordRow(DataSource, ToCellChanges(changes)); // one step (#363)
            foreach (var (field, value) in changes)
                _session.RaiseFormValueChanged(new CellValueChangedEventArgs(viewRow, field.ColumnIndex, field.Column, field.OriginalValue, value) { DataItem = DataItem });
        }
        Close(committed: true);
        if (changes.Count > 0 || IsNewItem) _session.RaiseFormRowSaved(DataItem, ToCellChanges(changes));
        if (IsNewItem) _session.RaiseNewItemCommitted(DataSource, DataItem);
        return true;
    }

    /// <summary>
    /// Asks <see cref="EditSession.RowValidating"/> about the whole record, with the new values in place: a refusal is the
    /// error of the field of its column, or of the form.
    /// </summary>
    private void ValidateRow(int row, List<(KumikoEditFormField Field, object? Value)> changes, List<KumikoEditFormField> invalid)
    {
        if (_session.ValidateFormRow(DataItem, row, ToCellChanges(changes)) is not { } args ||
            !EditSession.Blocks(args.Result, ref _rowWarningShown)) return;

        string message = args.Result!.ErrorMessage is { Length: > 0 } text ? text : DataSource.Strings.EnterValidValue;
        if (_fields.FirstOrDefault(field => ReferenceEquals(field.Column, args.ErrorColumn)) is { } errorField)
            Refuse(errorField, message, invalid);
        else
            SetError(message);
    }

    private bool _rowWarningShown;

    private KumikoCellChange[] ToCellChanges(List<(KumikoEditFormField Field, object? Value)> changes) =>
        changes.Select(change => new KumikoCellChange(DataItem, change.Field.Column) { OldValue = change.Field.OriginalValue, NewValue = change.Value }).ToArray();

    /// <summary>
    /// What a host announces after a refused commit: the form's <see cref="Error"/>, else the first refused field's label
    /// and message ("Age: Enter a number."), else null.
    /// </summary>
    internal string? DescribeRefusal(IReadOnlyList<KumikoEditFormField> invalidFields) =>
        _error ?? (invalidFields.Count > 0 ? $"{invalidFields[0].Label}: {invalidFields[0].Error}" : null);

    /// <summary>Closes the form without writing anything. Does nothing when it is already closed.</summary>
    public void Cancel()
    {
        if (!IsOpen) return;
        Close(committed: false);
    }

    private void Close(bool committed)
    {
        IsOpen = false;
        foreach (var field in _fields) field.PropertyChanged -= OnFieldPropertyChanged;
        try
        {
            PropertyChanged?.Invoke(this, IsOpenChangedArgs);
            ((FormCommand)SaveCommand).RaiseCanExecuteChanged();
            ((FormCommand)CancelCommand).RaiseCanExecuteChanged();
            Closed?.Invoke(this, new KumikoEditFormClosedEventArgs(this, committed));
        }
        finally
        {
            if (_holdsRow)
            {
                DataSource.VirtualRowsDropping -= OnVirtualRowsDropping;
                DataSource.LetItem(DataItem);
            }
        }
    }

    /// <summary>Writes the original values of the first <paramref name="count"/> changes back.</summary>
    private void RollBack(List<(KumikoEditFormField Field, object? Value)> changes, int count)
    {
        for (int i = Math.Min(count, changes.Count) - 1; i >= 0; i--)
            DataSource.TrySetItemValue(DataItem, changes[i].Field.Column, changes[i].Field.OriginalValue, out _);
    }

    private static void Refuse(KumikoEditFormField field, string message, List<KumikoEditFormField> invalid)
    {
        field.SetError(message);
        if (!invalid.Contains(field)) invalid.Add(field);
    }

    /// <summary>
    /// The field's value in the shape the property takes before conversion: a date edited alone keeps the original time
    /// of day, and a time of a date and time property keeps its date.
    /// </summary>
    private static object? ToPropertyShape(KumikoEditFormField field)
    {
        var value = field.Value;
        switch (field.Kind)
        {
            case KumikoEditFormFieldKind.Date when value is DateTime date:
                return field.OriginalValue switch
                {
                    DateTime original => date.Date + original.TimeOfDay,
                    DateTimeOffset original => new DateTimeOffset(date.Date + original.TimeOfDay, original.Offset),
                    _ => date,
                };
            case KumikoEditFormFieldKind.DateTime when value is DateTime dateTime && field.OriginalValue is DateTimeOffset offset:
                return new DateTimeOffset(dateTime, offset.Offset);
            case KumikoEditFormFieldKind.Time when value is TimeSpan time:
                return field.OriginalValue switch
                {
                    DateTime original => original.Date + time,
                    DateTimeOffset original => new DateTimeOffset(original.Date + time, original.Offset),
                    _ => time,
                };
            default:
                return value;
        }
    }

    private void SetError(string? error)
    {
        if (_error == error) return;
        bool had = HasErrors;
        _error = error;
        PropertyChanged?.Invoke(this, ErrorChangedArgs);
        if (had != HasErrors) PropertyChanged?.Invoke(this, HasErrorsChangedArgs);
    }

    private void OnFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(KumikoEditFormField.Value)) _rowWarningShown = false; // a new attempt
        if (e.PropertyName == nameof(KumikoEditFormField.HasError))
            PropertyChanged?.Invoke(this, HasErrorsChangedArgs);
    }

    // ── Fields ──────────────────────────────────────────────────

    private static KumikoEditFormField[] BuildFields(EditSession session, KumikoSource dataSource, object item)
    {
        var culture = dataSource.Comparer.Culture;
        var columns = dataSource.Columns;
        var fields = new List<KumikoEditFormField>();
        foreach (var column in dataSource.DisplayColumns)
        {
            if (!IsFormColumn(column)) continue;
            int columnIndex = IndexOf(columns, column);
            var kind = KindOf(column);
            var value = ReadValue(item, column);
            bool readOnly = session.IsCellReadOnly(item, column) || !CanWrite(item, column) ||
                            kind == KumikoEditFormFieldKind.Time && value is TimeSpan span && (span < TimeSpan.Zero || span >= TimeSpan.FromDays(1));
            var choices = kind == KumikoEditFormFieldKind.Choice ? ChoicesOf(column) : Array.Empty<KumikoEditFormChoice>();
            string label = string.IsNullOrEmpty(column.Header) ? column.PropertyName : column.Header;
            fields.Add(new KumikoEditFormField(column, columnIndex, kind, label, readOnly, value, choices, culture));
        }
        return fields.ToArray();
    }

    /// <summary>Whether a column gets a field: it has something to show or edit.</summary>
    internal static bool IsFormColumn(KumikoColumn column)
    {
        if (column.ColumnType is KumikoColumnType.Image or KumikoColumnType.ProgressBar or KumikoColumnType.Hyperlink
            or KumikoColumnType.Sparkline || column.IsChrome)
            return false;
        if (column is { EditorFactory: null, EditorDescriptor: null, CustomCellRenderer: IInteractiveCellRenderer })
            return false; // action buttons are acted on, never edited
        return column.ValueAccessor != null || column.ValueSetter != null || !string.IsNullOrEmpty(column.PropertyName);
    }

    private static KumikoEditFormFieldKind KindOf(KumikoColumn column) => column.ColumnType switch
    {
        KumikoColumnType.Numeric => KumikoEditFormFieldKind.Numeric,
        KumikoColumnType.Boolean => KumikoEditFormFieldKind.Boolean,
        KumikoColumnType.Date => KumikoEditFormFieldKind.Date,
        KumikoColumnType.DateTime => KumikoEditFormFieldKind.DateTime,
        KumikoColumnType.Time => KumikoEditFormFieldKind.Time,
        KumikoColumnType.ComboBox or KumikoColumnType.Picker when column.EditorItems != null => KumikoEditFormFieldKind.Choice,
        _ => KumikoEditFormFieldKind.Text,
    };

    private static object? ReadValue(object item, KumikoColumn column)
    {
        try
        {
            return column.ValueAccessor != null ? column.ValueAccessor(item) : column.ResolvePath(item.GetType()).GetValue(item);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
        {
            return null; // a getter that throws shows an empty field
        }
    }

    private static bool CanWrite(object item, KumikoColumn column)
    {
        if (column.ValueSetter != null) return true;
        if (string.IsNullOrEmpty(column.PropertyName)) return false;
        return column.ResolvePath(item.GetType()).CanWrite(item);
    }

    internal static KumikoEditFormChoice[] ChoicesOf(KumikoColumn column)
    {
        var choices = new List<KumikoEditFormChoice>();
        foreach (var entry in column.EditorItems!)
        {
            string label = entry == null ? string.Empty
                : column.EditorDisplaySelector != null ? column.EditorDisplaySelector(entry) ?? string.Empty
                : column.EditorDisplayMemberPath != null ? PathValue(entry, column.EditorDisplayMemberPath)?.ToString() ?? string.Empty
                : entry.ToString() ?? string.Empty;
            object? value = entry == null ? null
                : column.EditorValueSelector != null ? column.EditorValueSelector(entry)
                : column.EditorValueMemberPath != null ? PathValue(entry, column.EditorValueMemberPath)
                : entry;
            choices.Add(new KumikoEditFormChoice(label, value));
        }
        return choices.ToArray();
    }

    private static object? PathValue(object item, string path) => KumikoAccessorRegistry.GetPath(item.GetType(), path).GetValue(item);

    private static int IndexOf(IReadOnlyList<KumikoColumn> columns, KumikoColumn column)
    {
        for (int i = 0; i < columns.Count; i++)
        {
            if (ReferenceEquals(columns[i], column)) return i;
        }
        return -1;
    }

    /// <summary>A command that runs an action while a condition holds.</summary>
    private sealed class FormCommand(Action execute, Func<bool> canExecute) : ICommand
    {
        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => canExecute();

        public void Execute(object? parameter)
        {
            if (canExecute()) execute();
        }

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
