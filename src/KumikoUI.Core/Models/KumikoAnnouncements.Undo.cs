using KumikoUI.Core.Editing;

namespace KumikoUI.Core.Models;

public static partial class KumikoAnnouncements
{
    /// <summary>The announcement after an undo or redo (#363): the cell or the number of cells that changed, and how many were left alone.</summary>
    internal static string UndoApplied(KumikoSource source, KumikoCellChange[] changes, int skipped, bool redo)
    {
        var strings = source.Strings;
        string left = skipped > 0 ? string.Format(source.Culture, strings.AnnounceUndoSkipped, skipped) : "";
        if (changes.Length == 0) return left;

        string text;
        if (changes.Length == 1)
        {
            var column = changes[0].Column;
            text = string.Format(source.Culture, redo ? strings.AnnounceRedoneCell : strings.AnnounceUndoneCell,
                ColumnName(strings, column, source.Columns.ToList().IndexOf(column)),
                Text(strings, source.FormatCellValue(changes[0].NewValue, column)));
        }
        else
        {
            text = string.Format(source.Culture, redo ? strings.AnnounceRedoneCells : strings.AnnounceUndoneCells, changes.Length);
        }
        return left.Length > 0 ? $"{text}. {left}" : text;
    }
}
