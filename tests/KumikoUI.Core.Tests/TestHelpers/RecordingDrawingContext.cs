using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.TestHelpers;

/// <summary>The kind of drawing call a <see cref="RecordingDrawingContext"/> recorded.</summary>
internal enum DrawOpKind
{
    FillRect,
    DrawRect,
    FillRoundRect,
    DrawRoundRect,
    Line,
    FillPolygon,
    Polyline,
    Text,
    TextInRect,
    Image,

    // IVectorDrawingContext (#453)
    FillPath,
    GradientFillPath,
    StrokePath,
    GradientFillRect,
    StyledLine,
    FillCircle,
    DrawCircle,
    FillArc,
    DrawArc,
    Rotate,
    Scale,
    SaveLayer,
    RotatedText,
}

/// <summary>
/// One recorded drawing call. Geometry is in viewport coordinates (every active
/// <see cref="IDrawingContext.Translate"/> applied). Paint values are copied at call time, so a
/// paint the renderer reuses or mutates later does not change what was recorded.
/// </summary>
/// <param name="Index">Position in the call sequence (z-order: higher draws on top).</param>
/// <param name="Kind">The drawing call.</param>
/// <param name="Rect">The target rectangle; a line's bounding box; a positioned text's measured box.</param>
/// <param name="Color">Paint colour.</param>
/// <param name="Style">Paint style (fill or stroke).</param>
/// <param name="StrokeWidth">Paint stroke width.</param>
/// <param name="Font">Paint font, if any.</param>
/// <param name="Clip">
/// Intersection of every active <see cref="IDrawingContext.ClipRect"/>; null when unclipped. A
/// <see cref="DrawOpKind.TextInRect"/> call's own rectangle clip is not folded in (see <see cref="ClipsToRect"/>).
/// </param>
/// <param name="Text">The text, for text calls.</param>
/// <param name="HAlign">Horizontal alignment, for <see cref="DrawOpKind.TextInRect"/>.</param>
/// <param name="ClipsToRect">Whether a <see cref="DrawOpKind.TextInRect"/> call clips to its own rectangle.</param>
/// <param name="X1">Line start X (viewport).</param>
/// <param name="Y1">Line start Y (viewport).</param>
/// <param name="X2">Line end X (viewport).</param>
/// <param name="Y2">Line end Y (viewport).</param>
/// <param name="Points">Vertices (viewport) of a <see cref="DrawOpKind.FillPolygon"/> or <see cref="DrawOpKind.Polyline"/>.</param>
/// <param name="PathCommands">A copy of the commands of a path op, untranslated (<see cref="Rect"/> is their translated bounds).</param>
/// <param name="Gradient">The gradient of a gradient fill.</param>
/// <param name="StrokeStyle">The stroke style of a stroke op (null when the call passed null).</param>
/// <param name="Angle">An arc's start angle, a rotation's or a rotated text's degrees.</param>
/// <param name="Sweep">An arc's sweep angle.</param>
/// <param name="UseCenter">Whether a filled arc is a wedge.</param>
/// <param name="Opacity">A layer's opacity.</param>
/// <param name="ScaleX">A scale op's horizontal factor.</param>
/// <param name="ScaleY">A scale op's vertical factor.</param>
internal sealed record DrawOp(
    int Index,
    DrawOpKind Kind,
    KumikoRect Rect,
    KumikoColor Color,
    float StrokeWidth,
    KumikoFont? Font,
    KumikoRect? Clip,
    string? Text = null,
    KumikoTextAlignment HAlign = KumikoTextAlignment.Left,
    bool ClipsToRect = false,
    float X1 = 0, float Y1 = 0, float X2 = 0, float Y2 = 0,
    KumikoPoint[]? Points = null,
    KumikoPathCommand[]? PathCommands = null,
    KumikoGradient? Gradient = null,
    KumikoStrokeStyle? StrokeStyle = null,
    float Angle = 0, float Sweep = 0,
    bool UseCenter = false,
    float Opacity = 1,
    float ScaleX = 1, float ScaleY = 1)
{
    /// <summary>
    /// The part of <see cref="Rect"/> that can reach the screen: <see cref="Rect"/> intersected with
    /// <see cref="Clip"/>. Null when the op is clipped away entirely.
    /// </summary>
    public KumikoRect? Visible => Clip is { } clip ? RectMath.Intersect(Rect, clip) : Rect;

    public bool IsText => Kind is DrawOpKind.Text or DrawOpKind.TextInRect or DrawOpKind.RotatedText;

    public override string ToString() =>
        $"#{Index} {Kind} {Text} ({Rect.X:0.#},{Rect.Y:0.#} {Rect.Width:0.#}x{Rect.Height:0.#}) {Color}" +
        (Clip is { } c ? $" clip({c.X:0.#},{c.Y:0.#} {c.Width:0.#}x{c.Height:0.#})" : "");
}

/// <summary>Rectangle helpers for clip assertions.</summary>
internal static class RectMath
{
    /// <summary>The overlap of two rectangles, or null when they do not overlap (touching edges do not count).</summary>
    public static KumikoRect? Intersect(KumikoRect a, KumikoRect b)
    {
        float left = Math.Max(a.Left, b.Left);
        float top = Math.Max(a.Top, b.Top);
        float right = Math.Min(a.Right, b.Right);
        float bottom = Math.Min(a.Bottom, b.Bottom);
        // Lines have a zero-width or zero-height bounding box; keep them when they lie inside the clip.
        if (right < left || bottom < top) return null;
        if ((right <= left && a.Width > 0) || (bottom <= top && a.Height > 0)) return null;
        return new KumikoRect(left, top, right - left, bottom - top);
    }

    /// <summary>The horizontal overlap of a rectangle with the band [left, right).</summary>
    public static float HorizontalOverlap(KumikoRect r, float left, float right) =>
        Math.Max(0, Math.Min(r.Right, right) - Math.Max(r.Left, left));
}

/// <summary>
/// An <see cref="IDrawingContext"/> that records every drawing call, with the clip and translation
/// in effect, so tests can assert what was drawn, where, in which z-order and what reached the
/// screen — without SkiaSharp. Text measures monospace: <see cref="CharWidth"/> px per character,
/// <see cref="TextHeight"/> px tall.
/// <para>
/// It implements <see cref="IVectorDrawingContext"/> too (#453). Only translation is folded into recorded geometry;
/// <see cref="IVectorDrawingContext.Rotate"/>, <see cref="IVectorDrawingContext.Scale"/> and
/// <see cref="IVectorDrawingContext.SaveLayer"/> are recorded as ops of their own, and <see cref="Rotation"/>,
/// <see cref="ScaleX"/>, <see cref="ScaleY"/> and <see cref="LayerDepth"/> track their effect until the matching
/// <see cref="Restore"/>.
/// </para>
/// </summary>
/// <param name="charWidth">
/// The width of a character. <see cref="NarrowCharWidth"/> keeps a popup that widens for its labels at its least width, for
/// tests that press at fixed places in it.
/// </param>
internal sealed class RecordingDrawingContext(float charWidth = RecordingDrawingContext.CharWidth) : IVectorDrawingContext
{
    public const float NarrowCharWidth = 2f;
    public const float CharWidth = 8f;
    public const float TextHeight = 14f;

    private readonly Stack<(float Tx, float Ty, KumikoRect? Clip, float Rotation, float ScaleX, float ScaleY, bool Layer)> _saved = new();
    private float _tx, _ty;
    private KumikoRect? _clip;

    /// <summary>The rotation in effect, in degrees (the sum of the <see cref="Rotate"/> calls since the last restore).</summary>
    public float Rotation { get; private set; }

    /// <summary>The horizontal scale in effect.</summary>
    public float ScaleX { get; private set; } = 1;

    /// <summary>The vertical scale in effect.</summary>
    public float ScaleY { get; private set; } = 1;

    /// <summary>The number of opacity layers open.</summary>
    public int LayerDepth { get; private set; }

    /// <summary>Every recorded call, in call order.</summary>
    public List<DrawOp> Ops { get; } = new();

    /// <summary>Highest <see cref="Save"/> nesting reached.</summary>
    public int MaxSaveDepth { get; private set; }

    /// <summary><see cref="Restore"/> calls without a matching <see cref="Save"/>.</summary>
    public int UnbalancedRestores { get; private set; }

    /// <summary>Current <see cref="Save"/> nesting; zero after a balanced frame.</summary>
    public int SaveDepth => _saved.Count;

    // ── Queries ───────────────────────────────────────────────────

    public IEnumerable<DrawOp> Fills => Ops.Where(o => o.Kind is DrawOpKind.FillRect or DrawOpKind.FillRoundRect);
    public IEnumerable<DrawOp> Polygons => Ops.Where(o => o.Kind == DrawOpKind.FillPolygon);
    public IEnumerable<DrawOp> Polylines => Ops.Where(o => o.Kind == DrawOpKind.Polyline);
    public IEnumerable<DrawOp> Lines => Ops.Where(o => o.Kind == DrawOpKind.Line);
    public IEnumerable<DrawOp> Texts => Ops.Where(o => o.IsText);

    /// <summary>Text ops whose text equals <paramref name="text"/>.</summary>
    public IEnumerable<DrawOp> TextsEqual(string text) => Texts.Where(o => o.Text == text);

    /// <summary>The single text op with this exact text; fails when there is none or several.</summary>
    public DrawOp SingleText(string text)
    {
        var matches = TextsEqual(text).ToList();
        Assert.True(matches.Count == 1,
            $"expected one '{text}' text op, found {matches.Count}:{Environment.NewLine}{string.Join(Environment.NewLine, matches)}");
        return matches[0];
    }

    // ── IDrawingContext ───────────────────────────────────────────

    private KumikoRect Map(KumikoRect r) => new(r.X + _tx, r.Y + _ty, r.Width, r.Height);

    private void Record(DrawOpKind kind, KumikoRect rect, KumikoPaint paint, string? text = null,
        KumikoTextAlignment hAlign = KumikoTextAlignment.Left, bool clipsToRect = false,
        float x1 = 0, float y1 = 0, float x2 = 0, float y2 = 0, KumikoPoint[]? points = null)
    {
        Ops.Add(new DrawOp(Ops.Count, kind, rect, paint.Color, paint.StrokeWidth, paint.Font, _clip,
            text, hAlign, clipsToRect, x1, y1, x2, y2, points));
    }

    private void RecordVector(DrawOp op) => Ops.Add(op with { Index = Ops.Count, Clip = _clip });

    private static DrawOp VectorOp(DrawOpKind kind, KumikoRect rect, KumikoPaint? paint) =>
        new(0, kind, rect, paint?.Color ?? default, paint?.StrokeWidth ?? 0, paint?.Font, null);

    public void FillRect(KumikoRect rect, KumikoPaint paint) => Record(DrawOpKind.FillRect, Map(rect), paint);
    public void DrawRect(KumikoRect rect, KumikoPaint paint) => Record(DrawOpKind.DrawRect, Map(rect), paint);
    public void FillRoundRect(KumikoRect rect, float cornerRadius, KumikoPaint paint) => Record(DrawOpKind.FillRoundRect, Map(rect), paint);
    public void DrawRoundRect(KumikoRect rect, float cornerRadius, KumikoPaint paint) => Record(DrawOpKind.DrawRoundRect, Map(rect), paint);

    public void DrawLine(float x1, float y1, float x2, float y2, KumikoPaint paint)
    {
        x1 += _tx; x2 += _tx; y1 += _ty; y2 += _ty;
        var box = new KumikoRect(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1));
        Record(DrawOpKind.Line, box, paint, x1: x1, y1: y1, x2: x2, y2: y2);
    }

    public void FillPolygon(ReadOnlySpan<KumikoPoint> points, KumikoPaint paint) =>
        RecordPoints(DrawOpKind.FillPolygon, points, paint);

    public void DrawPolyline(ReadOnlySpan<KumikoPoint> points, KumikoPaint paint) =>
        RecordPoints(DrawOpKind.Polyline, points, paint);

    private void RecordPoints(DrawOpKind kind, ReadOnlySpan<KumikoPoint> points, KumikoPaint paint)
    {
        var mapped = new KumikoPoint[points.Length];
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < points.Length; i++)
        {
            mapped[i] = new KumikoPoint(points[i].X + _tx, points[i].Y + _ty);
            minX = Math.Min(minX, mapped[i].X); maxX = Math.Max(maxX, mapped[i].X);
            minY = Math.Min(minY, mapped[i].Y); maxY = Math.Max(maxY, mapped[i].Y);
        }
        var box = points.Length == 0 ? default : new KumikoRect(minX, minY, maxX - minX, maxY - minY);
        Record(kind, box, paint, points: mapped);
    }

    public void DrawText(string text, float x, float y, KumikoPaint paint)
    {
        var size = MeasureText(text, paint);
        // y is the baseline; the measured box sits above it.
        Record(DrawOpKind.Text, Map(new KumikoRect(x, y - size.Height, size.Width, size.Height)), paint, text);
    }

    public void DrawTextInRect(string text, KumikoRect rect, KumikoPaint paint,
        KumikoTextAlignment hAlign = KumikoTextAlignment.Left,
        KumikoVerticalAlignment vAlign = KumikoVerticalAlignment.Center,
        bool clip = true) =>
        Record(DrawOpKind.TextInRect, Map(rect), paint, text, hAlign, clip);

    public KumikoSize MeasureText(string text, KumikoPaint paint) => new(text.Length * charWidth, TextHeight);

    /// <summary>
    /// The text a <see cref="DrawOpKind.TextInRect"/> call shows on screen, by the rule the SkiaSharp context
    /// applies (<see cref="KumikoTextLayout.LayOut"/> on one line): text wider than its rectangle is cut to the
    /// whole characters that fit beside an ellipsis. Measures with this context's monospace <see cref="CharWidth"/>.
    /// </summary>
    public static string ShownText(DrawOp op)
    {
        string text = op.Text ?? string.Empty;
        if (op.Kind != DrawOpKind.TextInRect)
            return text;
        var lines = KumikoTextLayout.LayOut(text, op.Rect.Width, KumikoTextWrap.None, 1, s => s.Length * CharWidth);
        return lines.Count == 0 ? string.Empty : lines.GetLine(0);
    }

    public KumikoFontMetrics GetFontMetrics(KumikoPaint paint) => new(-11, 3, 2);

    public void ClipRect(KumikoRect rect)
    {
        var mapped = Map(rect);
        _clip = _clip is { } c ? RectMath.Intersect(c, mapped) ?? KumikoRect.Empty : mapped;
    }

    public void Save() => Push(layer: false);

    private void Push(bool layer)
    {
        _saved.Push((_tx, _ty, _clip, Rotation, ScaleX, ScaleY, layer));
        MaxSaveDepth = Math.Max(MaxSaveDepth, _saved.Count);
    }

    public void Restore()
    {
        if (_saved.Count == 0) { UnbalancedRestores++; return; }
        (_tx, _ty, _clip, float rotation, float scaleX, float scaleY, bool layer) = _saved.Pop();
        (Rotation, ScaleX, ScaleY) = (rotation, scaleX, scaleY);
        if (layer)
            LayerDepth--;
    }

    public void Translate(float dx, float dy) { _tx += dx; _ty += dy; }

    public void DrawImage(object image, KumikoRect destRect) =>
        Record(DrawOpKind.Image, Map(destRect), new KumikoPaint());

    // ── IVectorDrawingContext ─────────────────────────────────────

    public IEnumerable<DrawOp> PathOps => Ops.Where(o => o.Kind is DrawOpKind.FillPath or DrawOpKind.GradientFillPath or DrawOpKind.StrokePath);

    /// <summary>The translated bounds of every point a path's commands name (an arc contributes its oval).</summary>
    private KumikoRect PathBounds(KumikoPath path)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        void Add(KumikoPoint p) { minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y); maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y); }
        foreach (var c in path.Commands)
        {
            switch (c.Verb)
            {
                case KumikoPathVerb.Move or KumikoPathVerb.Line: Add(c.Point1); break;
                case KumikoPathVerb.Quad: Add(c.Point1); Add(c.Point2); break;
                case KumikoPathVerb.Cubic: Add(c.Point1); Add(c.Point2); Add(c.Point3); break;
                case KumikoPathVerb.Arc: Add(new KumikoPoint(c.Oval.Left, c.Oval.Top)); Add(new KumikoPoint(c.Oval.Right, c.Oval.Bottom)); break;
            }
        }
        return minX > maxX ? Map(KumikoRect.Empty) : Map(new KumikoRect(minX, minY, maxX - minX, maxY - minY));
    }

    public void FillPath(KumikoPath path, KumikoPaint paint) =>
        RecordVector(VectorOp(DrawOpKind.FillPath, PathBounds(path), paint) with { PathCommands = path.Commands.ToArray() });

    public void FillPath(KumikoPath path, KumikoGradient gradient) =>
        RecordVector(VectorOp(DrawOpKind.GradientFillPath, PathBounds(path), null) with { PathCommands = path.Commands.ToArray(), Gradient = gradient });

    public void StrokePath(KumikoPath path, KumikoPaint paint, KumikoStrokeStyle? strokeStyle) =>
        RecordVector(VectorOp(DrawOpKind.StrokePath, PathBounds(path), paint) with { PathCommands = path.Commands.ToArray(), StrokeStyle = strokeStyle });

    public void FillRect(KumikoRect rect, KumikoGradient gradient) =>
        RecordVector(VectorOp(DrawOpKind.GradientFillRect, Map(rect), null) with { Gradient = gradient });

    public void DrawLine(float x1, float y1, float x2, float y2, KumikoPaint paint, KumikoStrokeStyle? strokeStyle)
    {
        x1 += _tx; x2 += _tx; y1 += _ty; y2 += _ty;
        var box = new KumikoRect(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1));
        RecordVector(VectorOp(DrawOpKind.StyledLine, box, paint) with { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, StrokeStyle = strokeStyle });
    }

    private KumikoRect CircleBox(KumikoPoint center, float radius) =>
        Map(new KumikoRect(center.X - radius, center.Y - radius, radius * 2, radius * 2));

    public void FillCircle(KumikoPoint center, float radius, KumikoPaint paint) =>
        RecordVector(VectorOp(DrawOpKind.FillCircle, CircleBox(center, radius), paint));

    public void DrawCircle(KumikoPoint center, float radius, KumikoPaint paint, KumikoStrokeStyle? strokeStyle) =>
        RecordVector(VectorOp(DrawOpKind.DrawCircle, CircleBox(center, radius), paint) with { StrokeStyle = strokeStyle });

    public void FillArc(KumikoRect oval, float startAngle, float sweepAngle, bool useCenter, KumikoPaint paint) =>
        RecordVector(VectorOp(DrawOpKind.FillArc, Map(oval), paint) with { Angle = startAngle, Sweep = sweepAngle, UseCenter = useCenter });

    public void DrawArc(KumikoRect oval, float startAngle, float sweepAngle, KumikoPaint paint, KumikoStrokeStyle? strokeStyle) =>
        RecordVector(VectorOp(DrawOpKind.DrawArc, Map(oval), paint) with { Angle = startAngle, Sweep = sweepAngle, StrokeStyle = strokeStyle });

    public void Rotate(float degrees)
    {
        Rotation += degrees;
        RecordVector(VectorOp(DrawOpKind.Rotate, Map(KumikoRect.Empty), null) with { Angle = degrees });
    }

    public void Scale(float scaleX, float scaleY)
    {
        (ScaleX, ScaleY) = (ScaleX * scaleX, ScaleY * scaleY);
        RecordVector(VectorOp(DrawOpKind.Scale, Map(KumikoRect.Empty), null) with { ScaleX = scaleX, ScaleY = scaleY });
    }

    public void SaveLayer(float opacity)
    {
        Push(layer: true);
        LayerDepth++;
        RecordVector(VectorOp(DrawOpKind.SaveLayer, Map(KumikoRect.Empty), null) with { Opacity = Math.Clamp(opacity, 0f, 1f) });
    }

    public void DrawRotatedText(string text, float x, float y, float degrees, KumikoPaint paint)
    {
        var size = MeasureText(text, paint);
        var box = Map(new KumikoRect(x, y - size.Height, size.Width, size.Height));
        RecordVector(VectorOp(DrawOpKind.RotatedText, box, paint) with { Text = text, Angle = degrees });
    }
}
