namespace KumikoUI.Core.Models;

/// <summary>
/// A rectangle of cells: visible rows by display columns (positions in <see cref="KumikoSource.DisplayColumns"/>), both
/// ends included. Display columns are used, rather than indices into <see cref="KumikoSource.Columns"/>, so that a range
/// is a rectangle on screen whatever is frozen or hidden; <see cref="KumikoSource.ToDisplayIndex"/> and
/// <see cref="KumikoSource.ToColumnIndex"/> convert.
/// </summary>
/// <remarks>
/// Either axis can be <em>whole</em>: <see cref="EntireDisplayColumns"/> covers every row and keeps covering them as rows come
/// and go, <see cref="EntireRows"/> covers every column, and <see cref="AllCells"/> both. A range read from
/// <see cref="KumikoCellSelection.Ranges"/> has the positions of the view it was read from. Group rows inside a range
/// are covered by it but never selected.
/// </remarks>
public readonly struct KumikoCellRange : IEquatable<KumikoCellRange>
{
    /// <summary>Creates a range from two corners, in either order.</summary>
    /// <param name="topRow">The first visible row.</param>
    /// <param name="bottomRow">The last visible row.</param>
    /// <param name="firstDisplayColumn">The first display column.</param>
    /// <param name="lastDisplayColumn">The last display column.</param>
    /// <exception cref="ArgumentOutOfRangeException">A position is negative.</exception>
    public KumikoCellRange(int topRow, int bottomRow, int firstDisplayColumn, int lastDisplayColumn)
        : this(topRow, bottomRow, firstDisplayColumn, lastDisplayColumn, false, false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(topRow);
        ArgumentOutOfRangeException.ThrowIfNegative(bottomRow);
        ArgumentOutOfRangeException.ThrowIfNegative(firstDisplayColumn);
        ArgumentOutOfRangeException.ThrowIfNegative(lastDisplayColumn);
    }

    internal KumikoCellRange(int topRow, int bottomRow, int firstDisplayColumn, int lastDisplayColumn, bool allRows,
        bool allColumns)
    {
        TopRow = Math.Min(topRow, bottomRow);
        BottomRow = Math.Max(topRow, bottomRow);
        FirstDisplayColumn = Math.Min(firstDisplayColumn, lastDisplayColumn);
        LastDisplayColumn = Math.Max(firstDisplayColumn, lastDisplayColumn);
        SpansAllRows = allRows;
        SpansAllColumns = allColumns;
    }

    /// <summary>Every cell of the grid, whatever rows and columns come and go.</summary>
    public static KumikoCellRange AllCells { get; } = new(0, int.MaxValue - 1, 0, int.MaxValue - 1, true, true);

    /// <summary>Every cell of the rows from <paramref name="topRow"/> to <paramref name="bottomRow"/>.</summary>
    /// <param name="topRow">The first visible row.</param>
    /// <param name="bottomRow">The last visible row.</param>
    /// <exception cref="ArgumentOutOfRangeException">A row is negative.</exception>
    public static KumikoCellRange EntireRows(int topRow, int bottomRow)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(topRow);
        ArgumentOutOfRangeException.ThrowIfNegative(bottomRow);
        return new KumikoCellRange(topRow, bottomRow, 0, int.MaxValue - 1, false, true);
    }

    /// <summary>
    /// Every cell of the columns from <paramref name="firstDisplayColumn"/> to <paramref name="lastDisplayColumn"/>.
    /// </summary>
    /// <param name="firstDisplayColumn">The first display column.</param>
    /// <param name="lastDisplayColumn">The last display column.</param>
    /// <exception cref="ArgumentOutOfRangeException">A column is negative.</exception>
    public static KumikoCellRange EntireDisplayColumns(int firstDisplayColumn, int lastDisplayColumn)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(firstDisplayColumn);
        ArgumentOutOfRangeException.ThrowIfNegative(lastDisplayColumn);
        return new KumikoCellRange(0, int.MaxValue - 1, firstDisplayColumn, lastDisplayColumn, true, false);
    }

    /// <summary>The first visible row.</summary>
    public int TopRow { get; }

    /// <summary>The last visible row, included.</summary>
    public int BottomRow { get; }

    /// <summary>The first display column.</summary>
    public int FirstDisplayColumn { get; }

    /// <summary>The last display column, included.</summary>
    public int LastDisplayColumn { get; }

    /// <summary>Whether the range covers whole columns: every row, also the rows that appear later.</summary>
    public bool SpansAllRows { get; }

    /// <summary>Whether the range covers whole rows: every column, also the columns that appear later.</summary>
    public bool SpansAllColumns { get; }

    /// <summary>The number of visible rows covered, group rows included.</summary>
    public int RowCount => BottomRow - TopRow + 1;

    /// <summary>The number of display columns covered.</summary>
    public int ColumnCount => LastDisplayColumn - FirstDisplayColumn + 1;

    /// <summary>Whether the range covers the cell at a visible row and display column.</summary>
    /// <param name="row">The visible row.</param>
    /// <param name="displayColumn">The position in <see cref="KumikoSource.DisplayColumns"/>.</param>
    public bool ContainsDisplayCell(int row, int displayColumn) =>
        row >= TopRow && row <= BottomRow && displayColumn >= FirstDisplayColumn && displayColumn <= LastDisplayColumn;

    /// <inheritdoc />
    public bool Equals(KumikoCellRange other) =>
        TopRow == other.TopRow && BottomRow == other.BottomRow && FirstDisplayColumn == other.FirstDisplayColumn &&
        LastDisplayColumn == other.LastDisplayColumn && SpansAllRows == other.SpansAllRows &&
        SpansAllColumns == other.SpansAllColumns;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is KumikoCellRange other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        HashCode.Combine(TopRow, BottomRow, FirstDisplayColumn, LastDisplayColumn, SpansAllRows, SpansAllColumns);

    /// <summary>Whether two ranges cover the same cells in the same way.</summary>
    /// <param name="left">A range.</param>
    /// <param name="right">Another range.</param>
    public static bool operator ==(KumikoCellRange left, KumikoCellRange right) => left.Equals(right);

    /// <summary>Whether two ranges differ.</summary>
    /// <param name="left">A range.</param>
    /// <param name="right">Another range.</param>
    public static bool operator !=(KumikoCellRange left, KumikoCellRange right) => !left.Equals(right);

    /// <inheritdoc />
    public override string ToString() =>
        $"rows {(SpansAllRows ? "all" : $"{TopRow}-{BottomRow}")}, columns {(SpansAllColumns ? "all" : $"{FirstDisplayColumn}-{LastDisplayColumn}")}";
}
