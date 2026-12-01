namespace KumikoUI.SkiaSharp.Export;

/// <summary>Which way round a page of a paged export is used.</summary>
public enum KumikoPageOrientation
{
    /// <summary>
    /// Portrait, unless the columns at their grid widths are wider than a portrait page's content area; then landscape.
    /// </summary>
    Auto,

    /// <summary>The shorter side is the width.</summary>
    Portrait,

    /// <summary>The longer side is the width.</summary>
    Landscape,
}
