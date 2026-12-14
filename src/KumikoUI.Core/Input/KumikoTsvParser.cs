using System.Text;

namespace KumikoUI.Core.Input;

/// <summary>
/// Reads the tab-separated text spreadsheets and the grid itself put on the clipboard: the inverse of
/// <see cref="KumikoTsvFormatter"/>.
/// </summary>
/// <remarks>
/// Fields are separated by tabs and rows by <c>\r\n</c>, <c>\n</c> or <c>\r</c>; one line end after the last row is not
/// another row. A field that starts with a double quote and has a closing one may contain tabs, line ends and doubled
/// quotes. A quote anywhere else, or one that is never closed, is ordinary text.
/// </remarks>
public static class KumikoTsvParser
{
    /// <summary>Splits tab-separated text into rows of fields. Rows may have different lengths.</summary>
    /// <param name="text">The text; <c>null</c> or empty holds no rows.</param>
    /// <returns>The rows, each with at least one field.</returns>
    public static string[][] Parse(string? text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        text ??= string.Empty;
        int at = 0;
        while (at < text.Length)
        {
            row.Add(ReadField(text, ref at));
            if (at < text.Length && text[at] == '\t')
            {
                at++;
                if (at < text.Length) continue;
                row.Add(string.Empty); // the text ends with a tab: an empty last field
            }
            else if (at < text.Length)
            {
                at += text[at] == '\r' && at + 1 < text.Length && text[at + 1] == '\n' ? 2 : 1;
            }
            rows.Add(row.ToArray());
            row.Clear();
        }
        return rows.ToArray();
    }

    /// <summary>Reads the field at <paramref name="at"/> and stops on the tab or line end after it.</summary>
    private static string ReadField(string text, ref int at)
    {
        if (text[at] == '"' && ReadQuoted(text, ref at) is { } quoted) return quoted;
        int start = at;
        while (at < text.Length && !IsSeparator(text[at])) at++;
        return text[start..at];
    }

    /// <summary>Reads a quoted field, or returns null and stays put when the quotes do not enclose the whole field.</summary>
    private static string? ReadQuoted(string text, ref int at)
    {
        var field = new StringBuilder();
        for (int i = at + 1; i < text.Length; i++)
        {
            if (text[i] != '"')
            {
                field.Append(text[i]);
            }
            else if (i + 1 < text.Length && text[i + 1] == '"')
            {
                field.Append('"');
                i++;
            }
            else
            {
                if (i + 1 < text.Length && !IsSeparator(text[i + 1])) return null;
                at = i + 1;
                return field.ToString();
            }
        }
        return null;
    }

    private static bool IsSeparator(char c) => c is '\t' or '\r' or '\n';
}
