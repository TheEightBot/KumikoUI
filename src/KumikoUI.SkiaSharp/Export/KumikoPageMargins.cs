namespace KumikoUI.SkiaSharp.Export;

/// <summary>
/// The margins of a page of a paged export, in PDF points (1/72 inch), on each side of the page as it is printed. A
/// number converts to the same margin on every side: <c>Margins = 36</c>.
/// </summary>
public readonly record struct KumikoPageMargins
{
    /// <summary>The same margin on every side.</summary>
    /// <param name="all">The margin in points.</param>
    public KumikoPageMargins(float all) : this(all, all, all, all)
    {
    }

    /// <summary>A margin for each side.</summary>
    /// <param name="left">The left margin in points.</param>
    /// <param name="top">The top margin in points.</param>
    /// <param name="right">The right margin in points.</param>
    /// <param name="bottom">The bottom margin in points.</param>
    public KumikoPageMargins(float left, float top, float right, float bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    /// <summary>The left margin in points.</summary>
    public float Left { get; init; }

    /// <summary>The top margin in points.</summary>
    public float Top { get; init; }

    /// <summary>The right margin in points.</summary>
    public float Right { get; init; }

    /// <summary>The bottom margin in points.</summary>
    public float Bottom { get; init; }

    /// <summary>The same margin on every side.</summary>
    /// <param name="all">The margin in points.</param>
    public static implicit operator KumikoPageMargins(float all) => new(all);

    /// <summary>Whether every margin is a finite number of at least 0.</summary>
    internal bool IsValid => IsMargin(Left) && IsMargin(Top) && IsMargin(Right) && IsMargin(Bottom);

    private static bool IsMargin(float value) => float.IsFinite(value) && value >= 0;
}
