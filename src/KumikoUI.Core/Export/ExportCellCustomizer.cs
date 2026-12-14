using KumikoUI.Core.Models;

namespace KumikoUI.Core.Export;

/// <summary>
/// Runs the options' <see cref="KumikoExportOptions.ExportingCell"/> callback and resolvers over the cells of a row the
/// snapshot has filled, before a format writer sees it. One per enumeration; it owns the reused
/// <see cref="KumikoExportingCell"/> and one reused effective style per column, so no cell allocates.
/// </summary>
internal sealed class ExportCellCustomizer
{
    private readonly KumikoExportColumn[] _columns;
    private readonly KumikoExportOptions _options;
    private readonly KumikoComparer _comparer;
    private readonly KumikoStrings _strings;
    private readonly bool _raw;
    private readonly bool _styles;
    private readonly KumikoExportingCell _cell;
    private readonly KumikoCellStyle?[] _effective;

    public ExportCellCustomizer(KumikoExportColumn[] columns, KumikoExportOptions options, KumikoComparer comparer,
        KumikoStrings strings, bool raw, string formatName)
    {
        _columns = columns;
        _options = options;
        _comparer = comparer;
        _strings = strings;
        _raw = raw;
        _styles = options.ApplyCellStyles;
        _cell = new KumikoExportingCell(formatName);
        _effective = new KumikoCellStyle?[columns.Length];
    }

    /// <summary>Whether the options ask for any customization: a callback, or styles to carry.</summary>
    public static bool IsNeeded(KumikoExportOptions options) =>
        options.ExportingCell != null || options.ApplyCellStyles;

    public void Apply(KumikoExportRow row)
    {
        var kind = row.Kind;
        var item = kind == KumikoExportRowKind.Data ? row.DataItem : null;
        KumikoRowStyle? rowStyle = null;
        if (_styles && item != null && _options.RowStyleResolver is { } rowResolver) rowStyle = rowResolver(item);

        var callback = _options.ExportingCell;
        int count = kind == KumikoExportRowKind.GroupHeader ? 1 : row.Count;
        for (int c = 0; c < count; c++)
        {
            var cell = row[c];
            var column = _columns[c];
            var style = _styles && item != null ? ResolveStyle(item, column, c, rowStyle) : null;

            if (callback == null)
            {
                if (!ReferenceEquals(style, cell.Style))
                    row.Replace(c, new KumikoExportCell(cell.Value, cell.Text, cell.SummaryType, style));
                continue;
            }

            var ec = _cell;
            ec.Begin(kind, item, kind == KumikoExportRowKind.GroupHeader ? null : column.Column, c, cell.Value, cell.Text, style);
            callback(ec);
            row.Replace(c, Result(ec, cell, column, kind));
        }
    }

    private KumikoExportCell Result(KumikoExportingCell ec, in KumikoExportCell original, KumikoExportColumn column,
        KumikoExportRowKind kind)
    {
        var style = _styles ? ec.Style : null;
        if (ec.Skip) return new KumikoExportCell(null, string.Empty, null, style, isSkipped: true);

        object? value = ec.Value;
        string text = ec.Text;
        bool valueChanged = !Equals(value, ec.OriginalValue);
        bool textChanged = !string.Equals(text, ec.OriginalText, StringComparison.Ordinal);
        if (!valueChanged && !textChanged) return new KumikoExportCell(value, text, original.SummaryType, style);

        if (valueChanged && !textChanged)
        {
            text = kind is KumikoExportRowKind.Header or KumikoExportRowKind.GroupHeader
                ? value?.ToString() ?? string.Empty
                : KumikoExportSnapshot.FormatText(value, column, _comparer, _strings, _raw);
        }
        else if (textChanged && !valueChanged)
        {
            value = text;
        }

        // A summary type describes the value the grid computed; a changed cell no longer has it.
        return new KumikoExportCell(value, text, null, style);
    }

    /// <summary>
    /// The style of a data cell: the cell resolver's values over the column's own style, with the row resolver's
    /// background, text color and font under both (the order the grid draws them in). Returns the column's style itself
    /// when nothing overrides it, otherwise the column's reused instance.
    /// </summary>
    private KumikoCellStyle? ResolveStyle(object item, KumikoExportColumn column, int index, KumikoRowStyle? rowStyle)
    {
        var columnStyle = column.ColumnStyle;
        KumikoCellStyle? cellStyle = column.Column != null && _options.CellStyleResolver is { } resolver
            ? resolver(item, column.Column)
            : null;
        bool rowOverrides = rowStyle != null && rowStyle.HasOverrides;
        if (cellStyle == null && !rowOverrides) return columnStyle;

        var effective = _effective[index] ??= new KumikoCellStyle();
        effective.BackgroundColor = cellStyle?.BackgroundColor ?? columnStyle?.BackgroundColor ?? rowStyle?.BackgroundColor;
        effective.TextColor = cellStyle?.TextColor ?? columnStyle?.TextColor ?? rowStyle?.TextColor;
        effective.Font = cellStyle?.Font ?? columnStyle?.Font ?? rowStyle?.Font;
        effective.Padding = cellStyle?.Padding ?? columnStyle?.Padding;
        effective.TextAlignment = cellStyle?.TextAlignment ?? columnStyle?.TextAlignment;
        return effective;
    }
}
