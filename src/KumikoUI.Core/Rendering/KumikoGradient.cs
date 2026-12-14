using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Rendering;

/// <summary>A color at a position along a <see cref="KumikoGradient"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly struct KumikoGradientStop
{
    /// <summary>Creates a stop.</summary>
    /// <param name="offset">The position along the gradient, from 0 (start) to 1 (end); clamped to that range.</param>
    /// <param name="color">The color at that position.</param>
    public KumikoGradientStop(float offset, KumikoColor color)
    {
        Offset = float.IsNaN(offset) ? 0 : Math.Clamp(offset, 0f, 1f);
        Color = color;
    }

    /// <summary>The position along the gradient, from 0 to 1.</summary>
    public float Offset { get; }

    /// <summary>The color at <see cref="Offset"/>.</summary>
    public KumikoColor Color { get; }
}

/// <summary>
/// A fill that blends between colors, drawn by <see cref="IVectorDrawingContext"/>. Gradients are immutable, so a
/// drawing context can create its native shader once per gradient and reuse it every frame; keep the instance and
/// draw it again rather than creating an equal one per frame. Coordinates are in the drawing space current when the
/// gradient is drawn. Beyond the first and last stop the end colors continue.
/// </summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public abstract class KumikoGradient
{
    private readonly KumikoGradientStop[] _stops;

    private protected KumikoGradient(IEnumerable<KumikoGradientStop> stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        _stops = stops.ToArray();
        if (_stops.Length == 0)
            throw new ArgumentException("A gradient needs at least one stop.", nameof(stops));
        for (int i = 1; i < _stops.Length; i++)
        {
            if (_stops[i].Offset < _stops[i - 1].Offset)
                throw new ArgumentException("Gradient stops must be in increasing offset order.", nameof(stops));
        }
    }

    /// <summary>The stops, in increasing offset order.</summary>
    public IReadOnlyList<KumikoGradientStop> Stops => _stops;
}

/// <summary>A gradient that blends along the line from <see cref="Start"/> to <see cref="End"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoLinearGradient : KumikoGradient
{
    /// <summary>Creates a two-color gradient from <paramref name="startColor"/> at <paramref name="start"/> to <paramref name="endColor"/> at <paramref name="end"/>.</summary>
    /// <param name="start">Where the gradient starts.</param>
    /// <param name="end">Where the gradient ends.</param>
    /// <param name="startColor">The color at the start.</param>
    /// <param name="endColor">The color at the end.</param>
    public KumikoLinearGradient(KumikoPoint start, KumikoPoint end, KumikoColor startColor, KumikoColor endColor)
        : this(start, end, [new KumikoGradientStop(0, startColor), new KumikoGradientStop(1, endColor)])
    {
    }

    /// <summary>Creates a gradient with any number of stops.</summary>
    /// <param name="start">Where the gradient starts (offset 0).</param>
    /// <param name="end">Where the gradient ends (offset 1).</param>
    /// <param name="stops">The stops, in increasing offset order; at least one.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stops"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="stops"/> is empty or out of order.</exception>
    public KumikoLinearGradient(KumikoPoint start, KumikoPoint end, IEnumerable<KumikoGradientStop> stops)
        : base(stops)
    {
        Start = start;
        End = end;
    }

    /// <summary>Where the gradient starts (offset 0).</summary>
    public KumikoPoint Start { get; }

    /// <summary>Where the gradient ends (offset 1).</summary>
    public KumikoPoint End { get; }
}

/// <summary>A gradient that blends outward from <see cref="Center"/> to a circle of <see cref="Radius"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoRadialGradient : KumikoGradient
{
    /// <summary>Creates a two-color gradient from <paramref name="centerColor"/> at the center to <paramref name="edgeColor"/> at the radius.</summary>
    /// <param name="center">The center.</param>
    /// <param name="radius">The radius; negative values count as 0.</param>
    /// <param name="centerColor">The color at the center.</param>
    /// <param name="edgeColor">The color at the radius.</param>
    public KumikoRadialGradient(KumikoPoint center, float radius, KumikoColor centerColor, KumikoColor edgeColor)
        : this(center, radius, [new KumikoGradientStop(0, centerColor), new KumikoGradientStop(1, edgeColor)])
    {
    }

    /// <summary>Creates a gradient with any number of stops.</summary>
    /// <param name="center">The center (offset 0).</param>
    /// <param name="radius">The radius (offset 1); negative values count as 0.</param>
    /// <param name="stops">The stops, in increasing offset order; at least one.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stops"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="stops"/> is empty or out of order.</exception>
    public KumikoRadialGradient(KumikoPoint center, float radius, IEnumerable<KumikoGradientStop> stops)
        : base(stops)
    {
        Center = center;
        Radius = float.IsFinite(radius) && radius > 0 ? radius : 0;
    }

    /// <summary>The center (offset 0).</summary>
    public KumikoPoint Center { get; }

    /// <summary>The radius (offset 1).</summary>
    public float Radius { get; }
}
