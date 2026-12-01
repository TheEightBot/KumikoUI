namespace KumikoUI.SkiaSharp.Export;

/// <summary>
/// The size of a page of a paged export, in PDF points (1/72 inch). Which side is the width is decided by
/// <see cref="KumikoPdfOptions.Orientation"/>, so a size can be given either way round.
/// </summary>
public readonly record struct KumikoPageSize
{
    private KumikoPageSize(float width, float height)
    {
        Width = width;
        Height = height;
    }

    /// <summary>The width of the page in points, as given.</summary>
    public float Width { get; }

    /// <summary>The height of the page in points, as given.</summary>
    public float Height { get; }

    /// <summary>ISO A4: 210 by 297 mm (595.28 by 841.89 points).</summary>
    public static KumikoPageSize A4 { get; } = new(595.28f, 841.89f);

    /// <summary>US Letter: 8.5 by 11 inches (612 by 792 points).</summary>
    public static KumikoPageSize Letter { get; } = new(612f, 792f);

    /// <summary>US Legal: 8.5 by 14 inches (612 by 1008 points).</summary>
    public static KumikoPageSize Legal { get; } = new(612f, 1008f);

    /// <summary>A page of any size.</summary>
    /// <param name="width">The width in points; more than 0 and at most 14,400 (200 inches, the PDF limit).</param>
    /// <param name="height">The height in points; more than 0 and at most 14,400.</param>
    /// <returns>The page size.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A side is not a finite number in that range.</exception>
    public static KumikoPageSize Custom(float width, float height)
    {
        Check(width, nameof(width));
        Check(height, nameof(height));
        return new KumikoPageSize(width, height);
    }

    /// <summary>The shorter side in points.</summary>
    internal float ShortSide => Math.Min(Width, Height);

    /// <summary>The longer side in points.</summary>
    internal float LongSide => Math.Max(Width, Height);

    /// <summary>Whether both sides are usable (the default value of the struct has none).</summary>
    internal bool IsValid => Width > 0 && Height > 0 && float.IsFinite(Width) && float.IsFinite(Height);

    private static void Check(float value, string name)
    {
        if (!float.IsFinite(value) || value <= 0 || value > 14_400f)
            throw new ArgumentOutOfRangeException(name, value, "A page side must be more than 0 and at most 14,400 points.");
    }
}
