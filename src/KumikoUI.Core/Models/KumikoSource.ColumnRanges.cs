namespace KumikoUI.Core.Models;

// Column ranges for color scales, data bars and icon sets (#369): the lowest and highest numeric value of a column over
// the rows of the view. The scan runs once when the content changed (a rebuild, a collection or item change), on the
// first frame that needs it; a frame of unchanged data reads the stored numbers and scans nothing.
public sealed partial class KumikoSource
{
    /// <summary>
    /// Brings the range of every column that has a scale, bar or icon set up to date with <see cref="ContentVersion"/>.
    /// A column without such a rule costs a flag check. Called once per frame by the renderer.
    /// </summary>
    internal void EnsureColumnRanges()
    {
        var columns = _columns;
        for (int c = 0; c < columns.Count; c++)
        {
            var column = columns[c];
            if (!column.NeedsRange || column.RangeVersion == ContentVersion) continue;
            ComputeColumnRange(column);
            column.RangeVersion = ContentVersion;
        }
    }

    private void ComputeColumnRange(KumikoColumn column)
    {
        double min = double.PositiveInfinity, max = double.NegativeInfinity;
        int rows = RowCount;
        for (int row = NextLoadedRow(0); row < rows; row = NextLoadedRow(row + 1)) // of a virtual source, the loaded rows (#360)
        {
            if (IsNonDataRow(row)) continue;
            var value = ReadColumnValue(GetItem(row), column);
            if (value == null || !KumikoComparer.TryGetNumber(value, out var number)) continue;
            double d = number.AsDouble;
            if (double.IsNaN(d) || double.IsInfinity(d)) continue;
            if (d < min) min = d;
            if (d > max) max = d;
        }

        column.HasRange = min <= max;
        column.RangeMin = column.HasRange ? min : 0d;
        column.RangeMax = column.HasRange ? max : 0d;
    }

    /// <summary>
    /// The text a screen reader should announce for a cell: its display text, followed by the level of its icon
    /// (<see cref="KumikoStrings.IconSetLow"/>, <see cref="KumikoStrings.IconSetMedium"/> or
    /// <see cref="KumikoStrings.IconSetHigh"/>) when a <see cref="KumikoIconSetRule"/> draws one (#369).
    /// </summary>
    /// <param name="visibleRow">The visible row.</param>
    /// <param name="column">The cell's column.</param>
    public string GetCellAnnouncementText(int visibleRow, KumikoColumn column)
    {
        string text = GetCellDisplayText(visibleRow, column);
        if (!column.HasIconRule || visibleRow < 0 || visibleRow >= RowCount || IsNonDataRow(visibleRow)) return text;

        EnsureColumnRanges();
        var value = ReadColumnValue(GetItem(visibleRow), column);
        if (value == null || !KumikoComparer.TryGetNumber(value, out var number)) return text;
        for (int i = 0; i < column.FormatRuleCount; i++)
        {
            if (column.FormatRuleAt(i) is not KumikoIconSetRule rule) continue;
            if (!rule.TryGetLevel(number.AsDouble, column, out int level)) continue;
            string name = level == 0 ? Strings.IconSetLow : level == 1 ? Strings.IconSetMedium : Strings.IconSetHigh;
            return text.Length == 0 ? name : string.Format(Culture, Strings.AnnounceCellWithLevel, text, name);
        }
        return text;
    }
}
