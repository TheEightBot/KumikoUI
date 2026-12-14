using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Rendering;

/// <summary>
/// The companion to <see cref="IDrawingContext"/> for vector graphics: paths with curves and arcs, circles, linear and
/// radial gradients, dashed strokes with caps and joins, rotation and scaling, opacity layers and rotated text.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="IDrawingContext"/> is part of the frozen 1.0 API, so it does not grow; a context that can draw more
/// implements this interface as well. The SkiaSharp context does. A control that needs these members asks for them
/// with <see cref="KumikoDrawingContextExtensions.TryGetVectorContext"/> (or an <c>is</c> check) and either falls back
/// or draws nothing when the context is a plain <see cref="IDrawingContext"/>.
/// </para>
/// <para>
/// Angles are in degrees, clockwise from the positive x axis (the y axis points down). <see cref="Rotate"/>,
/// <see cref="Scale"/> and <see cref="SaveLayer"/> change the state saved and restored by <see cref="IDrawingContext.Save"/>
/// and <see cref="IDrawingContext.Restore"/>; a stroke with a null <see cref="KumikoStrokeStyle"/> uses
/// <see cref="KumikoStrokeStyle.Default"/>. The paint's <see cref="KumikoPaint.StrokeWidth"/>, color and anti-aliasing
/// apply as they do to the <see cref="IDrawingContext"/> members.
/// </para>
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public interface IVectorDrawingContext : IDrawingContext
{
    /// <summary>Fills <paramref name="path"/> by its <see cref="KumikoPath.FillRule"/>.</summary>
    /// <param name="path">The path.</param>
    /// <param name="paint">The color and anti-aliasing.</param>
    void FillPath(KumikoPath path, KumikoPaint paint);

    /// <summary>Fills <paramref name="path"/> with a gradient, anti-aliased.</summary>
    /// <param name="path">The path.</param>
    /// <param name="gradient">The gradient.</param>
    void FillPath(KumikoPath path, KumikoGradient gradient);

    /// <summary>Strokes the outline of <paramref name="path"/>.</summary>
    /// <param name="path">The path.</param>
    /// <param name="paint">The color, width and anti-aliasing.</param>
    /// <param name="strokeStyle">The caps, joins and dashes, or null for <see cref="KumikoStrokeStyle.Default"/>.</param>
    void StrokePath(KumikoPath path, KumikoPaint paint, KumikoStrokeStyle? strokeStyle);

    /// <summary>Fills a rectangle with a gradient, anti-aliased.</summary>
    /// <param name="rect">The rectangle.</param>
    /// <param name="gradient">The gradient.</param>
    void FillRect(KumikoRect rect, KumikoGradient gradient);

    /// <summary>Draws a line with a stroke style, for example a dashed one.</summary>
    /// <param name="x1">The x coordinate of the start.</param>
    /// <param name="y1">The y coordinate of the start.</param>
    /// <param name="x2">The x coordinate of the end.</param>
    /// <param name="y2">The y coordinate of the end.</param>
    /// <param name="paint">The color, width and anti-aliasing.</param>
    /// <param name="strokeStyle">The caps and dashes, or null for <see cref="KumikoStrokeStyle.Default"/>.</param>
    void DrawLine(float x1, float y1, float x2, float y2, KumikoPaint paint, KumikoStrokeStyle? strokeStyle);

    /// <summary>Fills a circle.</summary>
    /// <param name="center">The center.</param>
    /// <param name="radius">The radius.</param>
    /// <param name="paint">The color and anti-aliasing.</param>
    void FillCircle(KumikoPoint center, float radius, KumikoPaint paint);

    /// <summary>Strokes a circle.</summary>
    /// <param name="center">The center.</param>
    /// <param name="radius">The radius.</param>
    /// <param name="paint">The color, width and anti-aliasing.</param>
    /// <param name="strokeStyle">The dashes, or null for <see cref="KumikoStrokeStyle.Default"/>.</param>
    void DrawCircle(KumikoPoint center, float radius, KumikoPaint paint, KumikoStrokeStyle? strokeStyle);

    /// <summary>Fills an arc of the ellipse inscribed in <paramref name="oval"/>: a pie wedge, or a chord segment.</summary>
    /// <param name="oval">The bounds of the ellipse.</param>
    /// <param name="startAngle">Where the arc starts, in degrees.</param>
    /// <param name="sweepAngle">How far the arc turns, in degrees; positive is clockwise.</param>
    /// <param name="useCenter">True for a wedge through the center; false to close the arc with a straight chord.</param>
    /// <param name="paint">The color and anti-aliasing.</param>
    void FillArc(KumikoRect oval, float startAngle, float sweepAngle, bool useCenter, KumikoPaint paint);

    /// <summary>Strokes an arc of the ellipse inscribed in <paramref name="oval"/>.</summary>
    /// <param name="oval">The bounds of the ellipse.</param>
    /// <param name="startAngle">Where the arc starts, in degrees.</param>
    /// <param name="sweepAngle">How far the arc turns, in degrees; positive is clockwise.</param>
    /// <param name="paint">The color, width and anti-aliasing.</param>
    /// <param name="strokeStyle">The caps and dashes, or null for <see cref="KumikoStrokeStyle.Default"/>.</param>
    void DrawArc(KumikoRect oval, float startAngle, float sweepAngle, KumikoPaint paint, KumikoStrokeStyle? strokeStyle);

    /// <summary>Rotates the drawing space about its current origin; combine with <see cref="IDrawingContext.Translate"/> to rotate about another point.</summary>
    /// <param name="degrees">The rotation, in degrees; positive is clockwise.</param>
    void Rotate(float degrees);

    /// <summary>Scales the drawing space about its current origin.</summary>
    /// <param name="scaleX">The horizontal factor.</param>
    /// <param name="scaleY">The vertical factor.</param>
    void Scale(float scaleX, float scaleY);

    /// <summary>
    /// Saves the state, as <see cref="IDrawingContext.Save"/> does, and starts a layer: everything drawn until the
    /// matching <see cref="IDrawingContext.Restore"/> is composited at <paramref name="opacity"/>, so overlapping shapes in
    /// it fade as one.
    /// </summary>
    /// <param name="opacity">The opacity of the layer, from 0 (invisible) to 1 (opaque); clamped to that range.</param>
    void SaveLayer(float opacity);

    /// <summary>
    /// Draws single-line text rotated by <paramref name="degrees"/> about its origin (<paramref name="x"/>,
    /// <paramref name="y"/>), which is the start of the baseline as in <see cref="IDrawingContext.DrawText"/>. For
    /// example, -90 draws upward, as a vertical axis title.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="x">The x coordinate of the origin.</param>
    /// <param name="y">The y coordinate of the origin (the baseline).</param>
    /// <param name="degrees">The rotation, in degrees; positive is clockwise.</param>
    /// <param name="paint">The color and font.</param>
    void DrawRotatedText(string text, float x, float y, float degrees, KumikoPaint paint);
}

/// <summary>Helpers for asking a drawing context what it supports.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public static class KumikoDrawingContextExtensions
{
    /// <summary>Returns the context as an <see cref="IVectorDrawingContext"/> when it implements one.</summary>
    /// <param name="context">The context a control was given.</param>
    /// <param name="vectorContext">The vector context, or null.</param>
    /// <returns>True when <paramref name="context"/> supports vector drawing.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is null.</exception>
    public static bool TryGetVectorContext(this IDrawingContext context, [NotNullWhen(true)] out IVectorDrawingContext? vectorContext)
    {
        ArgumentNullException.ThrowIfNull(context);
        vectorContext = context as IVectorDrawingContext;
        return vectorContext is not null;
    }
}
