namespace KumikoUI.Core.Export;

/// <summary>Progress of an export.</summary>
public readonly record struct KumikoExportProgress
{
    /// <summary>Creates the progress.</summary>
    /// <param name="rowsWritten">The rows written so far.</param>
    /// <param name="totalRows">The rows the export writes in all.</param>
    public KumikoExportProgress(int rowsWritten, int totalRows)
    {
        RowsWritten = rowsWritten;
        TotalRows = totalRows;
    }

    /// <summary>The rows written so far (the header row is not counted).</summary>
    public int RowsWritten { get; init; }

    /// <summary>The rows the export writes in all, known up front (the header row is not counted).</summary>
    public int TotalRows { get; init; }
}
