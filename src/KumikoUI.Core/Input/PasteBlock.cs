using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>One field of a pasted block.</summary>
/// <param name="Text">The text, as the cell it was copied from showed it.</param>
/// <param name="From">The column the grid itself copied it from, or null for text from elsewhere.</param>
/// <param name="Value">With <paramref name="From"/>, the exact value of that cell.</param>
internal readonly record struct PasteField(string Text, KumikoColumn? From = null, object? Value = null);

/// <summary>The rows and fields a paste writes (#350): the clipboard's text, or the values the grid's own last copy stands for.</summary>
internal sealed class PasteBlock
{
    private readonly PasteField[][] _rows;

    private PasteBlock(PasteField[][] rows)
    {
        _rows = rows;
        Width = rows.Length == 0 ? 0 : rows.Max(row => row.Length);
    }

    public int Height => _rows.Length;
    public int Width { get; }

    /// <summary>The fields of a row; text from elsewhere can have shorter ones.</summary>
    public ReadOnlySpan<PasteField> Row(int row) => _rows[row];

    /// <summary>Reads the clipboard's text, as the values of <paramref name="own"/> when that is the copy it holds.</summary>
    public static PasteBlock Create(string? text, OwnCopy? own, KumikoSource source)
    {
        if (own == null || !own.IsTextOf(text))
            return new PasteBlock(Array.ConvertAll(KumikoTsvParser.Parse(text), row => Array.ConvertAll(row, field => new PasteField(field))));

        if (own.Values is { } values)
        {
            return new PasteBlock(values.Select(row => row.Select((value, c) =>
                new PasteField(source.FormatCellValue(value, own.Columns[c]), own.Columns[c], value)).ToArray()).ToArray());
        }
        // Too large to have kept the values; the header line is still not data
        var parsed = KumikoTsvParser.Parse(text);
        return new PasteBlock(Array.ConvertAll(own.HasHeaders ? parsed[1..] : parsed, row => Array.ConvertAll(row, field => new PasteField(field))));
    }
}

/// <summary>
/// The grid's own last copy (#350, #387): the text it put on the clipboard and the values behind it. Display text loses
/// digits and times, and currency or percent signs make it unreadable to other columns; a paste of exactly this text
/// writes the values instead.
/// </summary>
internal sealed class OwnCopy(IReadOnlyList<KumikoColumn> columns, bool hasHeaders)
{
    private string _text = string.Empty;

    /// <summary>The copied columns, in the order of each row's values.</summary>
    public IReadOnlyList<KumikoColumn> Columns { get; } = columns;

    /// <summary>Whether the text starts with a line of column headers.</summary>
    public bool HasHeaders { get; } = hasHeaders;

    /// <summary>The values of the copied cells by row; null after more cells than a paste takes.</summary>
    public List<object?[]>? Values { get; private set; } = new();

    public void Add(object?[] row)
    {
        Values?.Add(row);
        if (Values != null && (long)Values.Count * Columns.Count > Editing.CellChangeBatch.MaxCells) Values = null;
    }

    public void SetText(string text) => _text = text;

    /// <summary>Whether the clipboard still holds this copy. A platform may have rewritten the line ends.</summary>
    public bool IsTextOf(string? text) =>
        text != null && (string.Equals(text, _text, StringComparison.Ordinal) ||
            (text.Length != _text.Length && string.Equals(Lines(text), Lines(_text), StringComparison.Ordinal)));

    private static string Lines(string text) => text.Replace("\r\n", "\n").TrimEnd('\n');
}
