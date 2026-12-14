using System.Globalization;

namespace KumikoUI.Core.Models;

/// <summary>
/// Applies <see cref="Style"/> to the cells whose value matches a comparison (#369): "greater than 100000 in red",
/// "blank", "contains overdue". In XAML, <see cref="Value"/> and <see cref="Value2"/> are text that is converted to the
/// type of the cell's value once (numbers, dates, booleans, enums), not per cell.
/// </summary>
public sealed class KumikoValueRule : KumikoFormatRule
{
    private KumikoRuleOperator _operator;
    private object? _value;
    private object? _value2;
    private Func<object?, bool>? _predicate;
    private KumikoCellStyle _style = new();
    private bool _applyToRow;

    // Value and Value2 converted for the type of the values seen last; recomputed only when that type changes.
    private Type? _convertedFor;
    private object? _converted;
    private object? _converted2;
    private bool _hasNumber, _hasNumber2;
    private KumikoComparer.NumericValue _number, _number2;

    /// <summary>The comparison. Default <see cref="KumikoRuleOperator.Equal"/>.</summary>
    public KumikoRuleOperator Operator
    {
        get => _operator;
        set => Set(ref _operator, value);
    }

    /// <summary>
    /// What the cell's value is compared with, or the text for <see cref="KumikoRuleOperator.Contains"/>,
    /// <see cref="KumikoRuleOperator.StartsWith"/> and <see cref="KumikoRuleOperator.EndsWith"/>. A text from XAML is
    /// converted to the type of the cell's value (invariant culture) the first time a cell of that type is evaluated.
    /// </summary>
    public object? Value
    {
        get => _value;
        set { if (Set(ref _value, value)) _convertedFor = null; }
    }

    /// <summary>The upper bound of <see cref="KumikoRuleOperator.Between"/>, converted like <see cref="Value"/>.</summary>
    public object? Value2
    {
        get => _value2;
        set { if (Set(ref _value2, value)) _convertedFor = null; }
    }

    /// <summary>
    /// A code alternative to <see cref="Operator"/>: it receives the cell's value and returns whether the rule applies.
    /// It wins when set. It runs for every visible cell every frame, so keep it cheap and allocation-free.
    /// </summary>
    public Func<object?, bool>? Predicate
    {
        get => _predicate;
        set => Set(ref _predicate, value);
    }

    /// <summary>
    /// The style applied to a matching cell: only the members it sets (background, text color, font, padding,
    /// alignment, border) override. Never null; assigning null gives an empty style.
    /// </summary>
    public KumikoCellStyle Style
    {
        get => _style;
        set => Set(ref _style, value ?? new KumikoCellStyle());
    }

    /// <summary>
    /// Whether a match styles the whole row of the cell instead of the cell: its background, text color, font and border
    /// become the row's. A style set by <see cref="KumikoStyle.RowStyleResolver"/> still wins. Default false.
    /// </summary>
    public bool ApplyToRow
    {
        get => _applyToRow;
        set => Set(ref _applyToRow, value);
    }

    /// <summary>Whether a cell with this value and display text matches.</summary>
    internal bool Matches(object? value, string text, KumikoComparer comparer)
    {
        if (_predicate != null) return _predicate(value);
        switch (_operator)
        {
            case KumikoRuleOperator.IsBlank: return IsBlank(value, text);
            case KumikoRuleOperator.IsNotBlank: return !IsBlank(value, text);
            case KumikoRuleOperator.Contains: return _value != null && text.Length > 0 && comparer.TextContains(text, ValueText());
            case KumikoRuleOperator.StartsWith: return _value != null && comparer.TextStartsWith(text, ValueText());
            case KumikoRuleOperator.EndsWith: return _value != null && comparer.TextEndsWith(text, ValueText());
        }

        if (value == null || _value == null) return _operator switch
        {
            KumikoRuleOperator.Equal => value == null && _value == null,
            KumikoRuleOperator.NotEqual => !(value == null && _value == null),
            _ => false
        };

        Prepare(value.GetType());
        int c;
        if (!Compare(value, _converted, _hasNumber, _number, comparer, out c)) return _operator == KumikoRuleOperator.NotEqual;

        switch (_operator)
        {
            case KumikoRuleOperator.Equal: return c == 0;
            case KumikoRuleOperator.NotEqual: return c != 0;
            case KumikoRuleOperator.Less: return c < 0;
            case KumikoRuleOperator.LessOrEqual: return c <= 0;
            case KumikoRuleOperator.Greater: return c > 0;
            case KumikoRuleOperator.GreaterOrEqual: return c >= 0;
            case KumikoRuleOperator.Between:
                if (c < 0 || _value2 == null) return false;
                return Compare(value, _converted2, _hasNumber2, _number2, comparer, out int upper) && upper <= 0;
            default: return false;
        }
    }

    private string ValueText() => _value as string ?? Convert.ToString(_value, CultureInfo.InvariantCulture) ?? string.Empty;

    private static bool IsBlank(object? value, string text) =>
        value == null || (value is string s ? string.IsNullOrWhiteSpace(s) : text.Length == 0);

    /// <summary>Compares a cell value with a rule value: numbers as numbers, text with the grid's culture, else generally.</summary>
    private static bool Compare(object value, object? other, bool otherIsNumber, KumikoComparer.NumericValue otherNumber,
        KumikoComparer comparer, out int result)
    {
        result = 0;
        if (other == null) return false;
        if (otherIsNumber && KumikoComparer.TryGetNumber(value, out var number))
        {
            result = number.CompareTo(otherNumber);
            return true;
        }

        if (value is string text && other is string otherText)
        {
            result = comparer.CompareText(text, otherText);
            return true;
        }

        if (value.GetType() != other.GetType() || value is not IComparable) return false;
        try { result = comparer.Compare(value, other); return true; }
        catch (ArgumentException) { return false; }
    }

    /// <summary>Converts <see cref="Value"/> and <see cref="Value2"/> for cell values of this type, once per type.</summary>
    private void Prepare(Type valueType)
    {
        if (_convertedFor == valueType) return;
        _convertedFor = valueType;
        _converted = ConvertTo(_value, valueType);
        _converted2 = ConvertTo(_value2, valueType);
        _hasNumber = _converted != null && KumikoComparer.TryGetNumber(_converted, out _number);
        _hasNumber2 = _converted2 != null && KumikoComparer.TryGetNumber(_converted2, out _number2);
    }

    private static object? ConvertTo(object? value, Type type)
    {
        if (value == null) return null;
        type = Nullable.GetUnderlyingType(type) ?? type;
        // Only text (from XAML) needs converting; a number or date set in code is compared as it is
        if (value is not string text || type == typeof(string)) return value;

        var invariant = CultureInfo.InvariantCulture;
        try
        {
            if (type.IsEnum) return Enum.TryParse(type, text, ignoreCase: true, out var e) ? e : value;
            if (type == typeof(DateTime)) return DateTime.TryParse(text, invariant, DateTimeStyles.None, out var dt) ? dt : value;
            if (type == typeof(DateTimeOffset)) return DateTimeOffset.TryParse(text, invariant, DateTimeStyles.None, out var dto) ? dto : value;
            if (type == typeof(DateOnly)) return DateOnly.TryParse(text, invariant, DateTimeStyles.None, out var d) ? d : value;
            if (type == typeof(TimeOnly)) return TimeOnly.TryParse(text, invariant, DateTimeStyles.None, out var t) ? t : value;
            if (type == typeof(TimeSpan)) return TimeSpan.TryParse(text, invariant, out var ts) ? ts : value;
            if (type == typeof(bool)) return bool.TryParse(text, out var b) ? b : value;
            if (type == typeof(Guid)) return Guid.TryParse(text, out var g) ? g : value;
            if (type.IsPrimitive || type == typeof(decimal))
                return decimal.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, invariant, out var n) ? n : value;
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
        {
            return value;
        }
        return value;
    }
}
