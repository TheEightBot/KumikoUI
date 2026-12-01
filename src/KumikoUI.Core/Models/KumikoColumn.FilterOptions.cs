using System.Globalization;
using KumikoUI.Core.Components;

namespace KumikoUI.Core.Models;

// Per-column filter settings (#373): which operators the filter UI offers, the operator a new condition starts with,
// and how this column's filters compare text.
public partial class KumikoColumn
{
    private IReadOnlyList<TextFilterOperator>? _allowedTextFilterOperators;
    private IReadOnlyList<NumericFilterOperator>? _allowedNumericFilterOperators;
    private IReadOnlyList<DateFilterOperator>? _allowedDateFilterOperators;
    private TextFilterOperator? _defaultTextFilterOperator;
    private NumericFilterOperator? _defaultNumericFilterOperator;
    private DateFilterOperator? _defaultDateFilterOperator;
    private CompareOptions? _filterCompareOptions;
    private string? _allowedFilterOperatorsString;
    private KumikoComparer? _filterComparer;

    /// <summary>
    /// The text operators the filter popup offers for this column, in this order. Null (the default), or an empty list,
    /// offers every operator. Only the UI is restricted: a condition set from code with another operator still applies,
    /// and the popup keeps showing the operator of a condition the column already has.
    /// </summary>
    public IReadOnlyList<TextFilterOperator>? AllowedTextFilterOperators
    {
        get => _allowedTextFilterOperators;
        set => SetField(ref _allowedTextFilterOperators, value);
    }

    /// <summary>
    /// The numeric operators the filter popup offers for this column, in this order. Null (the default), or an empty
    /// list, offers every operator. Only the UI is restricted; see <see cref="AllowedTextFilterOperators"/>.
    /// </summary>
    public IReadOnlyList<NumericFilterOperator>? AllowedNumericFilterOperators
    {
        get => _allowedNumericFilterOperators;
        set => SetField(ref _allowedNumericFilterOperators, value);
    }

    /// <summary>
    /// The date operators the filter popup offers for this column, in this order. Null (the default), or an empty list,
    /// offers every operator. Only the UI is restricted; see <see cref="AllowedTextFilterOperators"/>.
    /// </summary>
    public IReadOnlyList<DateFilterOperator>? AllowedDateFilterOperators
    {
        get => _allowedDateFilterOperators;
        set => SetField(ref _allowedDateFilterOperators, value);
    }

    /// <summary>
    /// The text operator a new condition starts with. Null (the default): <see cref="TextFilterOperator.Contains"/>, or
    /// the first of <see cref="AllowedTextFilterOperators"/> when that list does not contain it.
    /// </summary>
    public TextFilterOperator? DefaultTextFilterOperator
    {
        get => _defaultTextFilterOperator;
        set => SetField(ref _defaultTextFilterOperator, value);
    }

    /// <summary>
    /// The numeric operator a new condition starts with. Null (the default): <see cref="NumericFilterOperator.Equals"/>,
    /// or the first of <see cref="AllowedNumericFilterOperators"/> when that list does not contain it.
    /// </summary>
    public NumericFilterOperator? DefaultNumericFilterOperator
    {
        get => _defaultNumericFilterOperator;
        set => SetField(ref _defaultNumericFilterOperator, value);
    }

    /// <summary>
    /// The date operator a new condition starts with. Null (the default): <see cref="DateFilterOperator.Equals"/>, or
    /// the first of <see cref="AllowedDateFilterOperators"/> when that list does not contain it.
    /// </summary>
    public DateFilterOperator? DefaultDateFilterOperator
    {
        get => _defaultDateFilterOperator;
        set => SetField(ref _defaultDateFilterOperator, value);
    }

    /// <summary>
    /// How text compares in this column's filters: its conditions (equals, contains, starts with and the like) and its
    /// value list. Null (the default): <see cref="KumikoSource.StringCompareOptions"/>. Other columns are not affected.
    /// The culture is always the source's <see cref="KumikoSource.Culture"/>. Set <see cref="CompareOptions.None"/> to
    /// match case-sensitively in a source that ignores case.
    /// </summary>
    public CompareOptions? FilterCompareOptions
    {
        get => _filterCompareOptions;
        set => SetField(ref _filterCompareOptions, value);
    }

    /// <summary>
    /// The operators the filter popup offers, as a comma-separated list of names for XAML (for example
    /// <c>"Equals,StartsWith"</c>). The names are parsed against the operator enum of <see cref="ColumnType"/> (text
    /// for Text, ComboBox and Picker; numeric for Numeric and ProgressBar; date for Date, DateTime and Time) into
    /// <see cref="AllowedTextFilterOperators"/>, <see cref="AllowedNumericFilterOperators"/> or
    /// <see cref="AllowedDateFilterOperators"/>. Names are case-insensitive. Null or empty clears the list. If
    /// <see cref="ColumnType"/> changes afterward the names are parsed again for the new type, and names that no longer
    /// fit are dropped.
    /// </summary>
    /// <exception cref="ArgumentException">A name is not an operator of the column's type.</exception>
    public string? AllowedFilterOperatorsString
    {
        get => _allowedFilterOperatorsString;
        set
        {
            var text = string.IsNullOrWhiteSpace(value) ? null : value;
            ApplyAllowedFilterOperators(text, strict: true);
            _allowedFilterOperatorsString = text;
            RaisePropertyChanged(nameof(AllowedFilterOperatorsString));
        }
    }

    /// <summary>
    /// A new condition for this column with its default operators applied: <see cref="DefaultTextFilterOperator"/>,
    /// <see cref="DefaultNumericFilterOperator"/> and <see cref="DefaultDateFilterOperator"/> (or the fallbacks they
    /// describe) and no value. The filter popup starts its operator drop-downs from the same operators.
    /// </summary>
    /// <returns>A new condition that the caller owns.</returns>
    public FilterCondition CreateDefaultFilterCondition() => new()
    {
        TextOperator = (TextFilterOperator)FilterConditionTypes.DefaultOperator(FilterConditionKind.Text, this)!,
        NumericOperator = (NumericFilterOperator)FilterConditionTypes.DefaultOperator(FilterConditionKind.Number, this)!,
        DateOperator = (DateFilterOperator)FilterConditionTypes.DefaultOperator(FilterConditionKind.Date, this)!,
    };

    /// <summary>
    /// The comparer for this column's filters: <paramref name="source"/> when <see cref="FilterCompareOptions"/> is null,
    /// otherwise one with the source's culture and the column's options, cached so a rebuild reuses it.
    /// </summary>
    internal KumikoComparer ResolveFilterComparer(KumikoComparer source)
    {
        if (_filterCompareOptions is not { } options) return source;
        var culture = source.Culture;
        var cached = _filterComparer;
        if (cached != null && cached.Options == options && ReferenceEquals(cached.Culture, culture)) return cached;
        return _filterComparer = new KumikoComparer(culture, options);
    }

    private void ReparseAllowedFilterOperators()
    {
        if (_allowedFilterOperatorsString == null) return;
        _allowedTextFilterOperators = null;
        _allowedNumericFilterOperators = null;
        _allowedDateFilterOperators = null;
        ApplyAllowedFilterOperators(_allowedFilterOperatorsString, strict: false);
    }

    private void ApplyAllowedFilterOperators(string? text, bool strict)
    {
        switch (FilterConditionTypes.OperatorKindOf(_columnType))
        {
            case FilterConditionKind.Text:
                AllowedTextFilterOperators = Parse<TextFilterOperator>(text, strict);
                break;
            case FilterConditionKind.Number:
                AllowedNumericFilterOperators = Parse<NumericFilterOperator>(text, strict);
                break;
            case FilterConditionKind.Date:
                AllowedDateFilterOperators = Parse<DateFilterOperator>(text, strict);
                break;
            default:
                if (strict && text != null)
                    throw new ArgumentException($"A {_columnType} column has no filter operators.");
                break;
        }
    }

    private static List<TEnum>? Parse<TEnum>(string? text, bool strict) where TEnum : struct, Enum
    {
        if (text == null) return null;
        var list = new List<TEnum>();
        foreach (var part in text.Split(','))
        {
            var name = part.Trim();
            if (name.Length == 0) continue;
            if (char.IsLetter(name[0]) && Enum.TryParse<TEnum>(name, ignoreCase: true, out var value) && Enum.IsDefined(value))
            {
                if (!list.Contains(value)) list.Add(value);
            }
            else if (strict)
            {
                throw new ArgumentException(
                    $"'{name}' is not a {typeof(TEnum).Name} operator.");
            }
        }
        return list.Count == 0 ? null : list;
    }
}
