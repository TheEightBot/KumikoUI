using KumikoUI.Core;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp;
using SkiaSharp;

namespace KumikoUI.SkiaSharp.Tests;

/// <summary>
/// The grid's content zoom (#412) on a real canvas: it draws what a smaller grid on a denser display draws, text
/// included, and allocates nothing per frame.
/// </summary>
[Collection(SkiaRegistrarCollection.Name)]
public class GridZoomRenderingTests : IDisposable
{
    private const int Width = 400, Height = 240;

    public sealed class Person
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
    }

    public GridZoomRenderingTests() => TestFonts.Reset(withCjkFallback: true);

    public void Dispose() => SkiaFontRegistrar.Clear();

    private static KumikoGridEngine CreateEngine(float zoom)
    {
        var source = new KumikoSource();
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Name", PropertyName = nameof(Person.Name), Width = 90, FreezeMode = ColumnFreezeMode.Left },
            new KumikoColumn { Header = "Age", PropertyName = nameof(Person.Age), Width = 60, ColumnType = KumikoColumnType.Numeric },
        });
        source.SetItems(Enumerable.Range(0, 40).Select(i => new Person { Name = $"A long name {i}", Age = i }).ToList());
        var engine = new KumikoGridEngine(source)
        {
            Style = new KumikoStyle
            {
                HeaderFont = new KumikoFont(TestFonts.Latin, 14, bold: true),
                CellFont = new KumikoFont(TestFonts.Latin, 13),
            },
        };
        engine.InputController.ZoomFactor = zoom;
        return engine;
    }

    /// <summary>A frame of a grid of the given logical size at the given density.</summary>
    private static SKColor[] Render(float zoom, float density)
    {
        var engine = CreateEngine(zoom);
        using var bitmap = new SKBitmap(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        using var cache = new SkiaResourceCache();
        canvas.Clear(SKColors.White);
        canvas.Scale(density);
        using (var ctx = new SkiaDrawingContext(canvas, cache))
            engine.Render(ctx, Width / density, Height / density);
        return bitmap.Pixels;
    }

    [Theory]
    [InlineData(2f)]
    [InlineData(0.5f)]
    public void ZoomingByAFactor_DrawsWhatADisplayOfThatDensityDraws(float zoom) =>
        Assert.Equal(Render(zoom: 1f, density: zoom), Render(zoom, density: 1f));

    [Fact]
    public void AZoomedFrame_AllocatesNothing()
    {
        var engine = CreateEngine(1.5f);
        using var bitmap = new SKBitmap(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        using var cache = new SkiaResourceCache();
        void Frame()
        {
            using var ctx = cache.CreateContext(canvas);
            engine.Render(ctx, Width, Height);
        }

        for (int i = 0; i < 20; i++) Frame();
        long least = long.MaxValue;
        for (int run = 0; run < 5 && least > 0; run++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++) Frame();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        Assert.Equal(0, least);
    }
}
