namespace KumikoUI.SkiaSharp.Export;

/// <summary>Which part of a grid <see cref="KumikoImageExporter"/> draws into the image (#402).</summary>
public enum KumikoImageExportScope
{
    /// <summary>
    /// What the control shows now: <see cref="KumikoImageExportOptions.ViewportWidth"/> by
    /// <see cref="KumikoImageExportOptions.ViewportHeight"/> at the scroll offsets in the options, with the frozen
    /// panes, pinned summaries and group panel as on screen.
    /// </summary>
    Viewport,

    /// <summary>
    /// The whole grid: the group panel, header, top summaries, every row, bottom summaries and every visible column,
    /// with no scrolling.
    /// </summary>
    AllRows,

    /// <summary>
    /// The header, top summaries and a range of rows (<see cref="KumikoImageExportOptions.FirstRow"/> and
    /// <see cref="KumikoImageExportOptions.RowCount"/>) with all columns, then the pinned bottom summaries. Frozen
    /// and pinned rows stay at the top and the bottom as they do on screen, so a range between them repeats them around
    /// it, and a range that starts inside those at the top starts at the first row. What scrolls below the last row (a
    /// new-item row at the bottom, unpinned summaries) is only in an image whose range ends there.
    /// </summary>
    RowRange
}
