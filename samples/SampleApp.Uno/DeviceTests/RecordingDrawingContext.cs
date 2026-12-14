#if KUMIKO_DEVICE_TESTS
#pragma warning disable KUMIKOEXP001
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp;

namespace SampleApp.Uno.DeviceTests;

/// <summary>
/// Passes drawing on to a Skia context, so texts are measured with the target's own fonts, and keeps what was drawn: each text
/// with its place and whether it is cut off, and how many shapes of each color. <paramref name="complete"/> has the labels that
/// end in an ellipsis of their own.
/// </summary>
internal sealed class RecordingDrawingContext(SkiaDrawingContext inner, IReadOnlySet<string> complete) : IDrawingContext, IVectorDrawingContext
{
    internal sealed record DrawnText(string Text, KumikoRect Rect, float Width, bool CutOff, string Color);

    private readonly Stack<(float X, float Y, float ScaleX, float ScaleY, KumikoRect Clip)> _saved = new();
    private float _x, _y, _scaleX = 1, _scaleY = 1;
    private KumikoRect _clip = new(0, 0, 1e6f, 1e6f);

    public List<DrawnText> Texts { get; } = [];

    public Dictionary<string, int> Fills { get; } = [];

    public int Polylines { get; private set; }

    public int Images { get; private set; }

    private static string Hex(KumikoColor c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

    private KumikoRect Place(KumikoRect r) => new(_x + r.X * _scaleX, _y + r.Y * _scaleY, r.Width * _scaleX, r.Height * _scaleY);

    private void Fill(KumikoPaint paint)
    {
        string color = Hex(paint.Color);
        Fills[color] = Fills.GetValueOrDefault(color) + 1;
    }

    private void Text(string text, KumikoRect rect, float width, bool cutOff, KumikoPaint paint)
    {
        var placed = Place(rect);
        // Outside the clip nothing is seen of it: a row scrolled out, or a column under a frozen one
        if (placed.Right <= _clip.X || placed.X >= _clip.Right || placed.Bottom <= _clip.Y || placed.Y >= _clip.Bottom) return;
        Texts.Add(new DrawnText(text, placed, width, cutOff || (text.EndsWith('…') && text.Length > 1 && !complete.Contains(text)), Hex(paint.Color)));
    }

    public void ClipRect(KumikoRect rect)
    {
        var r = Place(rect);
        float x = Math.Max(r.X, _clip.X), y = Math.Max(r.Y, _clip.Y);
        _clip = new KumikoRect(x, y, Math.Max(0, Math.Min(r.Right, _clip.Right) - x), Math.Max(0, Math.Min(r.Bottom, _clip.Bottom) - y));
        inner.ClipRect(rect);
    }

    public void Save()
    {
        _saved.Push((_x, _y, _scaleX, _scaleY, _clip));
        inner.Save();
    }

    public void SaveLayer(float opacity)
    {
        _saved.Push((_x, _y, _scaleX, _scaleY, _clip));
        inner.SaveLayer(opacity);
    }

    public void Restore()
    {
        if (_saved.Count > 0) (_x, _y, _scaleX, _scaleY, _clip) = _saved.Pop();
        inner.Restore();
    }

    public void Translate(float dx, float dy)
    {
        _x += dx * _scaleX;
        _y += dy * _scaleY;
        inner.Translate(dx, dy);
    }

    public void Scale(float scaleX, float scaleY)
    {
        _scaleX *= scaleX;
        _scaleY *= scaleY;
        inner.Scale(scaleX, scaleY);
    }

    public void DrawText(string text, float x, float y, KumikoPaint paint)
    {
        var size = inner.MeasureText(text, paint);
        Text(text, new KumikoRect(x, y - size.Height, size.Width, size.Height), size.Width, false, paint);
        inner.DrawText(text, x, y, paint);
    }

    public void DrawTextInRect(string text, KumikoRect rect, KumikoPaint paint, KumikoTextAlignment horizontalAlignment,
        KumikoVerticalAlignment verticalAlignment, bool clip, KumikoTextWrap wrap)
    {
        float width = inner.MeasureText(text, paint).Width;
        bool cutOff = wrap == KumikoTextWrap.None
            ? width > rect.Width + 0.5f
            : inner.MeasureText(text, paint, rect.Width, wrap).Height > rect.Height + 1;
        Text(text, rect, width, cutOff, paint);
        inner.DrawTextInRect(text, rect, paint, horizontalAlignment, verticalAlignment, clip, wrap);
    }

    public void DrawTextInRect(string text, KumikoRect rect, KumikoPaint paint, KumikoTextAlignment horizontalAlignment,
        KumikoVerticalAlignment verticalAlignment, bool clip) =>
        DrawTextInRect(text, rect, paint, horizontalAlignment, verticalAlignment, clip, KumikoTextWrap.None);

    public void DrawRotatedText(string text, float x, float y, float degrees, KumikoPaint paint) => inner.DrawRotatedText(text, x, y, degrees, paint);

    public void FillRect(KumikoRect rect, KumikoPaint paint) { Fill(paint); inner.FillRect(rect, paint); }

    public void FillRoundRect(KumikoRect rect, float cornerRadius, KumikoPaint paint) { Fill(paint); inner.FillRoundRect(rect, cornerRadius, paint); }

    public void FillPolygon(ReadOnlySpan<KumikoPoint> points, KumikoPaint paint) { Fill(paint); inner.FillPolygon(points, paint); }

    public void FillCircle(KumikoPoint center, float radius, KumikoPaint paint) { Fill(paint); inner.FillCircle(center, radius, paint); }

    public void FillPath(KumikoPath path, KumikoPaint paint) { Fill(paint); inner.FillPath(path, paint); }

    public void FillPath(KumikoPath path, KumikoGradient gradient) => inner.FillPath(path, gradient);

    public void FillRect(KumikoRect rect, KumikoGradient gradient) => inner.FillRect(rect, gradient);

    public void FillArc(KumikoRect oval, float startAngle, float sweepAngle, bool useCenter, KumikoPaint paint) =>
        inner.FillArc(oval, startAngle, sweepAngle, useCenter, paint);

    public void DrawPolyline(ReadOnlySpan<KumikoPoint> points, KumikoPaint paint) { Polylines++; inner.DrawPolyline(points, paint); }

    public void DrawImage(object image, KumikoRect destRect) { Images++; inner.DrawImage(image, destRect); }

    public void DrawLine(float x1, float y1, float x2, float y2, KumikoPaint paint) => inner.DrawLine(x1, y1, x2, y2, paint);

    public void DrawLine(float x1, float y1, float x2, float y2, KumikoPaint paint, KumikoStrokeStyle? strokeStyle) =>
        inner.DrawLine(x1, y1, x2, y2, paint, strokeStyle);

    public void DrawRect(KumikoRect rect, KumikoPaint paint) => inner.DrawRect(rect, paint);

    public void DrawRoundRect(KumikoRect rect, float cornerRadius, KumikoPaint paint) => inner.DrawRoundRect(rect, cornerRadius, paint);

    public void DrawArc(KumikoRect oval, float startAngle, float sweepAngle, KumikoPaint paint, KumikoStrokeStyle? strokeStyle) =>
        inner.DrawArc(oval, startAngle, sweepAngle, paint, strokeStyle);

    public void DrawCircle(KumikoPoint center, float radius, KumikoPaint paint, KumikoStrokeStyle? strokeStyle) =>
        inner.DrawCircle(center, radius, paint, strokeStyle);

    public void StrokePath(KumikoPath path, KumikoPaint paint, KumikoStrokeStyle? strokeStyle) => inner.StrokePath(path, paint, strokeStyle);

    public void Rotate(float degrees) => inner.Rotate(degrees);

    public KumikoSize MeasureText(string text, KumikoPaint paint) => inner.MeasureText(text, paint);

    public KumikoSize MeasureText(string text, int start, int length, KumikoPaint paint) => inner.MeasureText(text, start, length, paint);

    public KumikoSize MeasureText(string text, KumikoPaint paint, float maxWidth, KumikoTextWrap wrap) => inner.MeasureText(text, paint, maxWidth, wrap);

    public KumikoFontMetrics GetFontMetrics(KumikoPaint paint) => inner.GetFontMetrics(paint);
}
#endif
