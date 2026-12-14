using KumikoUI.Core.Data;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

/// <summary>
/// A change of many cells at once (#350): the targets are captured by item, each value is converted and validated like an
/// edit's, and everything is written in one update of the source.
/// </summary>
internal sealed partial class CellChangeBatch(EditSession session, KumikoSource source)
{
    /// <summary>The most cells one change may hold; every one is kept until its event was handled.</summary>
    public const int MaxCells = 1_000_000;

    private readonly List<KumikoPendingCell> _cells = new();
    private readonly List<KumikoCellInfo> _skipped = new();
    private readonly List<KumikoCellChange> _changes = new();
    private readonly List<KumikoPendingCell> _invalid = new();
    private readonly Dictionary<KumikoColumn, Dictionary<string, object?>?> _choices = new();

    public IReadOnlyList<KumikoPendingCell> Cells => _cells;

    /// <summary>The targets that cannot be edited.</summary>
    public IReadOnlyList<KumikoCellInfo> SkippedCells => _skipped;

    /// <summary>What <see cref="Write"/> changed.</summary>
    public IReadOnlyList<KumikoCellChange> Changes => _changes;

    /// <summary>The cells <see cref="Write"/> did not write because their value was refused.</summary>
    public IReadOnlyList<KumikoPendingCell> InvalidCells => _invalid;

    /// <summary>Adds the cell of a data row, or records that it cannot be edited.</summary>
    /// <param name="row">The visible row.</param>
    /// <param name="columnIndex">The index in the source's columns.</param>
    /// <param name="column">The column.</param>
    /// <param name="value">The new value, before conversion.</param>
    /// <param name="text">The text it comes from, if any.</param>
    public void Add(int row, int columnIndex, KumikoColumn column, object? value, string? text) =>
        Add(row, columnIndex, column, text, (_, _) => value);

    /// <summary>Adds the cell of a data row with the value that empties it.</summary>
    public void AddCleared(int row, int columnIndex, KumikoColumn column) => Add(row, columnIndex, column, null, EmptyValue);

    private void Add(int row, int columnIndex, KumikoColumn column, string? text, Func<object, KumikoColumn, object?> value)
    {
        var item = source.GetItem(row);
        if (!session.CanChangeCell(row, columnIndex, column, item, source, out var oldValue))
        {
            _skipped.Add(new KumikoCellInfo(item, column));
            return;
        }
        var cell = new KumikoPendingCell(row, columnIndex, item, column, text, oldValue);
        Check(cell, value(item, column));
        _cells.Add(cell);
    }

    /// <summary>
    /// Writes the cells that are not skipped. With <see cref="PasteErrorBehavior.AbortAll"/> a refused value leaves every
    /// cell as it was and is returned; otherwise the refused cells are in <see cref="InvalidCells"/>.
    /// </summary>
    public KumikoPendingCell? Write(PasteErrorBehavior errorBehavior)
    {
        foreach (var cell in _cells.Where(cell => cell is { Skip: false, IsReplaced: true })) Check(cell, cell.Value);

        var writes = new List<KumikoPendingCell>();
        foreach (var cell in _cells.Where(cell => !cell.Skip))
        {
            if (cell.Error == null) writes.Add(cell);
            else if (errorBehavior == PasteErrorBehavior.AbortAll) return cell;
            else _invalid.Add(cell);
        }
        writes.RemoveAll(cell => Equals(cell.Value, cell.OldValue));
        if (writes.Count == 0) return null;

        bool all = errorBehavior == PasteErrorBehavior.AbortAll;
        using (source.BeginUpdate())
        {
            BeginRows(writes);
            int done = 0;
            bool failed = false;
            for (; done < writes.Count && !(failed && all); done++)
            {
                var cell = writes[done];
                if (source.TrySetItemValue(cell.Item, cell.Column, cell.Value, out var error)) continue;
                cell.Refuse(CellValidationResult.Error(error ?? source.Strings.ValueCouldNotBeSaved));
                failed = true;
            }

            // The items check themselves once every new value is in place, so cells that belong together agree
            if (!failed || !all)
            {
                foreach (var cell in writes.Where(cell => cell.Error == null))
                {
                    if (EditSession.ValidateItem(cell.Item, cell.Column) is { IsValid: false } refused)
                    {
                        cell.Refuse(refused);
                        failed = true;
                    }
                }
            }

            // Only the cells of accepted rows may stay: a row is judged without the cells that were refused above
            if (failed && !all) Restore(writes.Where(cell => cell.Error != null));
            var restored = writes.Where(cell => cell.Error != null).ToHashSet();
            if ((!failed || !all) && EndRows(stopAtFirst: all)) failed = true;

            if (failed)
            {
                CancelOpenRows();
                Restore(all ? writes.Take(done) : writes.Where(cell => cell.Error != null && !restored.Contains(cell)));
                if (all) return FirstRefused(writes);
                _invalid.AddRange(writes.Where(cell => cell.Error != null));
            }
        }

        foreach (var cell in writes.Where(cell => cell.Error == null))
            _changes.Add(new KumikoCellChange(cell.Item, cell.Column, cell.OldValue, cell.Value));
        session.RecordChanges(_changes, source); // one step to undo (#363)
        session.RaiseValuesChanged(_changes, source);
        ReportRows();
        return null;
    }

    /// <summary>Writes the values back that the cells had, the last one first.</summary>
    private void Restore(IEnumerable<KumikoPendingCell> cells)
    {
        foreach (var cell in cells.Reverse()) source.TrySetItemValue(cell.Item, cell.Column, cell.OldValue, out _);
    }

    /// <summary>The column's <see cref="KumikoColumn.ClearValue"/>, else null where the type takes it, else the type's default.</summary>
    private static object? EmptyValue(object item, KumikoColumn column)
    {
        if (column.ClearValue != null) return column.ClearValue;
        var type = EditSession.TargetType(item, column, null);
        if (type is not { IsValueType: true } || Nullable.GetUnderlyingType(type) != null) return null;
        if (type.IsEnum) return Enum.ToObject(type, 0);
        return type == typeof(bool) ? false
            : type == typeof(char) ? '\0'
            : type == typeof(DateTime) ? default(DateTime)
            : type == typeof(DateTimeOffset) ? default(DateTimeOffset)
            : type == typeof(DateOnly) ? default(DateOnly)
            : type == typeof(TimeOnly) ? default(TimeOnly)
            : type == typeof(TimeSpan) ? default(TimeSpan)
            : type == typeof(Guid) ? default(Guid)
            : type.IsPrimitive || type == typeof(decimal) ? 0
            : null; // a struct of the app's: the conversion says that a value is required
    }

    /// <summary>The steps of an edit's commit before the write: convert, ask the grid's validator, then the property's attributes.</summary>
    private void Check(KumikoPendingCell cell, object? raw)
    {
        var strings = source.Strings;
        object? value = raw;
        if (raw is string text)
        {
            if (!TryMapChoice(cell.Column, text, out value))
            {
                cell.SetChecked(null, CellValidationResult.Error(strings.EnterValidValue));
                return;
            }
            if (text.Length == 0 && cell.OldValue is null) value = null; // nothing pasted over nothing
        }

        if (value != null || cell.OldValue != null)
        {
            // Clearing a cell without a declared type is always possible: only a new value has to be like the old one
            if (EditSession.TargetType(cell.Item, cell.Column, value == null ? null : cell.OldValue) is { } targetType &&
                !KumikoValueConverter.TryConvert(value, targetType, source.Comparer.Culture, strings, out value, out var conversionError))
            {
                cell.SetChecked(null, CellValidationResult.Error(conversionError ?? strings.EnterValidValue));
                return;
            }
        }
        cell.SetChecked(value, Equals(value, cell.OldValue) ? null : session.CheckValue(cell.RowIndex, cell.ColumnIndex, cell.Item, cell.Column, value, strings));
    }

    /// <summary>
    /// For a column that picks from a list, the value the text stands for: the entry it is the label of, else the one whose
    /// value it is. Returns false when the list does not have it and the editor would not take it either.
    /// </summary>
    private bool TryMapChoice(KumikoColumn column, string text, out object? value)
    {
        value = text;
        if (column.EditorItems == null || column.ColumnType is not (KumikoColumnType.ComboBox or KumikoColumnType.Picker)) return true;

        if (!_choices.TryGetValue(column, out var choices))
        {
            choices = new Dictionary<string, object?>(StringComparer.Create(source.Comparer.Culture, ignoreCase: true));
            var entries = KumikoEditForm.ChoicesOf(column);
            foreach (var entry in entries) choices.TryAdd(entry.Label, entry.Value);
            foreach (var entry in entries)
                choices.TryAdd(Convert.ToString(entry.Value, source.Comparer.Culture) ?? string.Empty, entry.Value);
            _choices[column] = choices;
        }
        if (choices!.TryGetValue(text, out var chosen))
        {
            value = chosen;
            return true;
        }
        return text.Length == 0 || column.EditorAllowsFreeText || column.EditorItemsProvider != null;
    }
}
