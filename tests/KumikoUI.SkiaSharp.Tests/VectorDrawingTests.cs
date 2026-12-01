using KumikoUI.Core.Rendering;
using SkiaSharp;

namespace KumikoUI.SkiaSharp.Tests;

/// <summary>
/// The SkiaSharp implementation of <see cref="IVectorDrawingContext"/> (#453): a golden image per group of primitives,
/// the path cache, and an allocation-free frame over a cached 10,000-segment path.
/// </summary>
[Collection(SkiaRegistrarCollection.Name)]
public sealed class VectorDrawingTests : IDisposable
{
    private const int Width = 240;
    private const int Height = 160;

    private static readonly KumikoColor Blue = new(30, 90, 200);
    private static readonly KumikoColor Orange = new(240, 130, 20);
    private static readonly KumikoColor Green = new(40, 160, 80);

    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public VectorDrawingTests(Xunit.Abstractions.ITestOutputHelper output)
    {
        _output = output;
        TestFonts.Reset();
    }

    public void Dispose() => SkiaFontRegistrar.Clear();

    private static KumikoPaint Paint(KumikoColor color, float width = 1) => new() { Color = color, StrokeWidth = width };

    private static SKBitmap Render(Action<IVectorDrawingContext> draw)
    {
        var bitmap = new SKBitmap(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        using var cache = new SkiaResourceCache();
        using (var ctx = cache.CreateContext(canvas))
        {
            Assert.True(ctx.TryGetVectorContext(out var vector));
            draw(vector);
        }

        return bitmap;
    }

    /// <summary>The share of pixels that are not white, so a golden of an empty image cannot pass unnoticed.</summary>
    private static double InkedFraction(SKBitmap bitmap)
    {
        int inked = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                var p = bitmap.GetPixel(x, y);
                if (p.Red < 240 || p.Green < 240 || p.Blue < 240)
                    inked++;
            }
        }

        return inked / ((double)bitmap.Width * bitmap.Height);
    }

    private void AssertGolden(string name, Action<IVectorDrawingContext> draw)
    {
        using var bitmap = Render(draw);
        Assert.True(InkedFraction(bitmap) > 0.02, $"{name} drew (almost) nothing.");
        double differing = GoldenImage.AssertMatches(name, bitmap);
        _output.WriteLine($"{name}: {differing:P2} of the blocks differ.");
    }

    // ---- golden images -------------------------------------------------------------------------------------

    [Fact]
    public void Paths_WithCurvesArcsAndFillRules_MatchTheGolden() => AssertGolden("vector-paths", ctx =>
    {
        var wave = new KumikoPath();
        wave.MoveTo(10, 70);
        wave.QuadTo(40, 10, 70, 70);
        wave.CubicTo(90, 120, 110, 20, 130, 70);
        wave.LineTo(130, 90);
        wave.LineTo(10, 90);
        wave.Close();
        ctx.FillPath(wave, Paint(Blue));
        ctx.StrokePath(wave, Paint(Orange, 3), null);

        var ring = new KumikoPath { FillRule = KumikoPathFillRule.EvenOdd };
        ring.AddCircle(185, 55, 40);
        ring.AddCircle(185, 55, 20);
        ctx.FillPath(ring, Paint(Green));

        var pie = new KumikoPath();
        pie.MoveTo(60, 130);
        pie.ArcTo(new KumikoRect(30, 100, 60, 60), 180, 90);
        pie.Close();
        ctx.FillPath(pie, Paint(Orange));
        var box = new KumikoPath();
        box.AddRect(new KumikoRect(150, 110, 70, 40));
        ctx.StrokePath(box, Paint(Blue, 4), new KumikoStrokeStyle(KumikoStrokeCap.Butt, KumikoStrokeJoin.Round));
    });

    [Fact]
    public void ArcsAndCircles_MatchTheGolden() => AssertGolden("vector-arcs", ctx =>
    {
        var oval = new KumikoRect(10, 10, 80, 80);
        ctx.FillArc(oval, -90, 120, useCenter: true, Paint(Blue));
        ctx.FillArc(oval, 60, 100, useCenter: false, Paint(Orange));
        ctx.DrawArc(new KumikoRect(100, 10, 60, 80), 180, 270, Paint(Green, 6), new KumikoStrokeStyle(KumikoStrokeCap.Round, KumikoStrokeJoin.Round));
        ctx.FillCircle(new KumikoPoint(200, 50), 30, Paint(Orange));
        ctx.DrawCircle(new KumikoPoint(200, 50), 30, Paint(Blue, 3), null);
        ctx.DrawCircle(new KumikoPoint(120, 125), 25, Paint(Green, 2), KumikoStrokeStyle.Dashed(6, 4));
    });

    [Fact]
    public void LinearAndRadialGradients_MatchTheGolden() => AssertGolden("vector-gradients", ctx =>
    {
        ctx.FillRect(new KumikoRect(10, 10, 220, 40),
            new KumikoLinearGradient(new KumikoPoint(10, 0), new KumikoPoint(230, 0), Blue, Orange));
        ctx.FillRect(new KumikoRect(10, 60, 100, 90), new KumikoLinearGradient(new KumikoPoint(0, 60), new KumikoPoint(0, 150), new[]
        {
            new KumikoGradientStop(0, Green), new KumikoGradientStop(0.5f, KumikoColor.White), new KumikoGradientStop(1, Blue),
        }));
        var circle = new KumikoPath();
        circle.AddCircle(175, 105, 45);
        ctx.FillPath(circle, new KumikoRadialGradient(new KumikoPoint(165, 95), 50, KumikoColor.White, Orange));
    });

    [Fact]
    public void DashesCapsAndJoins_MatchTheGolden() => AssertGolden("vector-strokes", ctx =>
    {
        ctx.DrawLine(10, 15, 230, 15, Paint(Blue, 2), KumikoStrokeStyle.Dashed(10, 5));
        ctx.DrawLine(10, 35, 230, 35, Paint(Orange, 2), new KumikoStrokeStyle(KumikoStrokeCap.Butt, KumikoStrokeJoin.Miter, 4, new[] { 12f, 4f, 2f, 4f }, 6));
        ctx.DrawLine(20, 60, 100, 60, Paint(Green, 12), new KumikoStrokeStyle(KumikoStrokeCap.Butt, KumikoStrokeJoin.Miter));
        ctx.DrawLine(140, 60, 220, 60, Paint(Green, 12), new KumikoStrokeStyle(KumikoStrokeCap.Round, KumikoStrokeJoin.Miter));

        var zigzag = new KumikoPath();
        zigzag.MoveTo(20, 140);
        zigzag.LineTo(50, 90);
        zigzag.LineTo(80, 140);
        var miter = new KumikoPath();
        miter.MoveTo(100, 140);
        miter.LineTo(130, 90);
        miter.LineTo(160, 140);
        var bevel = new KumikoPath();
        bevel.MoveTo(180, 140);
        bevel.LineTo(205, 90);
        bevel.LineTo(230, 140);
        ctx.StrokePath(zigzag, Paint(Blue, 10), new KumikoStrokeStyle(KumikoStrokeCap.Square, KumikoStrokeJoin.Round));
        ctx.StrokePath(miter, Paint(Blue, 10), new KumikoStrokeStyle(KumikoStrokeCap.Butt, KumikoStrokeJoin.Miter));
        ctx.StrokePath(bevel, Paint(Blue, 10), new KumikoStrokeStyle(KumikoStrokeCap.Butt, KumikoStrokeJoin.Bevel));
    });

    [Fact]
    public void RotateAndScale_MatchTheGolden() => AssertGolden("vector-transforms", ctx =>
    {
        ctx.Save();
        ctx.Translate(60, 80);
        ctx.Rotate(30);
        ctx.FillRect(new KumikoRect(-30, -15, 60, 30), Paint(Blue));
        ctx.Restore();

        ctx.Save();
        ctx.Translate(150, 30);
        ctx.Scale(3, 1.5f);
        ctx.FillRect(new KumikoRect(0, 0, 20, 20), Paint(Orange)); // drawn 60 x 30
        ctx.Restore();

        ctx.Save();
        ctx.Translate(180, 120);
        ctx.Rotate(-45);
        ctx.Scale(2, 2);
        ctx.FillRect(new KumikoRect(-10, -5, 20, 10), Paint(Green));
        ctx.Restore();

        ctx.FillRect(new KumikoRect(5, 5, 10, 10), Paint(Blue)); // the state was restored
    });

    [Fact]
    public void OpacityLayers_MatchTheGolden() => AssertGolden("vector-layers", ctx =>
    {
        // Without a layer the overlap of two half-transparent circles is darker ...
        var halfBlue = Paint(new KumikoColor(30, 90, 200, 128));
        ctx.FillCircle(new KumikoPoint(45, 80), 35, halfBlue);
        ctx.FillCircle(new KumikoPoint(85, 80), 35, halfBlue);

        // ... inside a 50% layer the opaque circles fade as one shape.
        ctx.SaveLayer(0.5f);
        ctx.FillCircle(new KumikoPoint(155, 80), 35, Paint(Blue));
        ctx.FillCircle(new KumikoPoint(195, 80), 35, Paint(Blue));
        ctx.Restore();
    });

    // Rotated text has no golden image: each OS rasterizes glyphs with its own scaler, and in a small image of
    // mostly text that noise exceeds the golden tolerance (measured on CI: 2.9% of the blocks on Linux, 5% on Windows,
    // against 1%). These checks hold on every platform instead.

    private static readonly KumikoPaint s_text = new() { Color = KumikoColor.Black, Font = new KumikoFont(TestFonts.Latin, 18) };

    /// <summary>The bounding box of the non-white pixels.</summary>
    private static SKRectI InkBounds(SKBitmap bitmap)
    {
        int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                var p = bitmap.GetPixel(x, y);
                if (p.Red >= 240 && p.Green >= 240 && p.Blue >= 240)
                    continue;
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x);
                bottom = Math.Max(bottom, y);
            }
        }

        return right < 0 ? SKRectI.Empty : new SKRectI(left, top, right + 1, bottom + 1);
    }

    [Theory]
    [InlineData(-90f)]
    [InlineData(30f)]
    [InlineData(180f)]
    public void RotatedText_DrawsTheSamePixelsAsRotatingTheCanvasAboutTheOrigin(float degrees)
    {
        using var rotated = Render(ctx => ctx.DrawRotatedText("Revenue", 120, 80, degrees, s_text));
        using var reference = Render(ctx =>
        {
            ctx.Save();
            ctx.Translate(120, 80);
            ctx.Rotate(degrees);
            ctx.DrawText("Revenue", 0, 0, s_text);
            ctx.Restore();
        });

        Assert.True(InkedFraction(rotated) > 0.005, "The rotated text drew nothing.");
        Assert.Equal(reference.Bytes, rotated.Bytes);
    }

    [Fact]
    public void RotatedText_TurnsItsInkAboutTheBaselineOrigin()
    {
        using var level = Render(ctx => ctx.DrawText("Revenue", 120, 80, s_text));
        using var upward = Render(ctx => ctx.DrawRotatedText("Revenue", 120, 80, -90, s_text));
        using var upsideDown = Render(ctx => ctx.DrawRotatedText("Revenue", 120, 80, 180, s_text));
        var l = InkBounds(level);
        var u = InkBounds(upward);
        var d = InkBounds(upsideDown);

        // Level text runs right from x 120 and sits above the baseline at y 80.
        Assert.True(l.Width > 2 * l.Height, $"level ink {l}");
        Assert.InRange(l.Left, 118, 124);
        Assert.InRange(l.Bottom, 76, 86);

        // At -90 degrees it runs up from y 80 and sits left of x 120: the same box, turned.
        Assert.True(u.Height > 2 * u.Width, $"upward ink {u}");
        Assert.InRange(u.Bottom, 76, 84);
        Assert.InRange(u.Right, 116, 126);
        Assert.InRange(u.Height, l.Width - 3, l.Width + 3);

        // At 180 degrees it runs left from x 120 and hangs below the baseline.
        Assert.InRange(d.Right, 116, 122);
        Assert.InRange(d.Top, 74, 84);
        Assert.InRange(d.Width, l.Width - 3, l.Width + 3);
    }

    [Fact]
    public void OpacityLayer_FadesTheOverlapAsOneShape()
    {
        using var bitmap = Render(ctx =>
        {
            ctx.SaveLayer(0.5f);
            ctx.FillCircle(new KumikoPoint(100, 80), 40, Paint(KumikoColor.Black));
            ctx.FillCircle(new KumikoPoint(140, 80), 40, Paint(KumikoColor.Black));
            ctx.Restore();
        });

        var alone = bitmap.GetPixel(75, 80);
        var overlap = bitmap.GetPixel(120, 80);
        Assert.InRange(alone.Red, 120, 136); // half of white
        Assert.Equal(alone.Red, overlap.Red); // no darker where they overlap
    }

    // ---- the path cache ------------------------------------------------------------------------------------

    [Fact]
    public void APath_IsConvertedOnce_AndAgainOnlyAfterItChanges()
    {
        using var bitmap = new SKBitmap(Width, Height);
        using var canvas = new SKCanvas(bitmap);
        using var cache = new SkiaResourceCache();
        var path = new KumikoPath();
        path.AddCircle(50, 50, 20);
        var paint = Paint(Blue);

        for (int frame = 0; frame < 3; frame++)
        {
            using var ctx = cache.CreateContext(canvas);
            ctx.FillPath(path, paint);
            ctx.StrokePath(path, paint, KumikoStrokeStyle.Dashed(2, 2));
        }

        Assert.Equal(1, cache.VectorPathBuilds);
        path.LineTo(0, 0);
        using (var ctx = cache.CreateContext(canvas))
        {
            ctx.FillPath(path, paint);
            ctx.FillPath(path, paint);
        }

        Assert.Equal(2, cache.VectorPathBuilds);
    }

    [Fact]
    public void DisposingTheCache_ReleasesTheNativePathsShadersAndEffects()
    {
        using var bitmap = new SKBitmap(Width, Height);
        using var canvas = new SKCanvas(bitmap);
        var released = new List<object>();
        var path = new KumikoPath();
        path.AddRect(new KumikoRect(0, 0, 10, 10));
        using (var cache = new SkiaResourceCache())
        {
            cache.ResourceReleased = released.Add;
            using var ctx = cache.CreateContext(canvas);
            ctx.FillPath(path, new KumikoLinearGradient(new KumikoPoint(0, 0), new KumikoPoint(10, 0), Blue, Orange));
            ctx.StrokePath(path, Paint(Blue), KumikoStrokeStyle.Dashed(1, 1));
            ctx.SaveLayer(0.5f);
            ctx.Restore();
        } // disposes the context (ending the frame), then the cache

        Assert.Contains(released, r => r is SKPath);
        Assert.Contains(released, r => r is SKShader);
        Assert.Contains(released, r => r is SKPathEffect);
        Assert.True(released.Count(r => r is SKPaint) >= 2); // the vector paint and the layer paint
        GC.KeepAlive(path);
    }

    [Fact]
    public void EmptyPathsAndEmptyText_DrawNothing()
    {
        using var bitmap = Render(ctx =>
        {
            ctx.FillPath(new KumikoPath(), Paint(Blue));
            ctx.StrokePath(new KumikoPath(), Paint(Blue), null);
            ctx.FillPath(new KumikoPath(), new KumikoRadialGradient(new KumikoPoint(0, 0), 0, Blue, Orange));
            ctx.DrawRotatedText("", 10, 10, 45, Paint(Blue));
        });

        Assert.Equal(0, InkedFraction(bitmap));
    }

    [Fact]
    public void DegenerateGradients_FillWithTheEndColor()
    {
        using var bitmap = Render(ctx =>
        {
            var point = new KumikoPoint(50, 50);
            ctx.FillRect(new KumikoRect(0, 0, 100, 160), new KumikoLinearGradient(point, point, Blue, Orange));
            ctx.FillRect(new KumikoRect(100, 0, 70, 160), new KumikoRadialGradient(point, 0, Blue, Green));
            ctx.FillRect(new KumikoRect(170, 0, 70, 160), new KumikoLinearGradient(point, point, new[] { new KumikoGradientStop(0.3f, Blue) }));
        });

        Assert.Equal(new SKColor(Orange.R, Orange.G, Orange.B), bitmap.GetPixel(50, 80));
        Assert.Equal(new SKColor(Green.R, Green.G, Green.B), bitmap.GetPixel(130, 80));
        Assert.Equal(new SKColor(Blue.R, Blue.G, Blue.B), bitmap.GetPixel(200, 80));
    }

    // ---- per-frame cost ------------------------------------------------------------------------------------

    [Fact]
    public void DrawingACached10000SegmentPath_AllocatesNothingPerFrame()
    {
        var path = new KumikoPath(10_001);
        path.MoveTo(0, 80);
        for (int i = 1; i <= 10_000; i++)
            path.LineTo(i * 0.024f, 80 + 60 * MathF.Sin(i * 0.01f));
        var stroke = Paint(Blue, 1.5f);
        var fill = Paint(new KumikoColor(30, 90, 200, 60));
        var dashed = KumikoStrokeStyle.Dashed(4, 2);
        var gradient = new KumikoLinearGradient(new KumikoPoint(0, 20), new KumikoPoint(0, 140), Orange, Green);

        using var bitmap = new SKBitmap(Width, Height);
        using var canvas = new SKCanvas(bitmap);
        using var cache = new SkiaResourceCache();
        void Frame()
        {
            using var ctx = cache.CreateContext(canvas);
            ctx.FillPath(path, gradient);
            ctx.FillPath(path, fill);
            ctx.StrokePath(path, stroke, dashed);
            ctx.SaveLayer(0.8f);
            ctx.Rotate(5);
            ctx.Scale(1, 1);
            ctx.StrokePath(path, stroke, null);
            ctx.Restore();
        }

        for (int i = 0; i < 10; i++) Frame();
        long fewest = long.MaxValue;
        for (int run = 0; run < 5 && fewest > 0; run++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++) Frame();
            fewest = Math.Min(fewest, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        _output.WriteLine($"Fewest bytes over 20 frames: {fewest}");
        Assert.Equal(0, fewest);
        Assert.Equal(1, cache.VectorPathBuilds);
    }
}
