using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>
/// A cell about to be written, with its new value or the reason the value was refused. A handler of the event that
/// carries it can write something else (<see cref="Value"/>) or leave the cell alone (<see cref="Skip"/>).
/// </summary>
public sealed class KumikoPendingCell
{
    private object? _value;

    internal KumikoPendingCell(int rowIndex, int columnIndex, object dataItem, KumikoColumn column, string? text, object? oldValue)
    {
        RowIndex = rowIndex;
        ColumnIndex = columnIndex;
        DataItem = dataItem;
        Column = column;
        Text = text;
        OldValue = oldValue;
    }

    /// <summary>The visible row of the cell.</summary>
    public int RowIndex { get; }

    /// <summary>The index of the cell's column in <see cref="KumikoSource.Columns"/>.</summary>
    public int ColumnIndex { get; }

    /// <summary>The cell's data item.</summary>
    public object DataItem { get; }

    /// <summary>The cell's column.</summary>
    public KumikoColumn Column { get; }

    /// <summary>The text the value comes from, or <c>null</c> when it does not come from text.</summary>
    public string? Text { get; }

    /// <summary>The cell's value now.</summary>
    public object? OldValue { get; internal set; }

    /// <summary>
    /// The value to write, converted to the property's type; <c>null</c> when <see cref="Error"/> says the conversion
    /// failed. Set it to write another one, which is then converted and validated like the first.
    /// </summary>
    public object? Value
    {
        get => _value;
        set
        {
            _value = value;
            Validation = null;
            IsReplaced = true;
        }
    }

    /// <summary>Why the value cannot be written, or <c>null</c> when it can.</summary>
    public string? Error => Validation is { IsValid: false } refused ? refused.ErrorMessage ?? string.Empty : null;

    /// <summary>The result of the validation, with a warning that does not stop the write; <c>null</c> when it had nothing to say.</summary>
    public CellValidationResult? Validation { get; private set; }

    /// <summary>Set to <c>true</c> to leave the cell as it is; its error then does not count either.</summary>
    public bool Skip { get; set; }

    /// <summary>Whether a handler set <see cref="Value"/>, so it must be checked.</summary>
    internal bool IsReplaced { get; private set; }

    internal void SetChecked(object? value, CellValidationResult? validation)
    {
        _value = value;
        Validation = validation;
        IsReplaced = false;
    }

    internal void Refuse(CellValidationResult validation) => Validation = validation;
}
