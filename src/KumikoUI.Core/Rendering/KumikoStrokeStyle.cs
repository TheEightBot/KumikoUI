using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Rendering;

/// <summary>How the ends of an open stroke are drawn.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoStrokeCap
{
    /// <summary>The stroke stops exactly at the end point.</summary>
    Butt,

    /// <summary>A half circle extends past the end point.</summary>
    Round,

    /// <summary>A half square extends past the end point.</summary>
    Square,
}

/// <summary>How the corners of a stroke are drawn.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoStrokeJoin
{
    /// <summary>A sharp corner, cut to a bevel beyond <see cref="KumikoStrokeStyle.MiterLimit"/>.</summary>
    Miter,

    /// <summary>A rounded corner.</summary>
    Round,

    /// <summary>A flattened corner.</summary>
    Bevel,
}

/// <summary>
/// The caps, joins and dash pattern of a stroke drawn by <see cref="IVectorDrawingContext"/>; the width and color
/// come from the <see cref="KumikoPaint"/>. Styles are immutable, so a drawing context can create its native dash
/// effect once per style; keep the instance and reuse it.
/// </summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoStrokeStyle
{
    private readonly float[] _dashPattern;

    /// <summary>A solid stroke with butt caps and miter joins.</summary>
    public static KumikoStrokeStyle Default { get; } = new(KumikoStrokeCap.Butt, KumikoStrokeJoin.Miter);

    /// <summary>Creates a solid stroke style.</summary>
    /// <param name="cap">How open ends are drawn.</param>
    /// <param name="join">How corners are drawn.</param>
    public KumikoStrokeStyle(KumikoStrokeCap cap, KumikoStrokeJoin join)
        : this(cap, join, 4f, [], 0f)
    {
    }

    /// <summary>Creates a stroke style.</summary>
    /// <param name="cap">How open ends, and the ends of every dash, are drawn.</param>
    /// <param name="join">How corners are drawn.</param>
    /// <param name="miterLimit">How long a miter may be, as a multiple of the stroke width, before it is beveled; at least 1.</param>
    /// <param name="dashPattern">
    /// Alternating lengths of dashes and gaps, in drawing units, starting with a dash; empty for a solid stroke. It must
    /// have an even number of non-negative entries with a positive sum.
    /// </param>
    /// <param name="dashPhase">How far into the pattern the stroke starts.</param>
    /// <exception cref="ArgumentNullException"><paramref name="dashPattern"/> is null.</exception>
    /// <exception cref="ArgumentException">The dash pattern is not valid.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="miterLimit"/> is below 1 or not finite.</exception>
    public KumikoStrokeStyle(KumikoStrokeCap cap, KumikoStrokeJoin join, float miterLimit, IEnumerable<float> dashPattern, float dashPhase)
    {
        ArgumentNullException.ThrowIfNull(dashPattern);
        if (!float.IsFinite(miterLimit) || miterLimit < 1)
            throw new ArgumentOutOfRangeException(nameof(miterLimit), miterLimit, "The miter limit must be a finite number of at least 1.");
        _dashPattern = dashPattern.ToArray();
        if (_dashPattern.Length > 0)
        {
            if (_dashPattern.Length % 2 != 0)
                throw new ArgumentException("A dash pattern needs an even number of entries (dash, gap, ...).", nameof(dashPattern));
            float sum = 0;
            foreach (float length in _dashPattern)
            {
                if (!float.IsFinite(length) || length < 0)
                    throw new ArgumentException("Dash and gap lengths must be finite and not negative.", nameof(dashPattern));
                sum += length;
            }

            if (sum <= 0)
                throw new ArgumentException("A dash pattern must have a positive total length.", nameof(dashPattern));
        }

        Cap = cap;
        Join = join;
        MiterLimit = miterLimit;
        DashPhase = float.IsFinite(dashPhase) ? dashPhase : 0;
    }

    /// <summary>Creates a dashed stroke style with butt caps and miter joins.</summary>
    /// <param name="dash">The length of each dash.</param>
    /// <param name="gap">The length of each gap.</param>
    /// <returns>The style.</returns>
    /// <exception cref="ArgumentException">The lengths are negative, not finite, or both 0.</exception>
    public static KumikoStrokeStyle Dashed(float dash, float gap) =>
        new(KumikoStrokeCap.Butt, KumikoStrokeJoin.Miter, 4f, [dash, gap], 0f);

    /// <summary>How open ends, and the ends of every dash, are drawn.</summary>
    public KumikoStrokeCap Cap { get; }

    /// <summary>How corners are drawn.</summary>
    public KumikoStrokeJoin Join { get; }

    /// <summary>How long a miter may be, as a multiple of the stroke width, before it is beveled.</summary>
    public float MiterLimit { get; }

    /// <summary>Alternating dash and gap lengths, starting with a dash; empty for a solid stroke.</summary>
    public IReadOnlyList<float> DashPattern => _dashPattern;

    /// <summary>Whether the stroke is dashed.</summary>
    public bool IsDashed => _dashPattern.Length > 0;

    /// <summary>How far into the dash pattern the stroke starts.</summary>
    public float DashPhase { get; }
}
