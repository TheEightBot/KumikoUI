using System.Globalization;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>What a column's filter row cell edits (#343).</summary>
internal enum FilterRowCellKind
{
    /// <summary>No filter cell: the cell is blank.</summary>
    None,

    /// <summary>A text operator and text (Text and Picker columns).</summary>
    Text,

    /// <summary>A number operator and a number (Numeric and ProgressBar columns).</summary>
    Number,

    /// <summary>A date operator and a date picker (Date columns).</summary>
    Date,

    /// <summary>A date operator and a date and time, or a time, typed in the culture (DateTime and Time columns).</summary>
    DateText,

    /// <summary>One of the column's display values, from a drop-down (ComboBox columns).</summary>
    Choice,

    /// <summary>Checked, unchecked or no filter, one after the other (Boolean columns).</summary>
    Boolean,
}

/// <summary>
/// A column's filter row cell between frames: the operator the user picked, and the text the cell shows, rebuilt only
/// when the filter, the strings or the culture change, so drawing the row allocates nothing.
/// </summary>
internal sealed class FilterRowCellState
{
    /// <summary>The operator picked in the row, boxed; null until one was picked (then the filter's, or the column's default).</summary>
    public object? PickedOperator;

    private string _text = string.Empty;
    private FilterDescription? _filter;
    private FilterCondition? _condition, _condition2;
    private object? _operator, _value;
    private HashSet<string>? _selected;
    private ISet<string>? _predefined;
    private int _selectedCount, _predefinedCount;
    private KumikoStrings? _strings;
    private CultureInfo? _culture;
    private string? _format;
    private bool? _checked;

    /// <summary>For a Boolean cell, what its filter keeps (see <see cref="FilterRowCells.BooleanFilter"/>), cached with the text.</summary>
    public bool? Checked(KumikoColumn column, KumikoSource source) =>
        Text(column, source).Length == 0 ? null : _checked;

    /// <summary>The text for the column's filter; empty when it has none.</summary>
    public string Text(KumikoColumn column, KumikoSource source)
    {
        var filter = FilterRowCells.ActiveFilter(column);
        if (filter == null) return string.Empty;

        var condition = filter.Condition1;
        var op = condition == null ? null : FilterRowCells.OperatorOf(column, condition);
        var culture = source.Comparer.Culture;
        if (!ReferenceEquals(filter, _filter) || !ReferenceEquals(condition, _condition)
            || !ReferenceEquals(filter.Condition2, _condition2) || !Equals(op, _operator) || !Equals(condition?.Value, _value)
            || !ReferenceEquals(filter.SelectedValues, _selected) || (filter.SelectedValues?.Count ?? 0) != _selectedCount
            || !ReferenceEquals(filter.PredefinedFilterNames, _predefined)
            || (filter.PredefinedFilterNames?.Count ?? 0) != _predefinedCount
            || !ReferenceEquals(source.Strings, _strings) || !ReferenceEquals(culture, _culture)
            || !string.Equals(column.DisplayFormat, _format, StringComparison.Ordinal))
        {
            _filter = filter;
            _condition = condition;
            _condition2 = filter.Condition2;
            _operator = op;
            _value = condition?.Value;
            _selected = filter.SelectedValues;
            _selectedCount = filter.SelectedValues?.Count ?? 0;
            _predefined = filter.PredefinedFilterNames;
            _predefinedCount = filter.PredefinedFilterNames?.Count ?? 0;
            _strings = source.Strings;
            _culture = culture;
            _format = column.DisplayFormat;
            _checked = column.ColumnType == KumikoColumnType.Boolean ? FilterRowCells.BooleanFilter(column, source) : null;
            _text = FilterRowCells.BuildText(column, filter, source);
        }
        return _text;
    }
}

/// <summary>
/// The rules of the filter row (#343), shared by the renderer and the input controller: which cell a column gets, where
/// its operator and clear button are, what it shows for a filter, and which filter typed text stands for.
/// </summary>
internal static class FilterRowCells
{
    private const float OperatorWidth = 26f;
    private const float ClearWidth = 24f;

    /// <summary>The cell of a column, given the grid's own <paramref name="allowFiltering"/>.</summary>
    internal static FilterRowCellKind KindOf(KumikoColumn column, bool allowFiltering = true)
    {
        if (!allowFiltering || !column.AllowFiltering || !column.ShowInFilterRow) return FilterRowCellKind.None;
        switch (column.ColumnType)
        {
            case KumikoColumnType.Boolean: return FilterRowCellKind.Boolean;
            case KumikoColumnType.ComboBox: return FilterRowCellKind.Choice;
        }
        if (!column.AllowConditionFilter) return FilterRowCellKind.None;
        return FilterConditionTypes.OperatorKindOf(column.ColumnType) switch
        {
            FilterConditionKind.Text => FilterRowCellKind.Text,
            FilterConditionKind.Number => FilterRowCellKind.Number,
            FilterConditionKind.Date => column.ColumnType == KumikoColumnType.Date ? FilterRowCellKind.Date : FilterRowCellKind.DateText,
            _ => FilterRowCellKind.None,
        };
    }

    /// <summary>Whether the cell has an operator.</summary>
    internal static bool HasOperator(FilterRowCellKind kind) =>
        kind is FilterRowCellKind.Text or FilterRowCellKind.Number or FilterRowCellKind.Date or FilterRowCellKind.DateText;

    /// <summary>The column's filter when it filters anything, else null.</summary>
    internal static FilterDescription? ActiveFilter(KumikoColumn column) =>
        column.ActiveFilter is { IsActive: true } filter ? filter : null;

    /// <summary>
    /// Whether the cell can edit the filter in place: one condition and nothing else, on a cell with an operator. Any
    /// other filter is shown as a summary, and typing replaces it.
    /// </summary>
    internal static bool IsEditable(FilterDescription filter) =>
        filter is { Condition1: not null, Condition2: null, SelectedValues: null } &&
        filter.PredefinedFilterNames is not { Count: > 0 };

    // ── Geometry ─────────────────────────────────────────────────

    /// <summary>The operator's part of a cell at <paramref name="cell"/>: its left end; empty for a cell without one.</summary>
    internal static KumikoRect OperatorRect(KumikoRect cell, FilterRowCellKind kind, KumikoStyle style) =>
        HasOperator(kind)
            ? new KumikoRect(cell.X, cell.Y, Math.Min(OperatorWidth * style.TextScale, cell.Width * 0.35f), cell.Height)
            : new KumikoRect(cell.X, cell.Y, 0, cell.Height);

    /// <summary>The clear button's part of a cell: its right end while the column is filtered, else empty.</summary>
    internal static KumikoRect ClearRect(KumikoRect cell, bool filtered, KumikoStyle style)
    {
        float width = filtered ? Math.Min(ClearWidth * style.TextScale, cell.Width * 0.3f) : 0f;
        return new KumikoRect(cell.Right - width, cell.Y, width, cell.Height);
    }

    // ── Operators ────────────────────────────────────────────────

    /// <summary>The operator of <paramref name="condition"/> that a column of this type evaluates, boxed.</summary>
    internal static object? OperatorOf(KumikoColumn column, FilterCondition condition) =>
        FilterConditionTypes.OperatorKindOf(column.ColumnType) switch
        {
            FilterConditionKind.Text => TextSymbols.Box(condition.TextOperator),
            FilterConditionKind.Number => NumberSymbols.Box(condition.NumericOperator),
            FilterConditionKind.Date => DateSymbols.Box(condition.DateOperator),
            _ => null,
        };

    /// <summary>
    /// The operator the cell shows and the next typed value uses: the active filter's when the cell can edit it, else
    /// the one picked in the row, else the column's default.
    /// </summary>
    internal static object? CurrentOperator(KumikoColumn column)
    {
        if (ActiveFilter(column) is { } filter && IsEditable(filter)) return OperatorOf(column, filter.Condition1!);
        return column.FilterRowState?.PickedOperator ?? DefaultOperator(column);
    }

    /// <summary>The operator typed text uses: <see cref="CurrentOperator"/>, or the first allowed one that compares with a value; null when none does.</summary>
    internal static object? ValueOperator(KumikoColumn column)
    {
        var current = CurrentOperator(column);
        if (current != null && FilterConditionTypes.NeedsValue(current)) return current;
        var stock = DefaultOperator(column);
        if (stock != null && FilterConditionTypes.NeedsValue(stock)) return stock;
        foreach (var op in Operators(column))
            if (FilterConditionTypes.NeedsValue(op)) return op;
        return null;
    }

    // The column's default operator without allocating: asked for every cell in every frame.
    private static object? DefaultOperator(KumikoColumn column)
    {
        var kind = FilterConditionTypes.OperatorKindOf(column.ColumnType);
        bool plain = kind switch
        {
            FilterConditionKind.Text => column.AllowedTextFilterOperators is null or { Count: 0 },
            FilterConditionKind.Number => column.AllowedNumericFilterOperators is null or { Count: 0 },
            FilterConditionKind.Date => column.AllowedDateFilterOperators is null or { Count: 0 },
            _ => true,
        };
        return kind switch
        {
            FilterConditionKind.Text when plain || column.DefaultTextFilterOperator.HasValue =>
                TextSymbols.Box(column.DefaultTextFilterOperator ?? TextFilterOperator.Contains),
            FilterConditionKind.Number when plain || column.DefaultNumericFilterOperator.HasValue =>
                NumberSymbols.Box(column.DefaultNumericFilterOperator ?? NumericFilterOperator.Equals),
            FilterConditionKind.Date when plain || column.DefaultDateFilterOperator.HasValue =>
                DateSymbols.Box(column.DefaultDateFilterOperator ?? DateFilterOperator.Equals),
            // The stock operator when the column allows it, else the first one it allows
            FilterConditionKind.Text => TextSymbols.Box(StockOrFirst(column.AllowedTextFilterOperators!, TextFilterOperator.Contains)),
            FilterConditionKind.Number => NumberSymbols.Box(StockOrFirst(column.AllowedNumericFilterOperators!, NumericFilterOperator.Equals)),
            FilterConditionKind.Date => DateSymbols.Box(StockOrFirst(column.AllowedDateFilterOperators!, DateFilterOperator.Equals)),
            _ => null,
        };
    }

    private static T StockOrFirst<T>(IReadOnlyList<T> allowed, T stock) where T : struct, Enum
    {
        for (int i = 0; i < allowed.Count; i++)
            if (EqualityComparer<T>.Default.Equals(allowed[i], stock)) return stock;
        return allowed[0];
    }

    /// <summary>The operators the cell's menu offers: the column's allowed ones, with the one in use.</summary>
    internal static IReadOnlyList<object> Operators(KumikoColumn column) =>
        FilterConditionTypes.Operators(FilterConditionTypes.OperatorKindOf(column.ColumnType), column, new[]
        {
            ActiveFilter(column) is { } filter && IsEditable(filter) ? OperatorOf(column, filter.Condition1!) : null,
        });

    /// <summary>The symbol a cell shows for an operator: language neutral, so it needs no translation.</summary>
    internal static string Symbol(object? op) => op switch
    {
        TextFilterOperator.Contains => "*a*",
        TextFilterOperator.NotContains => "!a",
        TextFilterOperator.StartsWith => "a*",
        TextFilterOperator.EndsWith => "*a",
        TextFilterOperator.Empty => "[ ]",
        TextFilterOperator.NotEmpty => "[a]",
        TextFilterOperator.Equals or NumericFilterOperator.Equals or DateFilterOperator.Equals => "=",
        TextFilterOperator.NotEquals or NumericFilterOperator.NotEquals or DateFilterOperator.NotEquals => "≠",
        NumericFilterOperator.LessThan or DateFilterOperator.Before => "<",
        NumericFilterOperator.LessThanOrEqual or DateFilterOperator.BeforeOrEqual => "≤",
        NumericFilterOperator.GreaterThan or DateFilterOperator.After => ">",
        NumericFilterOperator.GreaterThanOrEqual or DateFilterOperator.AfterOrEqual => "≥",
        _ => string.Empty,
    };

    // Boxed once per value: a cell asks for its operator every frame.
    private static readonly BoxedEnum<TextFilterOperator> TextSymbols = new();
    private static readonly BoxedEnum<NumericFilterOperator> NumberSymbols = new();
    private static readonly BoxedEnum<DateFilterOperator> DateSymbols = new();

    private sealed class BoxedEnum<T> where T : struct, Enum
    {
        private readonly T[] _values = Enum.GetValues<T>();
        private readonly object[] _boxes;

        public BoxedEnum() => _boxes = Array.ConvertAll(_values, static v => (object)v);

        public object Box(T value)
        {
            for (int i = 0; i < _values.Length; i++)
                if (EqualityComparer<T>.Default.Equals(_values[i], value)) return _boxes[i];
            return value;
        }
    }

    // ── Text ─────────────────────────────────────────────────────

    /// <summary>The text a cell shows for the column's filter, cached; empty without one.</summary>
    internal static string DisplayText(KumikoColumn column, KumikoSource source) =>
        ActiveFilter(column) == null ? string.Empty : (column.FilterRowState ??= new FilterRowCellState()).Text(column, source);

    internal static string BuildText(KumikoColumn column, FilterDescription filter, KumikoSource source)
    {
        var strings = source.Strings;
        if (filter is { SelectedValues: { } values, Condition1: null } && filter.PredefinedFilterNames is not { Count: > 0 })
        {
            if (values.Count != 1) return string.Format(source.Comparer.Culture, strings.FilterRowValueCount, values.Count);
            string only = values.First();
            return only.Length == 0 ? strings.FilterBlanks : only;
        }
        if (!IsEditable(filter) || !HasOperator(KindForText(column))) return strings.FilterRowCustomFilter;

        var op = OperatorOf(column, filter.Condition1!);
        return FilterConditionTypes.NeedsValue(op)
            ? ValueText(column, filter.Condition1!.Value, source)
            : strings.FilterOperatorLabel(op);
    }

    // A condition set from code shows its value whatever the row lets the user edit
    private static FilterRowCellKind KindForText(KumikoColumn column) =>
        FilterConditionTypes.OperatorKindOf(column.ColumnType) == FilterConditionKind.None ? FilterRowCellKind.None : FilterRowCellKind.Text;

    /// <summary>A condition's value as the cell shows it and as the user would type it.</summary>
    internal static string ValueText(KumikoColumn column, object? value, KumikoSource source)
    {
        var culture = source.Comparer.Culture;
        return (column.ColumnType, value) switch
        {
            (_, null) => string.Empty,
            (KumikoColumnType.Date, DateTime d) => d.ToString("d", culture),
            (KumikoColumnType.Date, DateTimeOffset d) => d.ToString("d", culture),
            (KumikoColumnType.DateTime, DateTime d) => d.TimeOfDay == TimeSpan.Zero ? d.ToString("d", culture) : d.ToString("g", culture),
            (KumikoColumnType.Time, DateTime d) => d.ToString("t", culture),
            (KumikoColumnType.Time, TimeSpan t) when t >= TimeSpan.Zero && t < TimeSpan.FromDays(1) =>
                TimeOnly.FromTimeSpan(t).ToString("t", culture),
            _ => source.Comparer.Format(value),
        };
    }

    /// <summary>For a Boolean cell: whether its filter keeps the checked rows, the unchecked rows, or is something else (null).</summary>
    internal static bool? BooleanFilter(KumikoColumn column, KumikoSource source)
    {
        if (ActiveFilter(column) is not { SelectedValues: { Count: 1 } values, Condition1: null } filter
            || filter.PredefinedFilterNames is { Count: > 0 }) return null;
        foreach (var value in values)
        {
            if (source.Comparer.TextEquals(value, source.FormatCellValue(true, column))) return true;
            if (source.Comparer.TextEquals(value, source.FormatCellValue(false, column))) return false;
        }
        return null;
    }

    // ── From typed text ──────────────────────────────────────────

    private static readonly (string Prefix, NumericFilterOperator Operator)[] NumberPrefixes =
    {
        (">=", NumericFilterOperator.GreaterThanOrEqual), ("<=", NumericFilterOperator.LessThanOrEqual),
        ("<>", NumericFilterOperator.NotEquals), ("!=", NumericFilterOperator.NotEquals),
        ("≥", NumericFilterOperator.GreaterThanOrEqual), ("≤", NumericFilterOperator.LessThanOrEqual),
        ("≠", NumericFilterOperator.NotEquals), (">", NumericFilterOperator.GreaterThan),
        ("<", NumericFilterOperator.LessThan), ("=", NumericFilterOperator.Equals),
    };

    /// <summary>
    /// Reads typed text as the condition of <paramref name="kind"/>. A number may start with an operator
    /// ("&gt;= 1000"), which wins over <paramref name="op"/> when the column offers it.
    /// </summary>
    /// <returns>False, with the message to show in <paramref name="error"/>, when the text is not a value of the kind.</returns>
    internal static bool TryParse(KumikoColumn column, FilterRowCellKind kind, object op, string text, KumikoSource source,
        out FilterCondition? condition, out string? error)
    {
        condition = null;
        error = null;
        if (text.Length == 0 || (kind != FilterRowCellKind.Text && string.IsNullOrWhiteSpace(text))) return true;
        var culture = source.Comparer.Culture;
        switch (kind)
        {
            case FilterRowCellKind.Text:
                condition = FilterConditionTypes.Create(op, text);
                return true;

            case FilterRowCellKind.Number:
                string number = text.Trim();
                foreach (var (prefix, prefixOperator) in NumberPrefixes)
                {
                    if (!number.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    object boxed = NumberSymbols.Box(prefixOperator);
                    if (!Operators(column).Contains(boxed)) break; // not offered: reported as not a number below
                    op = boxed;
                    number = number[prefix.Length..].Trim();
                    break;
                }
                if (!double.TryParse(number, NumberStyles.Float | NumberStyles.AllowThousands, culture, out double d))
                {
                    error = source.Strings.EnterNumber;
                    return false;
                }
                condition = FilterConditionTypes.Create(op, d);
                return true;

            case FilterRowCellKind.DateText when column.ColumnType == KumikoColumnType.Time:
                if (TimeOnly.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out var time))
                {
                    condition = FilterConditionTypes.Create(op, time.ToTimeSpan());
                    return true;
                }
                error = source.Strings.EnterValidValue;
                return false;

            default:
                if (DateTime.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out var date))
                {
                    condition = FilterConditionTypes.Create(op, date);
                    return true;
                }
                error = source.Strings.EnterDate;
                return false;
        }
    }
}
