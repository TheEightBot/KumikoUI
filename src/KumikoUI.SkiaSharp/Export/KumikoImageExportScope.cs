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
    /// <see cref="KumikoImageExportOptions.RowCount"/>) with all columns, then the bottom summaries. Frozen rows stay
    /// at the top as they do on screen, so a range that starts below them repeats them above its first row, and a range
    /// that starts inside them starts at the first row.
    /// </summary>
    RowRange
}
