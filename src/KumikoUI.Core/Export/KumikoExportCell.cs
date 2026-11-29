using KumikoUI.Core.Models;

namespace KumikoUI.Core.Export;

/// <summary>One cell of an exported row: the value and the text a format writes for it.</summary>
public readonly struct KumikoExportCell
{
    internal KumikoExportCell(object? value, string text, SummaryType? summaryType = null, KumikoCellStyle? style = null,
        bool isSkipped = false)
    {
        Value = value;
        _text = text;
        SummaryType = summaryType;
        Style = style;
        IsSkipped = isSkipped;
    }

    private readonly string? _text;

    /// <summary>
    /// The cell's value as the column reads it (a number, date, boolean, string and so on), or <c>null</c>. For a
    /// header, group header or title cell it is that text. Typed writers use it; text writers use <see cref="Text"/>.
    /// </summary>
    public object? Value { get; }

    /// <summary>
    /// The cell's text: the display text in the export culture for <see cref="KumikoExportValueMode.DisplayText"/>, or
    /// the invariant, round-trippable text of <see cref="Value"/> for <see cref="KumikoExportValueMode.RawValue"/>.
    /// Never <c>null</c>; empty for a missing value.
    /// </summary>
    public string Text => _text ?? string.Empty;

    /// <summary>
    /// For a value cell of a group or table summary row, the summary type of the aggregate in <see cref="Value"/> (the
    /// first one when several aggregates share the column); otherwise <c>null</c>. A typed writer uses it to choose a
    /// format: a sum, average, minimum or maximum is in the column's unit, a count is not.
    /// </summary>
    public SummaryType? SummaryType { get; }

    /// <summary>
    /// The cell's look, set only when <see cref="KumikoExportOptions.ApplyCellStyles"/> is on (the style the grid would draw,
    /// or the one an <see cref="KumikoExportOptions.ExportingCell"/> callback chose), otherwise <c>null</c>. A writer that
    /// supports styles (Excel, PDF) applies it over the look of the row; others ignore it. The instance can be reused for
    /// the next row, so a writer reads it before asking for the next row.
    /// </summary>
    public KumikoCellStyle? Style { get; }

    /// <summary>Whether an <see cref="KumikoExportOptions.ExportingCell"/> callback skipped the cell: <see cref="Value"/> is <c>null</c> and <see cref="Text"/> empty.</summary>
    public bool IsSkipped { get; }
}
