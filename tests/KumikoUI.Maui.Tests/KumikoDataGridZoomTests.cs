using KumikoUI.Core.Models;
using Microsoft.Maui.Graphics;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// Content zoom of the MAUI <see cref="KumikoDataGrid"/> (#412): the bindable properties, and pinches and Ctrl with
/// the wheel sent through the canvas as a platform sends them.
/// </summary>
public class KumikoDataGridZoomTests
{
    public sealed class Row
    {
        public string Name { get; set; } = "";
    }

    public sealed class ViewModel : BindableObject
    {
        public static readonly BindableProperty ZoomProperty = BindableProperty.Create(nameof(Zoom), typeof(double), typeof(ViewModel), 1.5);
        public double Zoom { get => (double)GetValue(ZoomProperty); set => SetValue(ZoomProperty, value); }
    }

    private static (KumikoDataGrid Grid, SKCanvasView Canvas) Create(bool gestures)
    {
        var grid = new KumikoDataGrid { RenderMode = KumikoRenderMode.Software, AllowZoomGestures = gestures };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = nameof(Row.Name), Width = 600 });
        grid.ItemsSource = Enumerable.Range(0, 200).Select(i => new Row { Name = $"Row {i}" }).ToList();
        var canvas = grid.GetVisualTreeDescendants().OfType<SKCanvasView>().Single();
        canvas.Layout(new Rect(0, 0, 300, 200));
        Paint(canvas); // 2 device pixels per unit
        return (grid, canvas);
    }

    private static void Paint(SKCanvasView canvas)
    {
        var info = new SKImageInfo(600, 400);
        using var surface = SKSurface.Create(info);
        ((ISKCanvasView)canvas).OnPaintSurface(new SKPaintSurfaceEventArgs(surface, info));
    }

    private static void Touch(SKCanvasView canvas, long id, SKTouchAction action, float x, float y) =>
        ((ISKCanvasView)canvas).OnTouch(new SKTouchEventArgs(id, action, SKMouseButton.Left, SKTouchDeviceType.Touch,
            new SKPoint(x, y), action is SKTouchAction.Pressed or SKTouchAction.Moved));

    [Fact]
    public void Defaults_AreNoZoom_AndGesturesOff()
    {
        var grid = new KumikoDataGrid();

        Assert.Equal((1d, 0.5, 3d, false), (grid.ZoomFactor, grid.MinZoom, grid.MaxZoom, grid.AllowZoomGestures));
    }

    [Fact]
    public void ZoomFactor_ReadsTheLimitedValue_AndRaisesZoomChanged()
    {
        var grid = new KumikoDataGrid();
        var seen = new List<double>();
        grid.ZoomChanged += (_, _) => seen.Add(grid.ZoomFactor);

        grid.ZoomFactor = 2;
        grid.ZoomFactor = 10;
        grid.ZoomFactor = double.PositiveInfinity; // already at the limit
        grid.MaxZoom = 2.5;

        Assert.Equal(2.5, grid.ZoomFactor);
        Assert.Equal(new[] { 2d, 3d, 2.5 }, seen);
    }

    [Fact]
    public void ZoomFactor_SetBeforeAWiderLimit_AsXamlMayOrderThem_IsKept()
    {
        var grid = new KumikoDataGrid { ZoomFactor = 5, MaxZoom = 6 };

        Assert.Equal(5, grid.ZoomFactor);
        grid.ZoomFactor = double.NaN;
        Assert.Equal(1, grid.ZoomFactor);
    }

    [Fact]
    public void ZoomFactor_BindsTwoWay()
    {
        var model = new ViewModel();
        var (grid, canvas) = Create(gestures: true);
        grid.SetBinding(KumikoDataGrid.ZoomFactorProperty, new Binding(nameof(ViewModel.Zoom), source: model));
        Assert.Equal(1.5, grid.ZoomFactor);

        model.Zoom = 1;
        Touch(canvas, 1, SKTouchAction.Pressed, 200, 200);
        Touch(canvas, 2, SKTouchAction.Pressed, 400, 200);
        Touch(canvas, 2, SKTouchAction.Moved, 600, 200);

        Assert.Equal(2, model.Zoom, 3);
        model.Zoom = 1.25;
        Assert.Equal(1.25, grid.ZoomFactor);
    }

    [Fact]
    public void APinch_ZoomsOnlyWhenAllowed()
    {
        foreach (bool allowed in new[] { false, true })
        {
            var (grid, canvas) = Create(allowed);
            int taps = 0, changes = 0;
            grid.RowTapped += (_, _) => taps++;
            grid.ZoomChanged += (_, _) => changes++;

            Touch(canvas, 1, SKTouchAction.Pressed, 200, 200);
            Touch(canvas, 2, SKTouchAction.Pressed, 400, 200);
            Touch(canvas, 2, SKTouchAction.Moved, 500, 200);
            Paint(canvas);
            Touch(canvas, 2, SKTouchAction.Released, 500, 200);
            Touch(canvas, 1, SKTouchAction.Released, 200, 200);

            Assert.Equal(allowed ? 1.5 : 1, grid.ZoomFactor, 3);
            Assert.Equal(allowed ? 1 : 0, changes);
            Assert.Equal(allowed ? 0 : 1, taps); // without zoom the first finger is an ordinary tap
        }
    }

    [Fact]
    public void ATap_HitsTheRowDrawnUnderIt_AtAZoom()
    {
        var (grid, canvas) = Create(gestures: false);
        grid.ZoomFactor = 2;
        Paint(canvas);
        KumikoUI.Core.Input.KumikoCellTappedEventArgs? tapped = null;
        grid.CellTapped += (_, e) => tapped = e;
        float y = (grid.GridStyle.HeaderHeight + 1.5f * grid.GridStyle.RowHeight) * 2; // control units

        Touch(canvas, 1, SKTouchAction.Pressed, 100, y * 2);
        Touch(canvas, 1, SKTouchAction.Released, 100, y * 2);

        Assert.Equal(1, tapped!.RowIndex);
        Assert.Equal((50f, y), (tapped.X, tapped.Y));
    }
}
