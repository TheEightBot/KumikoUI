using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Rendering;

/// <summary>
/// The vector drawing companion (#453) in Core: the path, gradient and stroke-style types, the support check, and the
/// recording context's version of every <see cref="IVectorDrawingContext"/> member.
/// </summary>
public sealed class VectorDrawingTests
{
    private static readonly KumikoPaint s_red = new() { Color = new KumikoColor(255, 0, 0), StrokeWidth = 2 };

    // ---- KumikoPath ----------------------------------------------------------------------------------------

    [Fact]
    public void Path_RecordsEveryCommandInOrder()
    {
        var path = new KumikoPath(0);
        path.MoveTo(1, 2);
        path.LineTo(3, 4);
        path.QuadTo(5, 6, 7, 8);
        path.CubicTo(9, 10, 11, 12, 13, 14);
        path.ArcTo(new KumikoRect(0, 0, 20, 10), 90, -45);
        path.Close();

        var c = path.Commands;
        Assert.Equal(6, path.Count);
        Assert.Equal(
            new[] { KumikoPathVerb.Move, KumikoPathVerb.Line, KumikoPathVerb.Quad, KumikoPathVerb.Cubic, KumikoPathVerb.Arc, KumikoPathVerb.Close },
            c.ToArray().Select(x => x.Verb));
        Assert.Equal(new KumikoPoint(1, 2), c[0].Point1);
        Assert.Equal(new KumikoPoint(3, 4), c[1].Point1);
        Assert.Equal((new KumikoPoint(5, 6), new KumikoPoint(7, 8)), (c[2].Point1, c[2].Point2));
        Assert.Equal((new KumikoPoint(9, 10), new KumikoPoint(11, 12), new KumikoPoint(13, 14)), (c[3].Point1, c[3].Point2, c[3].Point3));
        Assert.Equal((new KumikoRect(0, 0, 20, 10), 90f, -45f), (c[4].Oval, c[4].StartAngle, c[4].SweepAngle));
    }

    [Fact]
    public void Path_VersionChangesWithEveryMutation_AndOnlyThen()
    {
        var path = new KumikoPath();
        int v0 = path.Version;
        path.MoveTo(0, 0);
        int v1 = path.Version;
        path.FillRule = KumikoPathFillRule.EvenOdd;
        int v2 = path.Version;
        path.FillRule = KumikoPathFillRule.EvenOdd; // unchanged
        path.Reset();
        int v3 = path.Version;
        path.Reset(); // already empty

        Assert.True(v0 < v1 && v1 < v2 && v2 < v3);
        Assert.Equal(v3, path.Version);
        Assert.True(path.IsEmpty);
        Assert.Equal(KumikoPathFillRule.EvenOdd, path.FillRule); // Reset keeps the fill rule
    }

    [Fact]
    public void Path_ShapeHelpers_AddClosedContours()
    {
        var path = new KumikoPath();
        path.AddRect(new KumikoRect(10, 20, 30, 40));
        path.AddCircle(50, 50, 5);

        var verbs = path.Commands.ToArray().Select(c => c.Verb).ToArray();
        Assert.Equal(new[]
        {
            KumikoPathVerb.Move, KumikoPathVerb.Line, KumikoPathVerb.Line, KumikoPathVerb.Line, KumikoPathVerb.Close,
            KumikoPathVerb.Move, KumikoPathVerb.Arc, KumikoPathVerb.Arc, KumikoPathVerb.Close,
        }, verbs);
        Assert.Equal(new KumikoPoint(40, 60), path.Commands[2].Point1);
        Assert.Equal(new KumikoPoint(55, 50), path.Commands[5].Point1);
        Assert.Equal(new KumikoRect(45, 45, 10, 10), path.Commands[6].Oval);
    }

    [Fact]
    public void Path_GrowsPastItsCapacity()
    {
        var path = new KumikoPath(2);
        for (int i = 0; i < 10_000; i++)
            path.LineTo(i, i);

        Assert.Equal(10_000, path.Count);
        Assert.Equal(new KumikoPoint(9_999, 9_999), path.Commands[^1].Point1);
        Assert.Throws<ArgumentOutOfRangeException>(() => new KumikoPath(-1));
    }

    // ---- gradients and stroke styles -----------------------------------------------------------------------

    [Fact]
    public void Gradients_KeepTheirGeometryAndStops()
    {
        var linear = new KumikoLinearGradient(new KumikoPoint(0, 0), new KumikoPoint(10, 0), KumikoColor.Black, KumikoColor.White);
        var radial = new KumikoRadialGradient(new KumikoPoint(5, 5), -3, new[]
        {
            new KumikoGradientStop(-1, KumikoColor.Black), // clamped to 0
            new KumikoGradientStop(0.5f, KumikoColor.White),
            new KumikoGradientStop(2, KumikoColor.Black),  // clamped to 1
        });

        Assert.Equal(new KumikoPoint(10, 0), linear.End);
        Assert.Equal(2, linear.Stops.Count);
        Assert.Equal(1f, linear.Stops[1].Offset);
        Assert.Equal(0f, radial.Radius);
        Assert.Equal(new[] { 0f, 0.5f, 1f }, radial.Stops.Select(s => s.Offset));
        Assert.Equal(0f, new KumikoGradientStop(float.NaN, KumikoColor.Black).Offset);
    }

    [Fact]
    public void Gradients_RejectEmptyOrUnorderedStops()
    {
        var p = new KumikoPoint(0, 0);
        Assert.Throws<ArgumentNullException>(() => new KumikoLinearGradient(p, p, (IEnumerable<KumikoGradientStop>)null!));
        Assert.Throws<ArgumentException>(() => new KumikoLinearGradient(p, p, Array.Empty<KumikoGradientStop>()));
        Assert.Throws<ArgumentException>(() => new KumikoRadialGradient(p, 1, new[]
        {
            new KumikoGradientStop(0.8f, KumikoColor.Black), new KumikoGradientStop(0.2f, KumikoColor.White),
        }));
    }

    [Fact]
    public void StrokeStyles_ValidateTheirDashPattern()
    {
        var dashed = KumikoStrokeStyle.Dashed(4, 2);
        Assert.True(dashed.IsDashed);
        Assert.Equal(new[] { 4f, 2f }, dashed.DashPattern);
        Assert.False(KumikoStrokeStyle.Default.IsDashed);
        Assert.Equal((KumikoStrokeCap.Butt, KumikoStrokeJoin.Miter, 4f), (KumikoStrokeStyle.Default.Cap, KumikoStrokeStyle.Default.Join, KumikoStrokeStyle.Default.MiterLimit));

        var custom = new KumikoStrokeStyle(KumikoStrokeCap.Round, KumikoStrokeJoin.Bevel, 2, new[] { 1f, 2f, 3f, 4f }, float.NaN);
        Assert.Equal(0f, custom.DashPhase);
        Assert.Equal(4, custom.DashPattern.Count);

        Assert.Throws<ArgumentException>(() => new KumikoStrokeStyle(KumikoStrokeCap.Butt, KumikoStrokeJoin.Miter, 4, new[] { 1f }, 0));
        Assert.Throws<ArgumentException>(() => new KumikoStrokeStyle(KumikoStrokeCap.Butt, KumikoStrokeJoin.Miter, 4, new[] { 1f, -1f }, 0));
        Assert.Throws<ArgumentException>(() => KumikoStrokeStyle.Dashed(0, 0));
        Assert.Throws<ArgumentException>(() => KumikoStrokeStyle.Dashed(float.PositiveInfinity, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new KumikoStrokeStyle(KumikoStrokeCap.Butt, KumikoStrokeJoin.Miter, 0.5f, [], 0));
        Assert.Throws<ArgumentNullException>(() => new KumikoStrokeStyle(KumikoStrokeCap.Butt, KumikoStrokeJoin.Miter, 4, null!, 0));
    }

    // ---- support check -------------------------------------------------------------------------------------

    [Fact]
    public void TryGetVectorContext_IsTrueOnlyForVectorContexts()
    {
        IDrawingContext plain = new NoOpDrawingContext(); // implements only the frozen interface, and still compiles
        IDrawingContext recording = new RecordingDrawingContext();

        Assert.False(plain.TryGetVectorContext(out var none));
        Assert.Null(none);
        Assert.True(recording.TryGetVectorContext(out var vector));
        Assert.Same(recording, vector);
        Assert.Throws<ArgumentNullException>(() => ((IDrawingContext)null!).TryGetVectorContext(out _));
    }

    // ---- the recording context -----------------------------------------------------------------------------

    [Fact]
    public void Recording_Paths_CopyTheirCommands_AndReportTranslatedBounds()
    {
        var ctx = new RecordingDrawingContext();
        var path = new KumikoPath();
        path.MoveTo(0, 0);
        path.CubicTo(10, -5, 20, 25, 30, 10);
        var gradient = new KumikoLinearGradient(new KumikoPoint(0, 0), new KumikoPoint(30, 0), KumikoColor.Black, KumikoColor.White);
        var dashes = KumikoStrokeStyle.Dashed(3, 1);

        ctx.Translate(100, 50);
        ctx.FillPath(path, s_red);
        ctx.FillPath(path, gradient);
        ctx.StrokePath(path, s_red, dashes);
        path.LineTo(99, 99); // later changes do not alter what was recorded

        var ops = ctx.PathOps.ToList();
        Assert.Equal(new[] { DrawOpKind.FillPath, DrawOpKind.GradientFillPath, DrawOpKind.StrokePath }, ops.Select(o => o.Kind));
        Assert.All(ops, o => Assert.Equal(new KumikoRect(100, 45, 30, 30), o.Rect));
        Assert.All(ops, o => Assert.Equal(2, o.PathCommands!.Length));
        Assert.Equal(s_red.Color, ops[0].Color);
        Assert.Same(gradient, ops[1].Gradient);
        Assert.Same(dashes, ops[2].StrokeStyle);
        Assert.Equal(2f, ops[2].StrokeWidth);
    }

    [Fact]
    public void Recording_ShapesAndLines_AreTranslated()
    {
        var ctx = new RecordingDrawingContext();
        var gradient = new KumikoRadialGradient(new KumikoPoint(0, 0), 5, KumikoColor.White, KumikoColor.Black);
        ctx.Translate(10, 20);

        ctx.FillRect(new KumikoRect(0, 0, 5, 5), gradient);
        ctx.DrawLine(0, 0, 10, 0, s_red, KumikoStrokeStyle.Dashed(2, 2));
        ctx.FillCircle(new KumikoPoint(5, 5), 5, s_red);
        ctx.DrawCircle(new KumikoPoint(5, 5), 5, s_red, null);
        ctx.FillArc(new KumikoRect(0, 0, 10, 10), -90, 120, true, s_red);
        ctx.DrawArc(new KumikoRect(0, 0, 10, 10), 0, 45, s_red, null);

        var o = ctx.Ops;
        Assert.Equal((DrawOpKind.GradientFillRect, new KumikoRect(10, 20, 5, 5)), (o[0].Kind, o[0].Rect));
        Assert.Same(gradient, o[0].Gradient);
        Assert.Equal((DrawOpKind.StyledLine, 10f, 20f, 20f, 20f), (o[1].Kind, o[1].X1, o[1].Y1, o[1].X2, o[1].Y2));
        Assert.True(o[1].StrokeStyle!.IsDashed);
        Assert.Equal((DrawOpKind.FillCircle, new KumikoRect(10, 20, 10, 10)), (o[2].Kind, o[2].Rect));
        Assert.Equal((DrawOpKind.DrawCircle, new KumikoRect(10, 20, 10, 10)), (o[3].Kind, o[3].Rect));
        Assert.Equal((DrawOpKind.FillArc, -90f, 120f, true), (o[4].Kind, o[4].Angle, o[4].Sweep, o[4].UseCenter));
        Assert.Equal((DrawOpKind.DrawArc, 0f, 45f, false), (o[5].Kind, o[5].Angle, o[5].Sweep, o[5].UseCenter));
        Assert.Equal(new KumikoRect(10, 20, 10, 10), o[5].Rect);
    }

    [Fact]
    public void Recording_TransformsAndLayers_AreSavedAndRestored()
    {
        var ctx = new RecordingDrawingContext();

        ctx.Save();
        ctx.Rotate(30);
        ctx.Scale(2, 3);
        ctx.SaveLayer(1.5f);
        ctx.Rotate(15);
        Assert.Equal((45f, 2f, 3f, 1), (ctx.Rotation, ctx.ScaleX, ctx.ScaleY, ctx.LayerDepth));
        ctx.Restore();
        Assert.Equal((30f, 0), (ctx.Rotation, ctx.LayerDepth));
        ctx.Restore();

        Assert.Equal((0f, 1f, 1f, 0, 0), (ctx.Rotation, ctx.ScaleX, ctx.ScaleY, ctx.LayerDepth, ctx.SaveDepth));
        Assert.Equal(new[] { DrawOpKind.Rotate, DrawOpKind.Scale, DrawOpKind.SaveLayer, DrawOpKind.Rotate }, ctx.Ops.Select(o => o.Kind));
        Assert.Equal(1f, ctx.Ops[2].Opacity);
        Assert.Equal((2f, 3f), (ctx.Ops[1].ScaleX, ctx.Ops[1].ScaleY));
    }

    [Fact]
    public void Recording_RotatedText_IsAText()
    {
        var ctx = new RecordingDrawingContext();
        ctx.Translate(5, 0);

        ctx.DrawRotatedText("Revenue", 10, 100, -90, s_red);

        var op = ctx.SingleText("Revenue");
        Assert.Equal(DrawOpKind.RotatedText, op.Kind);
        Assert.Equal(-90f, op.Angle);
        Assert.Equal(new KumikoRect(15, 100 - RecordingDrawingContext.TextHeight, 7 * RecordingDrawingContext.CharWidth, RecordingDrawingContext.TextHeight), op.Rect);
    }
}
