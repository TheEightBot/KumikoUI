using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Layout;

/// <summary>
/// The scroll and zoom state of a control that shows a region of larger content: an offset, a scale, the size of
/// the viewport and the extent of the content. Every operation returns a new, clamped viewport, so the arithmetic of
/// panning, zooming about a point and keeping the user's place after a relayout is shared by every control.
/// </summary>
/// <remarks>
/// <para>
/// Two coordinate spaces are involved. <b>Content</b> coordinates are unscaled: <see cref="ContentSize"/> and
/// <see cref="Offset"/> use them. <b>Viewport</b> coordinates are the control's pixels, with (0, 0) at its top-left:
/// <see cref="ViewportSize"/> and the anchors passed to the zoom methods use them. A content point <c>c</c> is drawn at
/// <c>(c - Offset) * Scale</c>.
/// </para>
/// <para>
/// A clamped viewport keeps <see cref="Scale"/> within <see cref="MinScale"/> and <see cref="MaxScale"/>, and keeps
/// the visible region inside the content. When the content is smaller than the visible region along an axis, the
/// offset on that axis is 0, or centers the content when <see cref="CentersSmallContent"/> is true.
/// </para>
/// <para>
/// The default value is an empty viewport at scale 1 that cannot zoom. The type is a small immutable value; none of
/// its members allocate, so it can be updated every frame. The grid
/// keeps using <see cref="ScrollState"/>; <see cref="FromScrollState"/> and <see cref="ApplyTo"/> convert between
/// the two at scale 1.
/// </para>
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly struct KumikoViewport : IEquatable<KumikoViewport>
{
    /// <summary>
    /// Creates a viewport at scale 1 and offset (0, 0) that cannot zoom (<see cref="MinScale"/> and
    /// <see cref="MaxScale"/> are 1).
    /// </summary>
    /// <param name="viewportSize">The size of the viewport, in viewport pixels.</param>
    /// <param name="contentSize">The extent of the content, in content units.</param>
    public KumikoViewport(KumikoSize viewportSize, KumikoSize contentSize)
        : this(new KumikoPoint(0, 0), 1f, viewportSize, contentSize, 1f, 1f, false)
    {
    }

    /// <summary>Creates a viewport and clamps it.</summary>
    /// <param name="offset">The content point at the viewport's top-left corner.</param>
    /// <param name="scale">Viewport pixels per content unit.</param>
    /// <param name="viewportSize">The size of the viewport, in viewport pixels; negative sizes count as 0.</param>
    /// <param name="contentSize">The extent of the content, in content units; negative sizes count as 0.</param>
    /// <param name="minScale">The smallest scale; greater than 0.</param>
    /// <param name="maxScale">The largest scale; at least <paramref name="minScale"/>.</param>
    /// <param name="centersSmallContent">Whether content smaller than the visible region is centered rather than placed at the start.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="minScale"/> is not a positive finite number, or <paramref name="maxScale"/> is less than it or not finite.
    /// </exception>
    public KumikoViewport(KumikoPoint offset, float scale, KumikoSize viewportSize, KumikoSize contentSize,
        float minScale, float maxScale, bool centersSmallContent)
    {
        if (!float.IsFinite(minScale) || minScale <= 0)
            throw new ArgumentOutOfRangeException(nameof(minScale), minScale, "The minimum scale must be a positive finite number.");
        if (!float.IsFinite(maxScale) || maxScale < minScale)
            throw new ArgumentOutOfRangeException(nameof(maxScale), maxScale, "The maximum scale must be finite and at least the minimum scale.");

        _constructed = true;
        _minScale = minScale;
        _maxScale = maxScale;
        CentersSmallContent = centersSmallContent;
        ViewportSize = NonNegative(viewportSize);
        ContentSize = NonNegative(contentSize);
        _scale = ClampScale(scale, minScale, maxScale);
        Offset = ClampOffset(offset, _scale, ViewportSize, ContentSize, centersSmallContent);
    }

    /// <summary>The content point at the viewport's top-left corner, in content units.</summary>
    public KumikoPoint Offset { get; }

    private readonly float _scale;
    private readonly float _minScale;
    private readonly float _maxScale;
    private readonly bool _constructed; // false only for default(KumikoViewport), which reads as scale 1

    /// <summary>Viewport pixels per content unit: 1 draws the content at its own size, 2 at twice its size.</summary>
    public float Scale => _constructed ? _scale : 1f;

    /// <summary>The smallest <see cref="Scale"/>.</summary>
    public float MinScale => _constructed ? _minScale : 1f;

    /// <summary>The largest <see cref="Scale"/>.</summary>
    public float MaxScale => _constructed ? _maxScale : 1f;

    /// <summary>The size of the viewport, in viewport pixels.</summary>
    public KumikoSize ViewportSize { get; }

    /// <summary>The extent of the content, in content units.</summary>
    public KumikoSize ContentSize { get; }

    /// <summary>Whether content smaller than the visible region is centered (true) or placed at the start (false).</summary>
    public bool CentersSmallContent { get; }

    /// <summary>The width of the visible region, in content units.</summary>
    public float VisibleWidth => ViewportSize.Width / Scale;

    /// <summary>The height of the visible region, in content units.</summary>
    public float VisibleHeight => ViewportSize.Height / Scale;

    /// <summary>The visible region, in content units. It can extend past the content when the content is smaller.</summary>
    public KumikoRect VisibleBounds => new(Offset.X, Offset.Y, VisibleWidth, VisibleHeight);

    /// <summary>The largest offset along each axis (0 when the content fits).</summary>
    public KumikoPoint MaxOffset => new(Math.Max(0, ContentSize.Width - VisibleWidth), Math.Max(0, ContentSize.Height - VisibleHeight));

    /// <summary>Converts a content point to viewport pixels.</summary>
    /// <param name="contentPoint">A point in content units.</param>
    /// <returns>The point in viewport pixels.</returns>
    public KumikoPoint ContentToViewport(KumikoPoint contentPoint) =>
        new((contentPoint.X - Offset.X) * Scale, (contentPoint.Y - Offset.Y) * Scale);

    /// <summary>Converts a content rectangle to viewport pixels.</summary>
    /// <param name="contentRect">A rectangle in content units.</param>
    /// <returns>The rectangle in viewport pixels.</returns>
    public KumikoRect ContentToViewport(KumikoRect contentRect) =>
        new((contentRect.X - Offset.X) * Scale, (contentRect.Y - Offset.Y) * Scale, contentRect.Width * Scale, contentRect.Height * Scale);

    /// <summary>Converts a point in viewport pixels to content units.</summary>
    /// <param name="viewportPoint">A point in viewport pixels.</param>
    /// <returns>The content point drawn there.</returns>
    public KumikoPoint ViewportToContent(KumikoPoint viewportPoint) =>
        new(Offset.X + viewportPoint.X / Scale, Offset.Y + viewportPoint.Y / Scale);

    /// <summary>Returns this viewport clamped. A viewport built by any member is already clamped; this is for one read from elsewhere.</summary>
    /// <returns>The clamped viewport.</returns>
    public KumikoViewport Clamp() => With(Offset, Scale, ViewportSize, ContentSize);

    /// <summary>
    /// Pans by a distance in viewport pixels: positive values move the view right and down over the content (the
    /// content moves left and up), as <see cref="ScrollState.ScrollBy"/> does. For a drag, pass the negated pointer
    /// movement.
    /// </summary>
    /// <param name="dx">The horizontal distance, in viewport pixels.</param>
    /// <param name="dy">The vertical distance, in viewport pixels.</param>
    /// <returns>The panned and clamped viewport.</returns>
    public KumikoViewport PanBy(float dx, float dy) =>
        With(new KumikoPoint(Offset.X + dx / Scale, Offset.Y + dy / Scale), Scale, ViewportSize, ContentSize);

    /// <summary>Moves the viewport's top-left corner to <paramref name="offset"/>, clamped.</summary>
    /// <param name="offset">The content point to show at the top-left corner.</param>
    /// <returns>The moved and clamped viewport.</returns>
    public KumikoViewport ScrollTo(KumikoPoint offset) => With(offset, Scale, ViewportSize, ContentSize);

    /// <summary>
    /// Changes the scale to <paramref name="scale"/> (clamped to <see cref="MinScale"/> and <see cref="MaxScale"/>)
    /// while the content point under <paramref name="viewportAnchor"/> stays under it, as zooming at a pointer or at
    /// the center of a pinch does. The anchor moves only when clamping the offset at an edge requires it.
    /// </summary>
    /// <param name="scale">The new scale.</param>
    /// <param name="viewportAnchor">The fixed point, in viewport pixels.</param>
    /// <returns>The zoomed and clamped viewport.</returns>
    public KumikoViewport ZoomAt(float scale, KumikoPoint viewportAnchor)
    {
        if (float.IsNaN(scale))
            return this;
        var anchored = ViewportToContent(viewportAnchor);
        float newScale = ClampScale(scale, MinScale, MaxScale);
        return With(OffsetPlacing(anchored, viewportAnchor, newScale), newScale, ViewportSize, ContentSize);
    }

    /// <summary>Multiplies the scale by <paramref name="factor"/> about <paramref name="viewportAnchor"/>; see <see cref="ZoomAt"/>.</summary>
    /// <param name="factor">The scale factor: above 1 zooms in, below 1 zooms out.</param>
    /// <param name="viewportAnchor">The fixed point, in viewport pixels.</param>
    /// <returns>The zoomed and clamped viewport.</returns>
    public KumikoViewport ZoomBy(float factor, KumikoPoint viewportAnchor) => ZoomAt(Scale * factor, viewportAnchor);

    /// <summary>
    /// Places <paramref name="contentPoint"/> under <paramref name="viewportAnchor"/> at the current scale, clamped.
    /// After a relayout that moved an item the user was looking at, pass the item's new content position and the
    /// viewport point where it was drawn before.
    /// </summary>
    /// <param name="contentPoint">A point in content units.</param>
    /// <param name="viewportAnchor">Where to show it, in viewport pixels.</param>
    /// <returns>The moved and clamped viewport.</returns>
    public KumikoViewport Reanchor(KumikoPoint contentPoint, KumikoPoint viewportAnchor) =>
        With(OffsetPlacing(contentPoint, viewportAnchor, Scale), Scale, ViewportSize, ContentSize);

    /// <summary>
    /// Applies a new content extent and viewport size while keeping the user's place. The content point under the
    /// anchor keeps its position relative to the content (the same fraction of the width and height) and is drawn at
    /// the same relative place in the new viewport, clamped. Use it when the content is laid out again at a new size
    /// (for example a time axis stretched to a new range) or the viewport is resized. Along an axis on which the old
    /// content was empty, the content point is kept as it is.
    /// </summary>
    /// <param name="contentSize">The new extent of the content, in content units.</param>
    /// <param name="viewportSize">The new size of the viewport, in viewport pixels.</param>
    /// <param name="relativeAnchor">
    /// The place to keep, as a fraction of the viewport size: (0, 0) is the top-left corner, (0.5, 0.5) the center
    /// and (1, 1) the bottom-right corner.
    /// </param>
    /// <returns>The relaid-out and clamped viewport.</returns>
    public KumikoViewport Relayout(KumikoSize contentSize, KumikoSize viewportSize, KumikoPoint relativeAnchor)
    {
        var newContent = NonNegative(contentSize);
        var newViewport = NonNegative(viewportSize);
        var anchored = ViewportToContent(new KumikoPoint(relativeAnchor.X * ViewportSize.Width, relativeAnchor.Y * ViewportSize.Height));
        float x = ContentSize.Width > 0 ? anchored.X / ContentSize.Width * newContent.Width : anchored.X;
        float y = ContentSize.Height > 0 ? anchored.Y / ContentSize.Height * newContent.Height : anchored.Y;
        var newAnchor = new KumikoPoint(relativeAnchor.X * newViewport.Width, relativeAnchor.Y * newViewport.Height);
        return With(OffsetPlacing(new KumikoPoint(x, y), newAnchor, Scale), Scale, newViewport, newContent);
    }

    /// <summary>Returns a viewport with a new content extent, clamped, keeping the offset where it can.</summary>
    /// <param name="contentSize">The new extent of the content, in content units.</param>
    /// <returns>The clamped viewport.</returns>
    public KumikoViewport WithContentSize(KumikoSize contentSize) => With(Offset, Scale, ViewportSize, contentSize);

    /// <summary>Returns a viewport with a new viewport size, clamped, keeping the offset where it can.</summary>
    /// <param name="viewportSize">The new size of the viewport, in viewport pixels.</param>
    /// <returns>The clamped viewport.</returns>
    public KumikoViewport WithViewportSize(KumikoSize viewportSize) => With(Offset, Scale, viewportSize, ContentSize);

    /// <summary>Returns a viewport with new scale limits, clamping the scale (about the top-left corner) and the offset.</summary>
    /// <param name="minScale">The smallest scale; greater than 0.</param>
    /// <param name="maxScale">The largest scale; at least <paramref name="minScale"/>.</param>
    /// <returns>The clamped viewport.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The limits are not valid; see the constructor.</exception>
    public KumikoViewport WithScaleLimits(float minScale, float maxScale) =>
        new(Offset, Scale, ViewportSize, ContentSize, minScale, maxScale, CentersSmallContent);

    /// <summary>Returns a viewport that centers small content, or places it at the start, clamped.</summary>
    /// <param name="centersSmallContent">Whether content smaller than the visible region is centered.</param>
    /// <returns>The clamped viewport.</returns>
    public KumikoViewport WithCentersSmallContent(bool centersSmallContent) =>
        new(Offset, Scale, ViewportSize, ContentSize, MinScale, MaxScale, centersSmallContent);

    /// <summary>
    /// A viewport over the grid's scroll state at scale 1: its offsets, its viewport size, and its content size
    /// including <see cref="ScrollState.BottomInset"/>, so both clamp to the same range.
    /// </summary>
    /// <param name="state">The scroll state.</param>
    /// <returns>The viewport.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    public static KumikoViewport FromScrollState(ScrollState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new KumikoViewport(
            new KumikoPoint(state.OffsetX, state.OffsetY), 1f,
            new KumikoSize(state.ViewportWidth, state.ViewportHeight),
            new KumikoSize(state.ContentWidth, state.ContentHeight + state.BottomInset),
            1f, 1f, false);
    }

    /// <summary>
    /// Scrolls <paramref name="state"/> to this viewport's offset with <see cref="ScrollState.ScrollTo"/>, which
    /// clamps it and raises one <see cref="ScrollState.ScrollChanged"/> when it moved. The offset is in content units,
    /// which are the grid's pixels at scale 1.
    /// </summary>
    /// <param name="state">The scroll state to update.</param>
    /// <exception cref="ArgumentNullException"><paramref name="state"/> is null.</exception>
    public void ApplyTo(ScrollState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.ScrollTo(Offset.X, Offset.Y);
    }

    /// <summary>Whether both viewports have the same values.</summary>
    /// <param name="other">The viewport to compare with.</param>
    /// <returns>True when every value is equal.</returns>
    public bool Equals(KumikoViewport other) =>
        Offset.X.Equals(other.Offset.X) && Offset.Y.Equals(other.Offset.Y) && Scale.Equals(other.Scale)
        && MinScale.Equals(other.MinScale) && MaxScale.Equals(other.MaxScale)
        && ViewportSize.Width.Equals(other.ViewportSize.Width) && ViewportSize.Height.Equals(other.ViewportSize.Height)
        && ContentSize.Width.Equals(other.ContentSize.Width) && ContentSize.Height.Equals(other.ContentSize.Height)
        && CentersSmallContent == other.CentersSmallContent;

    /// <summary>Whether <paramref name="obj"/> is an equal viewport.</summary>
    /// <param name="obj">The object to compare with.</param>
    /// <returns>True when equal.</returns>
    public override bool Equals(object? obj) => obj is KumikoViewport other && Equals(other);

    /// <summary>A hash code of the values.</summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Offset.X);
        hash.Add(Offset.Y);
        hash.Add(Scale);
        hash.Add(MinScale);
        hash.Add(MaxScale);
        hash.Add(ViewportSize.Width);
        hash.Add(ViewportSize.Height);
        hash.Add(ContentSize.Width);
        hash.Add(ContentSize.Height);
        hash.Add(CentersSmallContent);
        return hash.ToHashCode();
    }

    /// <summary>Whether two viewports have the same values.</summary>
    /// <param name="left">The first viewport.</param>
    /// <param name="right">The second viewport.</param>
    /// <returns>True when equal.</returns>
    public static bool operator ==(KumikoViewport left, KumikoViewport right) => left.Equals(right);

    /// <summary>Whether two viewports differ.</summary>
    /// <param name="left">The first viewport.</param>
    /// <param name="right">The second viewport.</param>
    /// <returns>True when they differ.</returns>
    public static bool operator !=(KumikoViewport left, KumikoViewport right) => !left.Equals(right);

    /// <summary>Returns the offset, scale and sizes for debugging.</summary>
    /// <returns>A short description.</returns>
    public override string ToString() =>
        FormattableString.Invariant($"Offset=({Offset.X}, {Offset.Y}) Scale={Scale} Viewport={ViewportSize.Width}x{ViewportSize.Height} Content={ContentSize.Width}x{ContentSize.Height}");

    // ---- arithmetic ----------------------------------------------------------------------------------------

    private KumikoViewport With(KumikoPoint offset, float scale, KumikoSize viewportSize, KumikoSize contentSize) =>
        new(offset, scale, viewportSize, contentSize, MinScale, MaxScale, CentersSmallContent);

    /// <summary>The offset that draws <paramref name="contentPoint"/> at <paramref name="viewportPoint"/> at <paramref name="scale"/>.</summary>
    private static KumikoPoint OffsetPlacing(KumikoPoint contentPoint, KumikoPoint viewportPoint, float scale) =>
        new(contentPoint.X - viewportPoint.X / scale, contentPoint.Y - viewportPoint.Y / scale);

    private static float ClampScale(float scale, float min, float max) =>
        float.IsNaN(scale) ? min : Math.Clamp(scale, min, max);

    private static KumikoSize NonNegative(KumikoSize size) =>
        new(NonNegative(size.Width), NonNegative(size.Height));

    private static float NonNegative(float value) => float.IsFinite(value) && value > 0 ? value : 0;

    private static KumikoPoint ClampOffset(KumikoPoint offset, float scale, KumikoSize viewport, KumikoSize content, bool center) =>
        new(ClampAxis(offset.X, viewport.Width / scale, content.Width, center),
            ClampAxis(offset.Y, viewport.Height / scale, content.Height, center));

    private static float ClampAxis(float offset, float visible, float content, bool center)
    {
        float max = content - visible;
        if (max <= 0)
            return center ? max / 2 : 0; // content fits: centered (a negative offset) or at the start
        return float.IsNaN(offset) ? 0 : Math.Clamp(offset, 0, max);
    }
}
