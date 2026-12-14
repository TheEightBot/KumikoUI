using System.Globalization;
using KumikoUI.Core.Components;

namespace KumikoUI.Core.Models;

// The active filters in words (#374): the filter panel's text. Built when it is asked for after a change and kept
// until a filter, the columns, the strings or the culture change, so drawing the panel allocates nothing.
public partial class KumikoSource
{
    private const int SummaryValues = 3;

    private string? _filterSummary;
    private KumikoColumn[]? _filterSummaryColumns;
    private KumikoStrings? _filterSummaryStrings;
    private CultureInfo? _filterSummaryCulture;

    /// <summary>
    /// One line that says what filters the rows, in <see cref="Strings"/> and <see cref="Culture"/>: the column filters
    /// in on-screen order (hidden columns last), the filter expression (<see cref="SetFilterExpression"/>), the filter
    /// predicate (<see cref="SetFilter"/>, as <see cref="KumikoStrings.FilterPanelCustomFilter"/>) and a search that hides
    /// rows (<see cref="SearchFiltersRows"/>). For example "Department is Sales, Marketing and Salary &gt; 50,000". A
    /// value list names up to three values and counts the rest. Empty when nothing is filtered
    /// (<see cref="IsFiltered"/>). The same string is returned until something it depends on changes.
    /// </summary>
    /// <returns>The summary, or an empty string.</returns>
    public string GetFilterSummary()
    {
        var columns = DisplayColumnArray;
        var culture = Comparer.Culture;
        if (_filterSummary == null || !ReferenceEquals(columns, _filterSummaryColumns) ||
            !ReferenceEquals(_strings, _filterSummaryStrings) || !ReferenceEquals(culture, _filterSummaryCulture))
        {
            _filterSummaryColumns = columns;
            _filterSummaryStrings = _strings;
            _filterSummaryCulture = culture;
            _filterSummary = IsFiltered ? BuildFilterSummary(columns) : string.Empty;
        }
        return _filterSummary;
    }

    /// <summary>A filter, or something a filter's text shows, changed.</summary>
    private void InvalidateFilterSummary() => _filterSummary = null;

    /// <summary>The filtered columns, after <see cref="FilterChanging"/> was raised for each, without those it kept.</summary>
    private List<KumikoColumn> ColumnsToClear()
    {
        var columns = _columns.FindAll(column => column.ActiveFilter != null);
        if (FilterChanging == null) return columns;
        columns.RemoveAll(column =>
        {
            var args = new FilterChangingEventArgs(column, null);
            FilterChanging?.Invoke(this, args);
            return args.Cancel;
        });
        return columns;
    }

    /// <summary>A part of the summary, and how it joins its own parts (null for a single one), which decides about parentheses.</summary>
    private readonly record struct SummaryPart(string Text, FilterCombination? JoinedBy = null);

    private string BuildFilterSummary(KumikoColumn[] displayed)
    {
        var parts = new List<SummaryPart>();
        foreach (var column in displayed)
            AddColumnFilter(parts, column);
        foreach (var column in _columns)
            if (!column.IsVisible) AddColumnFilter(parts, column);
        if (_filterExpression != null && IsFilterExpressionActive && ExpressionPart(_filterExpression) is { } expression)
            parts.Add(expression);
        if (_filterPredicate != null) parts.Add(new SummaryPart(_strings.FilterPanelCustomFilter));
        if (_searchFiltersRows && _searchText.Length > 0)
            parts.Add(new SummaryPart(Phrase(_strings.FilterPanelSearch, _searchText)));
        return Join(parts, FilterCombination.And)?.Text ?? string.Empty;
    }

    private void AddColumnFilter(List<SummaryPart> parts, KumikoColumn column)
    {
        if (column.ActiveFilter is not { IsActive: true } filter) return;
        string name = KumikoAnnouncements.ColumnName(_strings, column, _columns.IndexOf(column));

        if (filter.SelectedValues is { } selected)
            parts.Add(new SummaryPart(Phrase(_strings.FilterPanelValueList, name, ValueList(selected))));
        if (filter.PredefinedFilterNames is { Count: > 0 } names && column.PredefinedFiltersOrNull is { } defined)
        {
            var labels = new List<string>();
            foreach (var predefined in defined)
                if (names.Contains(predefined.Name))
                    labels.Add(string.IsNullOrEmpty(predefined.Text) ? predefined.Name : predefined.Text);
            if (labels.Count > 0)
                parts.Add(new SummaryPart(Phrase(_strings.FilterPanelValueList, name, FirstValues(labels))));
        }
        if (filter.Condition1 is not { } first) return;
        var condition = new SummaryPart(ConditionText(column, name, first));
        if (filter.Condition2 is not { } second) parts.Add(condition);
        else if (filter.Combination == FilterCombination.And) // one more "and" in the line
        {
            parts.Add(condition);
            parts.Add(new SummaryPart(ConditionText(column, name, second)));
        }
        else
            parts.Add(Join(new() { condition, new SummaryPart(ConditionText(column, name, second)) }, filter.Combination)!.Value);
    }

    /// <summary>A node of the filter expression; null for one that filters nothing (no such column, an empty group).</summary>
    private SummaryPart? ExpressionPart(KumikoFilterExpression node)
    {
        SummaryPart? part = null;
        if (node.Condition is { } condition)
        {
            foreach (var column in _columns)
            {
                if (column.LayoutKey != node.ColumnKey) continue;
                part = new SummaryPart(ConditionText(column,
                    KumikoAnnouncements.ColumnName(_strings, column, _columns.IndexOf(column)), condition));
                break;
            }
        }
        else
        {
            var parts = new List<SummaryPart>();
            foreach (var child in node.Children)
                if (ExpressionPart(child) is { } childPart) parts.Add(childPart);
            part = Join(parts, node.Combination);
        }
        return part is { } found && node.IsNegated ? new SummaryPart(Phrase(_strings.FilterPanelNot, found.Text)) : part;
    }

    private SummaryPart? Join(List<SummaryPart> parts, FilterCombination combination)
    {
        if (parts.Count == 0) return null;
        if (parts.Count == 1) return parts[0];
        var texts = parts.Select(part => part.JoinedBy is { } inner && inner != combination ? $"({part.Text})" : part.Text);
        string format = combination == FilterCombination.And ? _strings.FilterPanelAnd : _strings.FilterPanelOr;
        return new SummaryPart(texts.Aggregate((text, next) => Phrase(format, text, next)), combination);
    }

    private string ConditionText(KumikoColumn column, string name, FilterCondition condition)
    {
        var op = FilterRowCells.OperatorOf(column, condition);
        string value = op is null or NumericFilterOperator or DateFilterOperator && condition.Value is not (null or string)
            ? FormatCellValue(condition.Value, column) // as the cells show it: 50,000
            : FilterRowCells.ValueText(column, condition.Value, this);
        return op switch
        {
            TextFilterOperator.Contains => Phrase(_strings.FilterPanelContains, name, value),
            TextFilterOperator.NotContains => Phrase(_strings.FilterPanelNotContains, name, value),
            TextFilterOperator.StartsWith => Phrase(_strings.FilterPanelStartsWith, name, value),
            TextFilterOperator.EndsWith => Phrase(_strings.FilterPanelEndsWith, name, value),
            TextFilterOperator.Empty => Phrase(_strings.FilterPanelEmpty, name),
            TextFilterOperator.NotEmpty => Phrase(_strings.FilterPanelNotEmpty, name),
            null => $"{name} = {value}", // a Boolean column's condition
            _ => $"{name} {FilterRowCells.Symbol(op)} {value}",
        };
    }

    private string ValueList(HashSet<string> selected)
    {
        if (selected.Count == 0) return Phrase(_strings.FilterRowValueCount, 0);
        var values = selected.Select(value => value.Length == 0 ? _strings.FilterBlanks : value).ToList();
        values.Sort(StringComparer.Create(Comparer.Culture, ignoreCase: true));
        return FirstValues(values);
    }

    private static string FirstValues(List<string> values) => values.Count <= SummaryValues
        ? string.Join(", ", values)
        : string.Join(", ", values.Take(SummaryValues)) + " +" + (values.Count - SummaryValues);

    private string Phrase(string format, params object[] args) => string.Format(Comparer.Culture, format, args);
}
