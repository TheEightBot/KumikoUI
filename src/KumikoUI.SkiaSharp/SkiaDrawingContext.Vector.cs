using KumikoUI.Core.Rendering;
using SkiaSharp;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.SkiaSharp;

// IVectorDrawingContext on SKCanvas (#453). Paths are converted once and cached by the resource cache until they
// change; gradients and dash effects are created once per instance; so drawing an unchanged path allocates nothing.
public sealed partial class SkiaDrawingContext
{
    /// <inheritdoc />
    /// <remarks>The native path is built on first use and again only after <paramref name="path"/> changes.</remarks>
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void FillPath(KumikoPath path, KumikoPaint paint)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(paint);
        if (path.IsEmpty) return;
        var skPath = _cache.GetVectorPath(path);
        _canvas.DrawPath(skPath, _cache.GetVectorPaint(paint, SKPaintStyle.Fill, null));
    }

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void FillPath(KumikoPath path, KumikoGradient gradient)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(gradient);
        if (path.IsEmpty) return;
        var skPath = _cache.GetVectorPath(path);
        _canvas.DrawPath(skPath, _cache.GetGradientPaint(gradient));
    }

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void StrokePath(KumikoPath path, KumikoPaint paint, KumikoStrokeStyle? strokeStyle)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(paint);
        if (path.IsEmpty) return;
        var skPath = _cache.GetVectorPath(path);
        _canvas.DrawPath(skPath, _cache.GetVectorPaint(paint, SKPaintStyle.Stroke, strokeStyle));
    }

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void FillRect(KumikoRect rect, KumikoGradient gradient)
    {
        ArgumentNullException.ThrowIfNull(gradient);
        _canvas.DrawRect(ToSKRect(rect), _cache.GetGradientPaint(gradient));
    }

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void DrawLine(float x1, float y1, float x2, float y2, KumikoPaint paint, KumikoStrokeStyle? strokeStyle)
    {
        ArgumentNullException.ThrowIfNull(paint);
        _canvas.DrawLine(x1, y1, x2, y2, _cache.GetVectorPaint(paint, SKPaintStyle.Stroke, strokeStyle));
    }

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void FillCircle(KumikoPoint center, float radius, KumikoPaint paint)
    {
        ArgumentNullException.ThrowIfNull(paint);
        _canvas.DrawCircle(center.X, center.Y, radius, _cache.GetVectorPaint(paint, SKPaintStyle.Fill, null));
    }

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void DrawCircle(KumikoPoint center, float radius, KumikoPaint paint, KumikoStrokeStyle? strokeStyle)
    {
        ArgumentNullException.ThrowIfNull(paint);
        _canvas.DrawCircle(center.X, center.Y, radius, _cache.GetVectorPaint(paint, SKPaintStyle.Stroke, strokeStyle));
    }

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void FillArc(KumikoRect oval, float startAngle, float sweepAngle, bool useCenter, KumikoPaint paint)
    {
        ArgumentNullException.ThrowIfNull(paint);
        _canvas.DrawArc(ToSKRect(oval), startAngle, sweepAngle, useCenter, _cache.GetVectorPaint(paint, SKPaintStyle.Fill, null));
    }

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void DrawArc(KumikoRect oval, float startAngle, float sweepAngle, KumikoPaint paint, KumikoStrokeStyle? strokeStyle)
    {
        ArgumentNullException.ThrowIfNull(paint);
        _canvas.DrawArc(ToSKRect(oval), startAngle, sweepAngle, false, _cache.GetVectorPaint(paint, SKPaintStyle.Stroke, strokeStyle));
    }

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void Rotate(float degrees) => _canvas.RotateDegrees(degrees);

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void Scale(float scaleX, float scaleY) => _canvas.Scale(scaleX, scaleY);

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void SaveLayer(float opacity) => _canvas.SaveLayer(_cache.GetLayerPaint(opacity));

    /// <inheritdoc />
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public void DrawRotatedText(string text, float x, float y, float degrees, KumikoPaint paint)
    {
        if (string.IsNullOrEmpty(text)) return;
        _canvas.Save();
        _canvas.Translate(x, y);
        _canvas.RotateDegrees(degrees);
        DrawText(text, 0, 0, paint);
        _canvas.Restore();
    }
}
