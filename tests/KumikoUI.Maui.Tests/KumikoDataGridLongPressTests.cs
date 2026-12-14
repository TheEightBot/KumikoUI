using System.Reflection;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Hosting;
using Microsoft.Maui.Graphics;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// A finger held on the grid and lifted again, sent through the canvas as a platform sends it: the lift asks for the menu
/// of a held header (#288) and of a held cell (#336), with and without zoom gestures (another path through the host).
/// </summary>
public class KumikoDataGridLongPressTests
{
    private sealed record Row(string Name);

    private static (KumikoDataGrid Grid, SKCanvasView Canvas, List<KumikoContextRequestedEventArgs> Menus) Create(bool zoom)
    {
        var grid = new KumikoDataGrid { RenderMode = KumikoRenderMode.Software, AllowZoomGestures = zoom, AnnounceChanges = false };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = nameof(Row.Name), Width = 200 });
        grid.Columns.Add(new KumikoColumn { Header = "Again", PropertyName = nameof(Row.Name), Width = 200 });
        grid.ItemsSource = Enumerable.Range(0, 50).Select(i => new Row($"Row {i}")).ToList();
        var canvas = grid.GetVisualTreeDescendants().OfType<SKCanvasView>().Single();
        canvas.Layout(new Rect(0, 0, 400, 300));
        using var surface = SKSurface.Create(new SKImageInfo(400, 300));
        ((ISKCanvasView)canvas).OnPaintSurface(new SKPaintSurfaceEventArgs(surface, surface.PeekPixels().Info));
        var menus = new List<KumikoContextRequestedEventArgs>();
        grid.ContextMenuRequested += (_, e) => menus.Add(e);
        return (grid, canvas, menus);
    }

    private static void Touch(SKCanvasView canvas, SKTouchAction action, float x, float y) =>
        ((ISKCanvasView)canvas).OnTouch(new SKTouchEventArgs(1, action, SKMouseButton.Left, SKTouchDeviceType.Touch,
            new SKPoint(x, y), action is SKTouchAction.Pressed or SKTouchAction.Moved));

    // What the tracker's timer does after half a second
    private static void PassThreshold(KumikoDataGrid grid, float x, float y)
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        foreach (var field in grid.Host.GetType().GetFields(flags))
        {
            object? value = field.GetValue(grid.Host);
            if (value is KumikoMultiPointerInput multi)
                value = multi.GetType().GetFields(flags).Select(f => f.GetValue(multi)).OfType<KumikoLongPressTracker>().FirstOrDefault();
            if (value is KumikoLongPressTracker tracker && tracker.NotifyHolding(1, x, y)) return;
        }
        Assert.Fail("no press is waiting for the long press");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldHeader_LiftedInPlace_OpensTheColumnMenu(bool zoom)
    {
        var (grid, canvas, menus) = Create(zoom);
        grid.IsColumnMenuEnabled = true;

        Touch(canvas, SKTouchAction.Pressed, 60, 20);
        PassThreshold(grid, 60, 20);
        Assert.Empty(menus); // the finger may still drag the column
        Touch(canvas, SKTouchAction.Released, 60, 20);

        Assert.Equal((HitRegion.HeaderCell, KumikoContextTrigger.LongPress), (Assert.Single(menus).Region, menus[0].Trigger));
        Assert.NotNull(grid.InputController.ActivePopup);
        Assert.Equal(KumikoSortDirection.None, grid.Columns[0].SortDirection);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldCell_LiftedInPlace_AsksForTheMenu_InTheCellUnits(bool zoom)
    {
        var (grid, canvas, menus) = Create(zoom);
        grid.GridSelectionUnit = KumikoSelectionUnit.Cell;

        Touch(canvas, SKTouchAction.Pressed, 60, 100);
        PassThreshold(grid, 60, 100);
        Assert.Empty(menus); // the finger may still extend the range
        Touch(canvas, SKTouchAction.Released, 60, 100);

        Assert.Equal((HitRegion.Cell, 1), (Assert.Single(menus).Region, menus[0].RowIndex));
    }

    [Fact]
    public void ALongPress_OnARow_AsksOnce_AndTheLiftDoesNotTap()
    {
        var (grid, canvas, menus) = Create(zoom: false);
        int taps = 0;
        grid.CellTapped += (_, _) => taps++;

        Touch(canvas, SKTouchAction.Pressed, 60, 100);
        PassThreshold(grid, 60, 100);
        Assert.Single(menus);
        Touch(canvas, SKTouchAction.Released, 60, 100);

        Assert.Single(menus);
        Assert.Equal(0, taps);
    }
}
