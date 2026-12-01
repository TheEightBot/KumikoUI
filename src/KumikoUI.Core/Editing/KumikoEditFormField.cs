using System.ComponentModel;
using System.Globalization;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

/// <summary>
/// One labeled editor of a <see cref="KumikoEditForm"/>, built from a column (#364). It holds the pending value: setting
/// <see cref="Value"/> (or <see cref="Text"/>, or <see cref="SelectedChoiceIndex"/>) changes nothing on the item until the
/// form commits. Host editors bind to it; it raises <see cref="PropertyChanged"/> for every property that changes.
/// </summary>
public sealed class KumikoEditFormField : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs ValueChangedArgs = new(nameof(Value));
    private static readonly PropertyChangedEventArgs TextChangedArgs = new(nameof(Text));
    private static readonly PropertyChangedEventArgs ChoiceChangedArgs = new(nameof(SelectedChoiceIndex));
    private static readonly PropertyChangedEventArgs DirtyChangedArgs = new(nameof(IsDirty));
    private static readonly PropertyChangedEventArgs ErrorChangedArgs = new(nameof(Error));
    private static readonly PropertyChangedEventArgs HasErrorChangedArgs = new(nameof(HasError));

    private readonly CultureInfo _culture;
    private readonly object? _initialValue;
    private object? _value;
    private string? _error;

    // A warning is shown once; committing the same value again accepts it (as the in-cell editor does)
    internal bool WarningShown;
    internal object? WarnedValue;

    internal KumikoEditFormField(
        KumikoColumn column, int columnIndex, KumikoEditFormFieldKind kind, string label, bool isReadOnly,
        object? originalValue, IReadOnlyList<KumikoEditFormChoice> choices, CultureInfo culture)
    {
        Column = column;
        ColumnIndex = columnIndex;
        Kind = kind;
        Label = label;
        IsReadOnly = isReadOnly;
        OriginalValue = originalValue;
        Choices = choices;
        _culture = culture;
        _initialValue = _value = ToEditorValue(kind, originalValue, culture);
    }

    /// <summary>The column the field was built from.</summary>
    public KumikoColumn Column { get; }

    /// <summary>The index of <see cref="Column"/> in the source's <see cref="KumikoSource.Columns"/>.</summary>
    internal int ColumnIndex { get; }

    /// <summary>The field's label: the column's <see cref="KumikoColumn.Header"/>, or its property name without one.</summary>
    public string Label { get; }

    /// <summary>The kind of editor the field needs. It decides what <see cref="Value"/> holds.</summary>
    public KumikoEditFormFieldKind Kind { get; }

    /// <summary>
    /// Whether the field only shows its value: the column is read-only, the grid is read-only, or the value cannot be
    /// written (no setter, a computed property, a time column holding a duration). Setting <see cref="Value"/> on a
    /// read-only field does nothing.
    /// </summary>
    public bool IsReadOnly { get; }

    /// <summary>For a <see cref="KumikoEditFormFieldKind.Boolean"/> field, whether null (indeterminate) is a value.</summary>
    public bool IsThreeState => Column.IsThreeState;

    /// <summary>The earliest date a date field accepts (<see cref="KumikoColumn.EditorMinDate"/>), or null.</summary>
    public DateTime? MinDate => Column.EditorMinDate;

    /// <summary>The latest date a date field accepts (<see cref="KumikoColumn.EditorMaxDate"/>), or null.</summary>
    public DateTime? MaxDate => Column.EditorMaxDate;

    /// <summary>Whether a time field shows a 24-hour clock, as the column's cells do in the grid's culture.</summary>
    public bool Use24HourTime => Column.UsesTwentyFourHourTime(_culture);

    /// <summary>
    /// The items of a <see cref="KumikoEditFormFieldKind.Choice"/> field, from the column's
    /// <see cref="KumikoColumn.EditorItems"/>; empty for other kinds.
    /// </summary>
    public IReadOnlyList<KumikoEditFormChoice> Choices { get; }

    /// <summary>The item's value of the property when the form was built, as the property holds it.</summary>
    public object? OriginalValue { get; }

    /// <summary>
    /// The pending value, as the field's editor holds it (see <see cref="KumikoEditFormFieldKind"/>): the text of a text
    /// or numeric field, a <see cref="bool"/> (or null) for a check box, a <see cref="DateTime"/> for a date, a
    /// <see cref="TimeSpan"/> for a time, the chosen item's value for a choice. The form converts it to the property
    /// type when it commits. A change clears <see cref="Error"/>.
    /// </summary>
    public object? Value
    {
        get => _value;
        set
        {
            if (IsReadOnly || Equals(_value, value)) return;
            bool wasDirty = IsDirty;
            _value = value;
            Raise(ValueChangedArgs);
            Raise(TextChangedArgs);
            if (Kind == KumikoEditFormFieldKind.Choice) Raise(ChoiceChangedArgs);
            if (wasDirty != IsDirty) Raise(DirtyChangedArgs);
            SetError(null);
        }
    }

    /// <summary>
    /// <see cref="Value"/> as text, for a text box: the text itself for a text or numeric field, otherwise the value
    /// formatted in the grid's culture (empty for null). Setting it sets <see cref="Value"/> to the text, which the form
    /// parses on commit.
    /// </summary>
    public string Text
    {
        get
        {
            var value = _value;
            return value switch
            {
                null => string.Empty,
                string text => text,
                IFormattable formattable => formattable.ToString(null, _culture),
                _ => value.ToString() ?? string.Empty,
            };
        }
        set => Value = value ?? string.Empty;
    }

    /// <summary>
    /// The index in <see cref="Choices"/> of the item whose value <see cref="Value"/> is, or -1 when it is none of them.
    /// Setting it chooses that item (-1 clears the value).
    /// </summary>
    public int SelectedChoiceIndex
    {
        get
        {
            for (int i = 0; i < Choices.Count; i++)
            {
                if (Equals(Choices[i].Value, _value)) return i;
            }
            return -1;
        }
        set => Value = value >= 0 && value < Choices.Count ? Choices[value].Value : null;
    }

    /// <summary>Whether <see cref="Value"/> differs from the value the field started with.</summary>
    public bool IsDirty => !Equals(_value, _initialValue);

    /// <summary>
    /// The message of the last commit that refused this field (a value that does not convert, a validator's error or
    /// warning, the item's own validation), or null.
    /// </summary>
    public string? Error => _error;

    /// <summary>Whether <see cref="Error"/> is set.</summary>
    public bool HasError => _error != null;

    /// <summary>Raised when a property of the field changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void SetError(string? error)
    {
        if (_error == error) return;
        bool had = HasError;
        _error = error;
        Raise(ErrorChangedArgs);
        if (had != HasError) Raise(HasErrorChangedArgs);
    }

    private void Raise(PropertyChangedEventArgs e) => PropertyChanged?.Invoke(this, e);

    /// <summary>The property's value as the field's editor holds it (see <see cref="Value"/>).</summary>
    internal static object? ToEditorValue(KumikoEditFormFieldKind kind, object? value, CultureInfo culture) => kind switch
    {
        KumikoEditFormFieldKind.Text or KumikoEditFormFieldKind.Numeric => CellEditorFactory.FormatForEditing(value, culture),
        KumikoEditFormFieldKind.Boolean => value as bool?,
        KumikoEditFormFieldKind.Date or KumikoEditFormFieldKind.DateTime => value switch
        {
            DateTime dt => dt,
            DateTimeOffset dto => dto.DateTime,
            DateOnly date => date.ToDateTime(TimeOnly.MinValue),
            string text when DateTime.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out var parsed) => parsed,
            _ => null,
        },
        KumikoEditFormFieldKind.Time => value switch
        {
            TimeOnly time => time.ToTimeSpan(),
            TimeSpan span => span,
            DateTime dt => dt.TimeOfDay,
            DateTimeOffset dto => dto.TimeOfDay,
            string text when TimeOnly.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out var parsed) => parsed.ToTimeSpan(),
            _ => null,
        },
        _ => value,
    };
}
