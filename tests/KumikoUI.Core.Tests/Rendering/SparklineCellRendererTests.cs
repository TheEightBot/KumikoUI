using System.Globalization;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Rendering;

/// <summary>Sparkline columns (#401): scaling, gaps, each kind, the text form and what the column opts out of.</summary>
public class SparklineCellRendererTests
{
    // A 100 x 30 cell at (10, 20): the chart area is inset 3 px top and bottom, so it spans y 23-47 (24 high)
    private static readonly KumikoRect Cell = new(10, 20, 100, 30);
    private static readonly KumikoColor Positive = new(1, 2, 3);
    private static readonly KumikoColor Negative = new(9, 8, 7);

    private static KumikoStyle Style() => new() { SparklineColor = Positive, SparklineNegativeColor = Negative };

    private static RecordingDrawingContext Render(object? value, Action<KumikoColumn>? configure = null, KumikoStyle? style = null)
    {
        var column = new KumikoColumn { ColumnType = KumikoColumnType.Sparkline };
        configure?.Invoke(column);
        var ctx = new RecordingDrawingContext();
        new SparklineCellRenderer { UsesColumnOptions = true }.Render(ctx, Cell, value, "", column, style ?? Style(), isSelected: false);
        return ctx;
    }

    private static KumikoPoint[] OnlyLine(RecordingDrawingContext ctx) => Assert.Single(ctx.Polylines).Points!;

    // ── Line ──

    [Fact]
    public void Line_ScalesTheValuesIntoTheCell()
    {
        var points = OnlyLine(Render(new double[] { 0, 10, 5 }));

        Assert.Equal(new[] { new KumikoPoint(10, 47), new KumikoPoint(60, 23), new KumikoPoint(110, 35) }, points);
    }

    [Fact]
    public void Line_UsesTheStyleColorUnlessTheColumnSetsOne()
    {
        Assert.Equal(Positive, Assert.Single(Render(new double[] { 1, 2 }).Polylines).Color);

        var own = new KumikoColor(50, 60, 70);
        Assert.Equal(own, Assert.Single(Render(new double[] { 1, 2 }, c => c.SparklineColor = own).Polylines).Color);
    }

    [Fact]
    public void Line_SplitsAtANaN_AndDrawsALoneValueAsADot()
    {
        var ctx = Render(new[] { 1.0, 2.0, double.NaN, 3.0, double.NaN, 4.0, 5.0 });

        var lines = ctx.Polylines.ToList();
        Assert.Equal(2, lines.Count);
        Assert.Equal(2, lines[0].Points!.Length);
        Assert.Equal(2, lines[1].Points!.Length);
        Assert.Single(ctx.Fills); // the value between two gaps
    }

    [Fact]
    public void Line_OfAFlatSeries_RunsThroughTheMiddle()
    {
        var points = OnlyLine(Render(new double[] { 4, 4, 4 }));

        Assert.All(points, p => Assert.Equal(35f, p.Y));
        Assert.Equal(10f, points[0].X);
        Assert.Equal(110f, points[2].X);
    }

    [Fact]
    public void Line_OfASingleValue_IsADotInTheMiddle()
    {
        var ctx = Render(new double[] { 7 });

        Assert.Empty(ctx.Polylines);
        var dot = Assert.Single(ctx.Fills);
        Assert.Equal(60f, dot.Rect.X + dot.Rect.Width / 2, 2);
    }

    [Theory]
    [MemberData(nameof(NothingToDraw))]
    public void NoSeries_DrawsNothing(object? value)
    {
        var ctx = Render(value);

        Assert.Empty(ctx.Ops);
    }

    public static IEnumerable<object?[]> NothingToDraw() => new[]
    {
        new object?[] { null },
        new object?[] { new double[0] },
        new object?[] { new[] { double.NaN, double.NaN } },
        new object?[] { "1,2,3" },
        new object?[] { 42 },
        new object?[] { new List<double>() },
    };

    [Fact]
    public void AnExplicitMinimumAndMaximum_SetOneScaleForEveryRow()
    {
        var low = OnlyLine(Render(new double[] { 0, 5 }, c => { c.SparklineMinimum = 0; c.SparklineMaximum = 10; }));
        var high = OnlyLine(Render(new double[] { 5, 10 }, c => { c.SparklineMinimum = 0; c.SparklineMaximum = 10; }));

        Assert.Equal(35f, low[1].Y); // 5 of 0..10 is the middle
        Assert.Equal(35f, high[0].Y); // the same value on the same scale
        Assert.Equal(23f, high[1].Y);
    }

    [Fact]
    public void ValuesBeyondAnExplicitScale_AreClampedToTheCell()
    {
        var points = OnlyLine(Render(new double[] { -50, 500 }, c => { c.SparklineMinimum = 0; c.SparklineMaximum = 10; }));

        Assert.Equal(47f, points[0].Y);
        Assert.Equal(23f, points[1].Y);
    }

    [Fact]
    public void Markers_MarkTheFirstLastHighAndLowPoints_TheLowestInTheNegativeColor()
    {
        var ctx = Render(new double[] { 3, 9, 1, 5 }, c => c.SparklineShowMarkers = true);

        var markers = ctx.Fills.ToList();
        Assert.Equal(4, markers.Count);
        Assert.Equal(new[] { Positive, Positive, Positive, Negative }, markers.Select(m => m.Color));
        // first (x 10), last (x 110), high (x 43.3) and low (x 76.7)
        Assert.Equal(new[] { 10f, 110f, 43.33f, 76.67f }, markers.Select(m => m.Rect.X + m.Rect.Width / 2), new FloatComparer());
    }

    [Fact]
    public void NoMarkers_ByDefault() => Assert.Empty(Render(new double[] { 3, 9, 1 }).Fills);

    private sealed class FloatComparer : IEqualityComparer<float>
    {
        public bool Equals(float a, float b) => Math.Abs(a - b) < 0.1f;
        public int GetHashCode(float value) => 0;
    }

    // ── Column ──

    [Fact]
    public void Column_DrawsABarPerValue_FromTheZeroBaseline()
    {
        var ctx = Render(new double[] { 2, -1, 3 }, c => c.SparklineKind = KumikoSparklineKind.Column);

        // The scale is -1..3 (24 px): zero is at y 41, 2 at 29, -1 at 47, 3 at 23
        var bars = ctx.Fills.ToList();
        Assert.Equal(3, bars.Count);
        Assert.Equal(29f, bars[0].Rect.Y, 2);
        Assert.Equal(12f, bars[0].Rect.Height, 2);
        Assert.Equal(41f, bars[1].Rect.Y, 2);
        Assert.Equal(6f, bars[1].Rect.Height, 2);
        Assert.Equal(23f, bars[2].Rect.Y, 2);
        Assert.Equal(18f, bars[2].Rect.Height, 2);
        Assert.Equal(new[] { Positive, Negative, Positive }, bars.Select(b => b.Color));
        Assert.True(bars[0].Rect.Right < bars[1].Rect.X); // a gap between bars
    }

    [Fact]
    public void Column_OfPositiveValues_StartsAtZeroNotAtTheLowestValue()
    {
        var bars = Render(new double[] { 5, 10 }, c => c.SparklineKind = KumikoSparklineKind.Column).Fills.ToList();

        Assert.Equal(47f, bars[0].Rect.Bottom, 2);
        Assert.Equal(12f, bars[0].Rect.Height, 2); // half of the 10 that fills the cell
        Assert.Equal(24f, bars[1].Rect.Height, 2);
    }

    [Fact]
    public void Column_SkipsZeroAndGaps()
    {
        var ctx = Render(new[] { 0.0, double.NaN, 4.0 }, c => c.SparklineKind = KumikoSparklineKind.Column);

        Assert.Single(ctx.Fills);
    }

    // ── WinLoss ──

    [Fact]
    public void WinLoss_DrawsBarsOfOneHeight_UpForWinsDownForLosses_NoneForZero()
    {
        var ctx = Render(new[] { 5.0, -0.1, 0.0, 300.0, double.NaN }, c => c.SparklineKind = KumikoSparklineKind.WinLoss);

        var bars = ctx.Fills.ToList();
        Assert.Equal(3, bars.Count);
        Assert.Equal(new[] { Positive, Negative, Positive }, bars.Select(b => b.Color));
        Assert.All(bars, b => Assert.Equal(bars[0].Rect.Height, b.Rect.Height, 2));
        Assert.True(bars[0].Rect.Bottom < 35f); // above the middle (y 35)
        Assert.True(bars[1].Rect.Y > 35f);      // below it
    }

    // ── Renderer options and value types ──

    [Fact]
    public void ARendererOfItsOwn_TakesItsOptionsFromItself()
    {
        var renderer = new SparklineCellRenderer { Kind = KumikoSparklineKind.WinLoss, Color = Negative };
        var ctx = new RecordingDrawingContext();

        renderer.Render(ctx, Cell, new double[] { 1, 2 }, "", new KumikoColumn { SparklineKind = KumikoSparklineKind.Line }, Style(), false);

        Assert.Equal(2, ctx.Fills.Count());
        Assert.All(ctx.Fills, f => Assert.Equal(Negative, f.Color));
    }

    [Fact]
    public void EveryKindOfSeries_IsRead()
    {
        object[] series =
        {
            new double[] { 1, 2, 3 }, new float[] { 1, 2, 3 }, new[] { 1, 2, 3 }, new long[] { 1, 2, 3 }, new decimal[] { 1, 2, 3 },
            new List<double> { 1, 2, 3 }, new List<int> { 1, 2, 3 }, new object[] { 1, 2.0, 3m },
            new System.Collections.ArrayList { 1, 2, 3 }, Enumerable.Range(1, 3).Select(i => (double)i),
        };

        foreach (var value in series)
            Assert.Equal(3, OnlyLine(Render(value)).Length);
    }

    [Fact]
    public void AVeryLongSeries_IsThinnedToWhatTheCellCanShow()
    {
        var points = OnlyLine(Render(Enumerable.Range(0, 100_000).Select(i => (double)(i % 100)).ToArray()));

        Assert.InRange(points.Length, 2, 200);
    }

    [Fact]
    public void ATinyCell_DrawsNothing()
    {
        var ctx = new RecordingDrawingContext();

        new SparklineCellRenderer().Render(ctx, new KumikoRect(0, 0, 1, 1), new double[] { 1, 2 }, "", new KumikoColumn(), Style(), false);

        Assert.Empty(ctx.Ops);
    }

    // ── In a grid ──

    private sealed class Row
    {
        public string Name { get; set; } = "";
        public double[] Series { get; set; } = Array.Empty<double>();
    }

    private static KumikoSource Source(CultureInfo? culture = null, KumikoStrings? strings = null)
    {
        var source = new KumikoSource();
        if (culture != null) source.Culture = culture;
        if (strings != null) source.Strings = strings;
        source.SetColumns(new[]
        {
            new KumikoColumn { PropertyName = "Name", Width = 100 },
            new KumikoColumn { PropertyName = "Series", ColumnType = KumikoColumnType.Sparkline, Width = 120 },
        });
        source.SetItems(new[]
        {
            new Row { Name = "a", Series = new[] { 1.5, 9, 4, 1.5, 9.25 } },
            new Row { Name = "b", Series = new[] { double.NaN } },
            new Row { Name = "c" },
        });
        return source;
    }

    [Fact]
    public void TheTextForm_DescribesTheSeries_ForCopyingAndAnnouncing()
    {
        var source = Source(CultureInfo.InvariantCulture);
        var column = source.Columns[1];

        Assert.Equal("5 values, first 1.5, last 9.25, low 1.5, high 9.25", source.GetCellDisplayText(0, column));
        Assert.Equal("", source.GetCellDisplayText(1, column)); // nothing but gaps
        Assert.Equal("", source.GetCellDisplayText(2, column)); // no values
    }

    [Fact]
    public void TheTextForm_FollowsTheCultureTheFormatAndTheStrings()
    {
        var german = Source(new CultureInfo("de-DE"));
        Assert.Equal("5 values, first 1,5, last 9,25, low 1,5, high 9,25", german.GetCellDisplayText(0, german.Columns[1]));

        var formatted = Source(CultureInfo.InvariantCulture);
        formatted.Columns[1].Format = "F1";
        Assert.Equal("5 values, first 1.5, last 9.2, low 1.5, high 9.2", formatted.GetCellDisplayText(0, formatted.Columns[1]));

        var translated = Source(CultureInfo.InvariantCulture, KumikoStrings.Default with { SparklineDescription = "{0}/{1}/{2}/{3}/{4}" });
        Assert.Equal("5/1.5/9.25/1.5/9.25", translated.GetCellDisplayText(0, translated.Columns[1]));
    }

    [Fact]
    public void EveryShippedTranslation_TranslatesTheDescription()
    {
        foreach (var culture in new[] { "de", "es", "fr", "it", "ja", "ko", "pt-BR", "zh-Hans" })
        {
            var strings = KumikoStrings.ForCulture(new CultureInfo(culture));
            Assert.NotEqual(KumikoStrings.Default.SparklineDescription, strings.SparklineDescription);
            Assert.Contains("{4}", strings.SparklineDescription);
        }
    }

    [Fact]
    public void ASparklineColumn_DoesNotSortFilterSearchOrTotal()
    {
        var column = Source().Columns[1];

        Assert.False(column.AllowSorting);
        Assert.False(column.AllowFiltering);
        Assert.False(column.IsSearchable);
        Assert.Equal(KumikoSummaryTypes.None, column.EffectiveAllowedSummaries);
    }

    [Fact]
    public void ACustomComparer_BringsSortingBack()
    {
        var column = Source().Columns[1];
        column.CustomComparer = Comparer<object>.Create((a, b) => ((double[])a).Length.CompareTo(((double[])b).Length));

        Assert.True(column.AllowSorting);
    }

    [Fact]
    public void AutoWidth_AsksForAChartsWidth()
    {
        var source = Source();
        var style = new KumikoStyle();

        float width = new KumikoLayoutEngine().CalculateAutoFitWidth(source.Columns[1], source, new RecordingDrawingContext(), style, 0, 2);

        Assert.True(width >= 100 + style.CellPadding * 2, $"{width}");
    }

    [Fact]
    public void ASparklineColumn_HasNoEditor()
    {
        var editor = KumikoUI.Core.Editing.CellEditorFactory.CreateEditor(
            new KumikoColumn { ColumnType = KumikoColumnType.Sparkline }, new double[] { 1 }, Cell);

        Assert.Null(editor);
    }
}
