using System.Text;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>
/// Formats grid rows as tab-separated text that spreadsheets paste as a table.
/// </summary>
/// <remarks>
/// The format is Excel's: fields are separated by a tab and every row, the last included, ends with
/// <c>\r\n</c>. A field that contains a tab, a carriage return, a line feed or a double quote is wrapped in
/// double quotes with each embedded quote doubled, so a multi-line or tabbed value stays in its cell.
/// Cells are written as their display text (the column's format applied), hidden columns are skipped and
/// the rest keep their display order. A selection column (<see cref="KumikoColumnType.Selection"/>) or row details column is not copied.
/// The text is not protected against formulas: a cell whose text starts with <c>=</c>, <c>+</c>, <c>-</c> or <c>@</c> can be
/// run by the spreadsheet it is pasted into. <see cref="KumikoInputController.CopyFormulaInjection"/> guards what the grid
/// copies.
/// </remarks>
public static class KumikoTsvFormatter
{
    /// <summary>The text that ends each row.</summary>
    public const string RowSeparator = "\r\n";

    /// <summary>Escapes one field for tab-separated output (see the type remarks for the rules).</summary>
    /// <param name="field">The field text; <c>null</c> is an empty field.</param>
    /// <returns>The field, quoted when it needs to be.</returns>
    public static string EscapeField(string? field)
    {
        return Export.KumikoDelimitedText.EscapeField(field, '\t');
    }

    /// <summary>Formats the given visible rows of <paramref name="source"/>.</summary>
    /// <param name="source">The data source the rows belong to.</param>
    /// <param name="rows">Visible row indices, written in ascending order; group rows and rows out of range are skipped.</param>
    /// <param name="includeHeaders">Whether to start with a row of the column headers.</param>
    /// <returns>The tab-separated text, empty when there is nothing to write.</returns>
    public static string Format(KumikoSource source, IEnumerable<int> rows, bool includeHeaders)
    {
        return Format(source, rows, ColumnsOf(source), includeHeaders);
    }

    /// <summary>The columns in the order the grid shows them: left-frozen pane, scrolling columns, right-frozen pane.</summary>
    internal static IReadOnlyList<KumikoColumn> ColumnsOf(KumikoSource source) =>
        Export.KumikoExportColumns.InPaneOrder(source.Columns.Where(c => c.IsShown && !c.IsChrome));

    /// <summary>Formats the cells of the given visible rows and columns of <paramref name="source"/>.</summary>
    /// <param name="source">The data source the rows belong to.</param>
    /// <param name="rows">Visible row indices, written in ascending order; group rows and rows out of range are skipped.</param>
    /// <param name="columns">The columns, written in this order.</param>
    /// <param name="includeHeaders">Whether to start with a row of the column headers.</param>
    /// <returns>The tab-separated text, empty when there is nothing to write.</returns>
    public static string Format(KumikoSource source, IEnumerable<int> rows, IReadOnlyList<KumikoColumn> columns, bool includeHeaders)
    {
        var ordered = new List<int>(rows);
        ordered.Sort();
        return FormatAscending(source, ordered, columns, includeHeaders);
    }

    /// <summary>
    /// The same for rows that are ascending already, which are read one at a time. The values the text stands for are added
    /// to <paramref name="values"/>.
    /// </summary>
    internal static string FormatAscending(KumikoSource source, IEnumerable<int> ordered, IReadOnlyList<KumikoColumn> columns, bool includeHeaders,
        OwnCopy? values = null, bool guardFormulas = false)
    {
        if (columns.Count == 0) return string.Empty;

        var sb = new StringBuilder();
        if (includeHeaders)
        {
            for (int c = 0; c < columns.Count; c++)
            {
                if (c > 0) sb.Append('\t');
                sb.Append(EscapeField(columns[c].Header));
            }
            sb.Append(RowSeparator);
        }

        int last = -1;
        int written = 0;
        foreach (int row in ordered.Where(r => r >= 0 && r < source.RowCount && !source.IsNonDataRow(r)))
        {
            if (row == last) continue;
            last = row;
            written++;
            var cells = values?.Values != null ? new object?[columns.Count] : null;
            for (int c = 0; c < columns.Count; c++)
            {
                if (c > 0) sb.Append('\t');
                object? value = source.GetCellValue(row, columns[c]);
                if (cells != null) cells[c] = value;
                string text = source.FormatCellValue(value, columns[c]);
                if (guardFormulas && Export.KumikoDelimitedText.IsFormula(value, text)) text = "'" + text;
                sb.Append(EscapeField(text));
            }
            if (cells != null) values!.Add(row, cells);
            sb.Append(RowSeparator);
        }

        // Headers alone are not a copy
        return written > 0 ? sb.ToString() : string.Empty;
    }
}
