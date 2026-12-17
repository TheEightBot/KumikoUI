using KumikoUI.Core.Layout;

namespace KumikoUI.Core.Models;

/// <summary>
/// Gives a host the style to draw with at a text scale (#367): the app's own instance at scale 1, else a scaled copy that
/// is made again only when the app's style or the scale changed. The app's style is never written to.
/// </summary>
internal sealed class KumikoTextScaler
{
    /// <summary>The smallest factor text is drawn at.</summary>
    public const double MinScale = 0.5;

    /// <summary>The largest factor text is drawn at.</summary>
    public const double MaxScale = 3;

    private KumikoStyle? _source;
    private KumikoStyle? _scaled;
    private KumikoRowHeightResolver? _resolver;
    private int _version;
    private float _scale;

    /// <summary>The factor in effect, within <see cref="MinScale"/> and <see cref="MaxScale"/>.</summary>
    public double Scale { get; private set; } = 1;

    /// <summary>
    /// Sets <see cref="Scale"/> to the system's factor (when followed) times the app's, each taken as 1 when it is not a
    /// usable number. The app's factor and the product are kept within the limits.
    /// </summary>
    /// <returns>True when the factor changed.</returns>
    public bool SetScale(double system, double app)
    {
        double scale = Math.Clamp(Usable(system) * Math.Clamp(Usable(app), MinScale, MaxScale), MinScale, MaxScale);
        if (scale == Scale) return false;
        Scale = scale;
        return true;
    }

    private static double Usable(double factor) => double.IsFinite(factor) && factor > 0 ? factor : 1;

    /// <summary>The style to draw <paramref name="style"/> with. Allocates only after a change.</summary>
    public KumikoStyle Apply(KumikoStyle style)
    {
        float scale = (float)Scale;
        if (scale == 1f)
        {
            (_source, _scaled, _resolver) = (null, null, null);
            return style;
        }
        if (_scaled == null || !ReferenceEquals(_source, style) || _version != style.Version || _scale != scale)
        {
            var previous = _scaled;
            var resolver = _resolver;
            _scaled = style.CreateScaled(scale);
            _resolver = style.RowHeightResolver;
            // The same resolver keeps the heights the grid has measured with it.
            if (previous != null && _scale == scale && ReferenceEquals(resolver, _resolver))
                _scaled.RowHeightResolver = previous.RowHeightResolver;
            (_source, _version, _scale) = (style, style.Version, scale);
        }
        return _scaled;
    }

    /// <summary>
    /// Keeps the reader's place when rows change height with the scale: about the same rows stay on screen, and a current cell
    /// that was in view still is.
    /// </summary>
    /// <param name="scroll">The scroll state, still at the old offsets.</param>
    /// <param name="source">The data.</param>
    /// <param name="selection">The selection, for the current cell.</param>
    /// <param name="before">The style drawn so far.</param>
    /// <param name="after">The style drawn from now on.</param>
    public static void KeepPlace(ScrollState scroll, KumikoSource source, KumikoSelectionModel selection, KumikoStyle before, KumikoStyle after)
    {
        int row = selection.CurrentCell.IsValid ? selection.CurrentCell.Row : -1;
        bool inView = false;
        if (row >= 0 && row < source.RowCount && scroll.ViewportHeight > 0)
        {
            float y = KumikoScroller.GetRowY(source, before, scroll, row);
            inView = y + KumikoScroller.GetRowHeight(source, before, row) > KumikoGridGeometry.Compute(before, source).ViewportHeaderBottom && y < scroll.ViewportHeight;
        }

        float offsetY = before.RowHeight > 0 ? scroll.OffsetY * after.RowHeight / before.RowHeight : scroll.OffsetY;
        KumikoScroller.RefreshContentExtents(scroll, source, after);
        scroll.ScrollTo(scroll.OffsetX, offsetY);
        if (inView) KumikoScroller.ScrollToRow(scroll, source, after, row, KumikoScrollPosition.Nearest);
    }
}
