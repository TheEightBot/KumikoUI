using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>
/// A narrow column whose cells show a chevron that opens and closes the row's details (<see cref="KumikoRowDetails"/>).
/// Declare it like any other column, usually first.
/// </summary>
/// <remarks>
/// The constructor applies the column's defaults: <see cref="KumikoColumnType.RowDetailsToggle"/>, a fixed width of 44
/// pixels (a touch-sized target), pinned to the left (<see cref="ColumnFreezeMode.Left"/>), read-only, no header text, and
/// no sorting, filtering, searching, resizing or reordering. Tab skips it because it is read-only. The whole cell is the
/// chevron's target. A row that has no details (<see cref="KumikoRowDetails.CanExpand"/>) shows no chevron. The column is
/// left out of copy, export and the column chooser.
/// </remarks>
public class KumikoRowDetailsColumn : KumikoColumn
{
    /// <summary>The width of the column: a touch-sized 44 pixels.</summary>
    public const float DefaultToggleWidth = 44f;

    /// <summary>Creates a toggle column with the defaults described in the type's remarks.</summary>
    public KumikoRowDetailsColumn()
    {
        ColumnType = KumikoColumnType.RowDetailsToggle;
        SizeMode = ColumnSizeMode.Fixed;
        MinWidth = DefaultToggleWidth;
        MaxWidth = DefaultToggleWidth;
        Width = DefaultToggleWidth;
        FreezeMode = ColumnFreezeMode.Left;
        IsReadOnly = true;
        AllowSorting = false;
        AllowFiltering = false;
        AllowSearching = false;
        AllowResize = false;
        AllowReorder = false;
        AllowTabStop = false;
        TextAlignment = KumikoTextAlignment.Center;
    }
}
