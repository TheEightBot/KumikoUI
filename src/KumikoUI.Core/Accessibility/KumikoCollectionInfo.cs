using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Accessibility;

/// <summary>The size and kind of a container (<see cref="KumikoSemanticTree.TryGetCollection"/>). Counts are totals, never only the realized elements.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly struct KumikoCollectionInfo
{
    /// <summary>All rows of the container, header rows included, realized or not.</summary>
    public int RowCount { get; init; }

    /// <summary>All columns shown, whether scrolled into view or not.</summary>
    public int ColumnCount { get; init; }

    /// <summary>The rows of <see cref="RowCount"/> that hold column headers; they come first.</summary>
    public int HeaderRowCount { get; init; }

    /// <summary>The columns of <see cref="ColumnCount"/> that hold row headers; they come first.</summary>
    public int HeaderColumnCount { get; init; }

    /// <summary>Whether rows have a level and can expand.</summary>
    public bool IsHierarchical { get; init; }

    /// <summary>How many elements can be selected.</summary>
    public KumikoSelectionKind Selection { get; init; }

    /// <summary>How many elements are selected now, realized or not.</summary>
    public int SelectedCount { get; init; }

    /// <summary>Whether the table reads by rows or by columns.</summary>
    public KumikoTableOrder Order { get; init; }
}

/// <summary>How many elements of a container can be selected.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoSelectionKind
{
    /// <summary>Nothing can be selected.</summary>
    None,

    /// <summary>At most one element.</summary>
    [SuppressMessage("Naming", "CA1720:Identifier contains type name",
        Justification = "One element, opposed to Multiple.")]
    Single,

    /// <summary>Any number of elements.</summary>
    Multiple,
}

/// <summary>The primary axis of a table.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoTableOrder
{
    /// <summary>Rows are the primary axis.</summary>
    RowMajor,

    /// <summary>Columns are the primary axis.</summary>
    ColumnMajor,

    /// <summary>Neither axis is primary.</summary>
    Indeterminate,
}

/// <summary>Which headers <see cref="KumikoSemanticTree.GetHeaders"/> lists.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoHeaderAxis
{
    /// <summary>The headers of the element's row.</summary>
    Row,

    /// <summary>The headers of the element's column.</summary>
    Column,
}
