using System.Runtime.CompilerServices;
using KumikoUI.Core.Rendering;
using SkiaSharp;

namespace KumikoUI.SkiaSharp;

// The native objects behind IVectorDrawingContext (#453): one SKPath per KumikoPath, rebuilt only when the path's
// Version changes; one shader per gradient and one dash effect per stroke style (both are immutable); and the two
// paints vector drawing reconfigures per call. The tables are weak, so a path, gradient or style the app drops takes
// its native copy with it; the cache releases the ones still alive when it is disposed.
public sealed partial class SkiaResourceCache
{
    private ConditionalWeakTable<KumikoPath, PathEntry> _vectorPaths = new();
    private ConditionalWeakTable<KumikoGradient, SKShader> _shaders = new();
    private ConditionalWeakTable<KumikoStrokeStyle, SKPathEffect> _dashEffects = new();
    private SKPaint? _vectorPaint;
    private SKPaint? _layerPaint;
    private long _vectorPathBuilds;

    /// <summary>The number of times a <see cref="KumikoPath"/> was converted to a native path (tests).</summary>
    internal long VectorPathBuilds => Interlocked.Read(ref _vectorPathBuilds);

    /// <summary>The native copy of <paramref name="path"/>, built on first use and rebuilt when the path has changed.</summary>
    internal SKPath GetVectorPath(KumikoPath path)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            if (_vectorPaths.TryGetValue(path, out var entry))
            {
                if (entry.Version == path.Version)
                    return entry.Path;
            }
            else
            {
                entry = new PathEntry(new SKPath());
                _vectorPaths.Add(path, entry);
            }

            Build(path, entry.Path);
            entry.Version = path.Version;
            Interlocked.Increment(ref _vectorPathBuilds);
            return entry.Path;
        }
    }

    /// <summary>The shader of <paramref name="gradient"/>, created on first use.</summary>
    internal SKShader GetShader(KumikoGradient gradient)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            if (_shaders.TryGetValue(gradient, out var shader))
                return shader;
            shader = CreateShader(gradient);
            _shaders.Add(gradient, shader);
            return shader;
        }
    }

    /// <summary>
    /// The paint vector strokes and fills draw with, set up for <paramref name="paint"/> and
    /// <paramref name="strokeStyle"/>. One paint is reconfigured per call, so it must be used before the next call.
    /// </summary>
    internal SKPaint GetVectorPaint(KumikoPaint paint, SKPaintStyle style, KumikoStrokeStyle? strokeStyle)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            var skPaint = _vectorPaint ??= new SKPaint();
            var color = paint.Color;
            skPaint.Shader = null;
            skPaint.Color = new SKColor(color.R, color.G, color.B, color.A);
            skPaint.IsAntialias = paint.IsAntiAlias;
            skPaint.Style = style;
            skPaint.StrokeWidth = paint.StrokeWidth;
            var stroke = strokeStyle ?? KumikoStrokeStyle.Default;
            skPaint.StrokeCap = stroke.Cap switch
            {
                KumikoStrokeCap.Round => SKStrokeCap.Round,
                KumikoStrokeCap.Square => SKStrokeCap.Square,
                _ => SKStrokeCap.Butt,
            };
            skPaint.StrokeJoin = stroke.Join switch
            {
                KumikoStrokeJoin.Round => SKStrokeJoin.Round,
                KumikoStrokeJoin.Bevel => SKStrokeJoin.Bevel,
                _ => SKStrokeJoin.Miter,
            };
            skPaint.StrokeMiter = stroke.MiterLimit;
            skPaint.PathEffect = style == SKPaintStyle.Stroke && stroke.IsDashed ? GetDashEffectLocked(stroke) : null;
            return skPaint;
        }
    }

    /// <summary>The paint a gradient fill draws with (the reconfigured vector paint).</summary>
    internal SKPaint GetGradientPaint(KumikoGradient gradient)
    {
        var shader = GetShader(gradient);
        lock (_gate)
        {
            ThrowIfDisposed();
            var skPaint = _vectorPaint ??= new SKPaint();
            skPaint.Color = SKColors.Black; // opaque: the shader supplies the color
            skPaint.Shader = shader;
            skPaint.IsAntialias = true;
            skPaint.Style = SKPaintStyle.Fill;
            skPaint.PathEffect = null;
            return skPaint;
        }
    }

    /// <summary>The paint of an opacity layer.</summary>
    internal SKPaint GetLayerPaint(float opacity)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            var skPaint = _layerPaint ??= new SKPaint();
            float clamped = float.IsNaN(opacity) ? 1f : Math.Clamp(opacity, 0f, 1f);
            skPaint.Color = new SKColor(0, 0, 0, (byte)MathF.Round(clamped * 255));
            return skPaint;
        }
    }

    private SKPathEffect GetDashEffectLocked(KumikoStrokeStyle stroke)
    {
        if (_dashEffects.TryGetValue(stroke, out var effect))
            return effect;
        var intervals = new float[stroke.DashPattern.Count];
        for (int i = 0; i < intervals.Length; i++)
            intervals[i] = stroke.DashPattern[i];
        effect = SKPathEffect.CreateDash(intervals, stroke.DashPhase);
        _dashEffects.Add(stroke, effect);
        return effect;
    }

    private static SKShader CreateShader(KumikoGradient gradient)
    {
        var stops = gradient.Stops;
        var colors = new SKColor[stops.Count];
        var positions = new float[stops.Count];
        for (int i = 0; i < colors.Length; i++)
        {
            var c = stops[i].Color;
            colors[i] = new SKColor(c.R, c.G, c.B, c.A);
            positions[i] = stops[i].Offset;
        }

        if (colors.Length == 1)
            return SKShader.CreateColor(colors[0]);
        return gradient switch
        {
            KumikoLinearGradient linear when LengthSquared(linear.Start, linear.End) > 0 =>
                SKShader.CreateLinearGradient(new SKPoint(linear.Start.X, linear.Start.Y), new SKPoint(linear.End.X, linear.End.Y),
                    colors, positions, SKShaderTileMode.Clamp),
            KumikoRadialGradient radial when radial.Radius > 0 =>
                SKShader.CreateRadialGradient(new SKPoint(radial.Center.X, radial.Center.Y), radial.Radius,
                    colors, positions, SKShaderTileMode.Clamp),
            _ => SKShader.CreateColor(colors[^1]), // a zero-length gradient: the end color everywhere
        };
    }

    private static float LengthSquared(KumikoPoint a, KumikoPoint b)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y;
        return dx * dx + dy * dy;
    }

    // SkiaSharp 4 marks SKPath's mutators obsolete in favor of SKPathBuilder, whose Detach/Snapshot create a new SKPath
    // per call; rewinding one SKPath per KumikoPath keeps a rebuild from allocating a new native path.
#pragma warning disable CS0618
    private static void Build(KumikoPath path, SKPath target)
    {
        target.Rewind();
        target.FillType = path.FillRule == KumikoPathFillRule.EvenOdd ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
        foreach (ref readonly var command in path.Commands)
        {
            switch (command.Verb)
            {
                case KumikoPathVerb.Move:
                    target.MoveTo(command.Point1.X, command.Point1.Y);
                    break;
                case KumikoPathVerb.Line:
                    target.LineTo(command.Point1.X, command.Point1.Y);
                    break;
                case KumikoPathVerb.Quad:
                    target.QuadTo(command.Point1.X, command.Point1.Y, command.Point2.X, command.Point2.Y);
                    break;
                case KumikoPathVerb.Cubic:
                    target.CubicTo(command.Point1.X, command.Point1.Y, command.Point2.X, command.Point2.Y,
                        command.Point3.X, command.Point3.Y);
                    break;
                case KumikoPathVerb.Arc:
                    var oval = command.Oval;
                    target.ArcTo(new SKRect(oval.Left, oval.Top, oval.Right, oval.Bottom), command.StartAngle, command.SweepAngle, false);
                    break;
                case KumikoPathVerb.Close:
                    target.Close();
                    break;
            }
        }
    }
#pragma warning restore CS0618

    private void RetireVectorLocked()
    {
        foreach (var pair in _vectorPaths)
            Retire(pair.Value.Path);
        foreach (var pair in _shaders)
            Retire(pair.Value);
        foreach (var pair in _dashEffects)
            Retire(pair.Value);
        _vectorPaths = new();
        _shaders = new();
        _dashEffects = new();
        if (_vectorPaint is not null) Retire(_vectorPaint);
        if (_layerPaint is not null) Retire(_layerPaint);
        _vectorPaint = null;
        _layerPaint = null;
    }

    private sealed class PathEntry(SKPath path)
    {
        public SKPath Path { get; } = path;
        public int Version { get; set; } = -1;
    }
}
