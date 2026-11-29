using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Layout;

/// <summary>The viewport type (#449): clamping, panning, zoom about a point, re-anchoring and the scroll-state bridge.</summary>
public sealed class KumikoViewportTests
{
    private static readonly KumikoSize s_viewport = new(400, 300);
    private static readonly KumikoSize s_content = new(2000, 1000);

    private static KumikoViewport Zoomable(float x = 0, float y = 0, float scale = 1, bool center = false) =>
        new(new KumikoPoint(x, y), scale, s_viewport, s_content, 0.1f, 8f, center);

    private static void Near(float expected, float actual, float tolerance = 0.01f) =>
        Assert.InRange(actual, expected - tolerance, expected + tolerance);

    // ---- clamp ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(-50, 100, 0, 100)]      // past the left edge
    [InlineData(5000, 100, 1600, 100)]  // past the right edge
    [InlineData(100, -50, 100, 0)]      // past the top edge
    [InlineData(100, 5000, 100, 700)]   // past the bottom edge
    [InlineData(-1, -1, 0, 0)]          // top-left corner
    [InlineData(9999, 9999, 1600, 700)] // bottom-right corner
    [InlineData(800, 400, 800, 400)]    // inside: unchanged
    public void Clamp_KeepsTheVisibleRegionInsideTheContent_AtEveryEdge(float x, float y, float expectedX, float expectedY)
    {
        var viewport = Zoomable(x, y);

        Assert.Equal(expectedX, viewport.Offset.X);
        Assert.Equal(expectedY, viewport.Offset.Y);
        Assert.Equal(viewport, viewport.Clamp());
    }

    [Fact]
    public void Clamp_AtAHigherScale_AllowsALargerOffset()
    {
        var viewport = Zoomable(5000, 5000, scale: 2); // visible 200 x 150

        Assert.Equal(new KumikoPoint(1800, 850), viewport.Offset);
        Assert.Equal(new KumikoRect(1800, 850, 200, 150), viewport.VisibleBounds);
        Assert.Equal(viewport.Offset, viewport.MaxOffset);
    }

    [Fact]
    public void Clamp_ContentSmallerThanTheView_SitsAtTheStartOrInTheCenter()
    {
        var atStart = Zoomable(300, 300, scale: 0.1f); // visible 4000 x 3000, larger than the content
        var centered = Zoomable(300, 300, scale: 0.1f, center: true);

        Assert.Equal(new KumikoPoint(0, 0), atStart.Offset);
        Assert.Equal(new KumikoPoint(-1000, -1000), centered.Offset);
        Assert.Equal(new KumikoPoint(0, 0), centered.MaxOffset);
        Near(200, centered.ContentToViewport(new KumikoPoint(1000, 500)).X); // content center at viewport center
        Near(150, centered.ContentToViewport(new KumikoPoint(1000, 500)).Y);
    }

    [Fact]
    public void Clamp_KeepsTheScaleWithinItsLimits()
    {
        Assert.Equal(8f, Zoomable(scale: 100).Scale);
        Assert.Equal(0.1f, Zoomable(scale: 0.001f).Scale);
        Assert.Equal(0.1f, Zoomable(scale: float.NaN).Scale);
        Assert.Equal(8f, Zoomable(scale: float.PositiveInfinity).Scale);
    }

    [Fact]
    public void NegativeOrNonFiniteSizes_CountAsEmpty()
    {
        var viewport = new KumikoViewport(new KumikoPoint(10, 10), 1, new KumikoSize(-5, float.NaN), new KumikoSize(-1, 100), 1, 1, false);

        Assert.Equal(KumikoSize.Empty.Width, viewport.ViewportSize.Width);
        Assert.Equal(0, viewport.ViewportSize.Height);
        Assert.Equal(0, viewport.ContentSize.Width);
        Assert.Equal(new KumikoPoint(0, 10), viewport.Offset);
    }

    [Fact]
    public void DefaultViewport_IsEmptyAtScaleOne()
    {
        KumikoViewport viewport = default;

        Assert.Equal(1f, viewport.Scale);
        Assert.Equal(1f, viewport.MinScale);
        Assert.Equal(1f, viewport.MaxScale);
        Assert.Equal(0f, viewport.VisibleWidth);
        Assert.Equal(new KumikoPoint(0, 0), viewport.PanBy(10, 10).Offset);
        Assert.Equal(1f, viewport.ZoomBy(2, new KumikoPoint(0, 0)).Scale);
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(-1f, 1f)]
    [InlineData(float.NaN, 1f)]
    [InlineData(2f, 1f)]
    [InlineData(1f, float.PositiveInfinity)]
    public void InvalidScaleLimits_Throw(float min, float max)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new KumikoViewport(new KumikoPoint(0, 0), 1, s_viewport, s_content, min, max, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => Zoomable().WithScaleLimits(min, max));
    }

    // ---- pan -----------------------------------------------------------------------------------------------

    [Fact]
    public void PanBy_MovesByViewportPixels_AndClamps()
    {
        var viewport = Zoomable(100, 100, scale: 2);

        Assert.Equal(new KumikoPoint(150, 75), viewport.PanBy(100, -50).Offset); // 100 px is 50 units at scale 2
        Assert.Equal(new KumikoPoint(0, 0), viewport.PanBy(-10_000, -10_000).Offset);
        Assert.Equal(viewport.MaxOffset, viewport.PanBy(10_000, 10_000).Offset);
        Assert.Equal(new KumikoPoint(300, 400), viewport.ScrollTo(new KumikoPoint(300, 400)).Offset);
    }

    // ---- zoom about a point --------------------------------------------------------------------------------

    [Fact]
    public void ZoomAt_KeepsTheContentPointUnderTheAnchor()
    {
        var viewport = Zoomable(500, 300);
        var anchor = new KumikoPoint(120, 80);
        var under = viewport.ViewportToContent(anchor);

        var zoomed = viewport.ZoomAt(3, anchor);

        Assert.Equal(3f, zoomed.Scale);
        Near(anchor.X, zoomed.ContentToViewport(under).X);
        Near(anchor.Y, zoomed.ContentToViewport(under).Y);
    }

    [Fact]
    public void ZoomSequences_KeepTheAnchorWithinHalfAPixel()
    {
        var random = new Random(449);
        for (int trial = 0; trial < 500; trial++)
        {
            var viewport = Zoomable(random.Next(0, 1600), random.Next(0, 700), scale: 1 + (float)random.NextDouble() * 3);
            var anchor = new KumikoPoint((float)random.NextDouble() * 400, (float)random.NextDouble() * 300);
            var under = viewport.ViewportToContent(anchor);
            var zoomed = viewport;
            for (int step = 0; step < 40; step++)
            {
                // Wheel notches in and out that stay within the limits and never need an edge clamp
                // (scale >= 1 keeps the visible region within the content; the offset never leaves the content).
                float factor = random.Next(2) == 0 ? 1.1f : 1 / 1.1f;
                var next = zoomed.ZoomBy(factor, anchor);
                if (next.Scale < 1 || next.Offset.X <= 0 || next.Offset.Y <= 0
                    || next.Offset.X >= next.MaxOffset.X || next.Offset.Y >= next.MaxOffset.Y)
                    continue;
                zoomed = next;
            }

            var drawn = zoomed.ContentToViewport(under);
            Near(anchor.X, drawn.X, 0.5f);
            Near(anchor.Y, drawn.Y, 0.5f);
        }
    }

    [Fact]
    public void ZoomAt_ClampsTheScale_AndTheAnchorStaysWhereNoEdgeInterferes()
    {
        var viewport = Zoomable(800, 400);
        var anchor = new KumikoPoint(200, 150);
        var under = viewport.ViewportToContent(anchor);

        var zoomed = viewport.ZoomAt(1000, anchor);

        Assert.Equal(8f, zoomed.Scale);
        Near(anchor.X, zoomed.ContentToViewport(under).X, 0.5f);
        Near(anchor.Y, zoomed.ContentToViewport(under).Y, 0.5f);
        Assert.Equal(zoomed, zoomed.ZoomBy(2, anchor)); // already at the limit
        Assert.Equal(viewport, viewport.ZoomAt(float.NaN, anchor));
    }

    [Fact]
    public void ZoomingOutAtAnEdge_ClampsTheOffset()
    {
        var viewport = Zoomable(0, 0, scale: 4);

        var zoomed = viewport.ZoomAt(1, new KumikoPoint(400, 300)); // zoom out about the bottom-right corner

        Assert.Equal(1f, zoomed.Scale);
        Assert.Equal(new KumikoPoint(0, 0), zoomed.Offset); // would be negative; the left and top edges hold
    }

    [Fact]
    public void ViewportToContent_AndBack_RoundTrip()
    {
        var viewport = Zoomable(321, 123, scale: 2.5f);
        var point = new KumikoPoint(37, 251);

        var back = viewport.ContentToViewport(viewport.ViewportToContent(point));
        var rect = viewport.ContentToViewport(new KumikoRect(321, 123, 10, 20));

        Near(point.X, back.X);
        Near(point.Y, back.Y);
        Assert.Equal(new KumikoRect(0, 0, 25, 50), rect);
    }

    // ---- re-anchor after a relayout ------------------------------------------------------------------------

    [Fact]
    public void Relayout_WhenContentGrows_KeepsTheRelativePlaceUnderTheAnchor()
    {
        var viewport = Zoomable(800, 400);
        var anchor = new KumikoPoint(200, 150);
        var under = viewport.ViewportToContent(anchor); // (1000, 550): half way across, 55% down

        var relaid = viewport.Relayout(new KumikoSize(4000, 2000), s_viewport, new KumikoPoint(0.5f, 0.5f));

        var drawn = relaid.ContentToViewport(new KumikoPoint(under.X * 2, under.Y * 2));
        Near(anchor.X, drawn.X, 0.5f);
        Near(anchor.Y, drawn.Y, 0.5f);
        Assert.Equal(new KumikoPoint(1800, 950), relaid.Offset);
    }

    [Fact]
    public void Relayout_WhenContentShrinks_KeepsTheRelativePlace_AndClamps()
    {
        var viewport = Zoomable(800, 400);
        var anchor = new KumikoPoint(200, 150);

        var relaid = viewport.Relayout(new KumikoSize(1000, 500), s_viewport, new KumikoPoint(0.5f, 0.5f));
        Near(200, relaid.ContentToViewport(new KumikoPoint(500, 275)).X, 0.5f);
        Near(150, relaid.ContentToViewport(new KumikoPoint(500, 275)).Y, 0.5f);

        var tooSmall = viewport.Relayout(new KumikoSize(300, 200), s_viewport, new KumikoPoint(0.5f, 0.5f));
        Assert.Equal(new KumikoPoint(0, 0), tooSmall.Offset);
    }

    [Fact]
    public void Relayout_AtTheTopLeft_KeepsTheRelativeOffset()
    {
        var relaid = Zoomable(500, 250).Relayout(new KumikoSize(4000, 2000), s_viewport, new KumikoPoint(0, 0));

        Assert.Equal(new KumikoPoint(1000, 500), relaid.Offset);
    }

    [Fact]
    public void Relayout_WhenTheViewportResizes_KeepsTheCenter()
    {
        var viewport = Zoomable(800, 400, scale: 2);
        var center = new KumikoPoint(200, 150);
        var under = viewport.ViewportToContent(center);

        var resized = viewport.Relayout(s_content, new KumikoSize(800, 600), new KumikoPoint(0.5f, 0.5f));

        Assert.Equal(new KumikoSize(800, 600), resized.ViewportSize);
        Near(400, resized.ContentToViewport(under).X, 0.5f);
        Near(300, resized.ContentToViewport(under).Y, 0.5f);
    }

    [Fact]
    public void Relayout_FromEmptyContent_KeepsTheOffset()
    {
        var empty = new KumikoViewport(new KumikoPoint(0, 0), 1, s_viewport, KumikoSize.Empty, 1, 1, false);

        var relaid = empty.Relayout(s_content, s_viewport, new KumikoPoint(0, 0));

        Assert.Equal(new KumikoPoint(0, 0), relaid.Offset);
        Assert.Equal(s_content, relaid.ContentSize);
    }

    [Fact]
    public void Reanchor_PlacesAMovedItemWhereItWasDrawn()
    {
        var viewport = Zoomable(0, 400);
        var itemWasAt = viewport.ContentToViewport(new KumikoPoint(0, 500)); // y 100 in the viewport
        var grown = viewport.WithContentSize(new KumikoSize(2000, 1600));    // 300 units inserted above the item

        var reanchored = grown.Reanchor(new KumikoPoint(0, 800), itemWasAt);

        Assert.Equal(700, reanchored.Offset.Y);
        Near(itemWasAt.Y, reanchored.ContentToViewport(new KumikoPoint(0, 800)).Y, 0.5f);
        Assert.Equal(0, viewport.WithContentSize(new KumikoSize(2000, 200)).Offset.Y); // shrinking clamps
    }

    [Fact]
    public void WithViewportSize_AndWithCentersSmallContent_Clamp()
    {
        var viewport = Zoomable(1600, 700);

        Assert.Equal(new KumikoPoint(1200, 500), viewport.WithViewportSize(new KumikoSize(800, 500)).Offset);
        var small = viewport.WithContentSize(new KumikoSize(100, 100)).WithCentersSmallContent(true);
        Assert.True(small.CentersSmallContent);
        Assert.Equal(new KumikoPoint(-150, -100), small.Offset);
        Assert.Equal(0.5f, viewport.WithScaleLimits(0.25f, 0.5f).Scale);
    }

    // ---- scroll state --------------------------------------------------------------------------------------

    [Fact]
    public void FromScrollState_AndApplyTo_ShareTheGridsClampRange()
    {
        var state = new ScrollState
        {
            ContentWidth = 1000,
            ContentHeight = 5000,
            ViewportWidth = 400,
            ViewportHeight = 600,
            BottomInset = 200,
        };
        state.ScrollTo(100, 250);
        int changes = 0;
        state.ScrollChanged += (_, _) => changes++;

        var viewport = KumikoViewport.FromScrollState(state);
        Assert.Equal(new KumikoPoint(100, 250), viewport.Offset);
        Assert.Equal(1f, viewport.Scale);
        Assert.Equal(state.MaxOffsetY, viewport.MaxOffset.Y);
        Assert.Equal(state.MaxOffsetX, viewport.MaxOffset.X);

        viewport.PanBy(10_000, 10_000).ApplyTo(state);
        Assert.Equal(state.MaxOffsetX, state.OffsetX);
        Assert.Equal(state.MaxOffsetY, state.OffsetY);
        Assert.Equal(1, changes);

        Assert.Throws<ArgumentNullException>(() => KumikoViewport.FromScrollState(null!));
        Assert.Throws<ArgumentNullException>(() => viewport.ApplyTo(null!));
    }

    // ---- per-frame cost ------------------------------------------------------------------------------------

    [Fact]
    public void FrameOperations_DoNotAllocate()
    {
        var viewport = Zoomable(500, 300, scale: 2);
        var anchor = new KumikoPoint(100, 100);
        float sink = 0;
        void Frame()
        {
            for (int i = 0; i < 1000; i++)
            {
                viewport = viewport.PanBy(1, -1).ZoomBy(i % 2 == 0 ? 1.01f : 1 / 1.01f, anchor).Clamp()
                    .Relayout(s_content, s_viewport, new KumikoPoint(0.5f, 0.5f)).Reanchor(new KumikoPoint(600, 400), anchor);
                sink += viewport.ContentToViewport(new KumikoPoint(i, i)).X + viewport.ViewportToContent(anchor).Y
                    + viewport.VisibleBounds.Width + viewport.MaxOffset.X;
            }
        }

        Frame(); // JIT
        long before = GC.GetAllocatedBytesForCurrentThread();
        Frame();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.True(float.IsFinite(sink));
    }

    // ---- equality ------------------------------------------------------------------------------------------

    [Fact]
    public void Equality_IsByValue()
    {
        var a = Zoomable(10, 20, 2);
        var b = Zoomable(10, 20, 2);

        Assert.True(a == b);
        Assert.False(a != b);
        Assert.True(a.Equals((object)b));
        Assert.False(a.Equals("x"));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.True(a != a.PanBy(1, 0));
        Assert.Contains("Scale=2", a.ToString(), StringComparison.Ordinal);
    }
}
