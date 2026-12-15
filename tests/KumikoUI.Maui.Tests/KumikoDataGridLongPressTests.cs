using System.Collections.ObjectModel;
using System.Reflection;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using Microsoft.Maui.Graphics;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// A finger held on the grid and lifted again, sent through the canvas as a platform sends it: the lift asks for the menu
/// of a held header (#288), and a long press on a row asks once and does not tap.
/// </summary>
public class KumikoDataGridLongPressTests
{
    private sealed record Row(string Name);

    private const int Width = 400, Height = 300;

    private static (KumikoDataGrid Grid, SKCanvasView Canvas, List<KumikoContextRequestedEventArgs> Menus) Create()
    {
        var grid = new KumikoDataGrid
        {
            RenderMode = KumikoRenderMode.Software,
            AnnounceChanges = false, // the screen reader has no implementation in the test host
            ItemsSource = new ObservableCollection<Row>(Enumerable.Range(0, 50).Select(i => new Row($"Row {i}"))),
        };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = nameof(Row.Name), Width = 200 });
        grid.Columns.Add(new KumikoColumn { Header = "Again", PropertyName = nameof(Row.Name), Width = 200 });
        var canvas = Assert.IsType<SKCanvasView>(((Grid)grid.Content).Children[0]);
        // What connecting the grid's handler does: subscribe to the canvas's paint and touch
        typeof(KumikoDataGrid).GetMethod("ConnectSurface", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(grid, null);
        canvas.Layout(new Rect(0, 0, Width, Height));
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
        ((ISKCanvasView)canvas).OnPaintSurface(new SKPaintSurfaceEventArgs(surface, new SKImageInfo(Width, Height)));
        var menus = new List<KumikoContextRequestedEventArgs>();
        grid.ContextMenuRequested += (_, e) => menus.Add(e);
        return (grid, canvas, menus);
    }

    private static void Touch(SKCanvasView canvas, SKTouchAction action, float x, float y) =>
        ((ISKCanvasView)canvas).OnTouch(new SKTouchEventArgs(1, action, SKMouseButton.Left, SKTouchDeviceType.Touch,
            new SKPoint(x, y), action is SKTouchAction.Pressed or SKTouchAction.Moved));

    // What the long-press timer does after half a second
    private static void PassThreshold(KumikoDataGrid grid)
    {
        var field = typeof(KumikoDataGrid).GetField("_longPressTimer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var timer = Assert.IsType<TestDispatcher.ManualTimer>(field.GetValue(grid));
        timer.Fire();
    }

    [Fact]
    public void AHeldHeader_LiftedInPlace_AsksForTheColumnMenu()
    {
        var (grid, canvas, menus) = Create();

        Touch(canvas, SKTouchAction.Pressed, 60, 20);
        PassThreshold(grid);
        Assert.Empty(menus); // the finger may still drag the column
        Touch(canvas, SKTouchAction.Released, 60, 20);

        var menu = Assert.Single(menus);
        Assert.Equal((HitRegion.HeaderCell, KumikoContextTrigger.LongPress), (menu.Region, menu.Trigger));
        Assert.Equal(KumikoSortDirection.None, grid.Columns[0].SortDirection);
    }

    [Fact]
    public void AHeldHeader_Dragged_ReordersAndAsksForNoMenu()
    {
        var (grid, canvas, menus) = Create();

        Touch(canvas, SKTouchAction.Pressed, 60, 20);
        PassThreshold(grid);
        Touch(canvas, SKTouchAction.Moved, 120, 20);
        Touch(canvas, SKTouchAction.Moved, 320, 20);
        Touch(canvas, SKTouchAction.Released, 320, 20);

        Assert.Empty(menus);
        Assert.Equal("Again", grid.Columns[0].Header);
    }

    [Fact]
    public void ALongPress_OnARow_AsksOnce_AndTheLiftDoesNotTap()
    {
        var (grid, canvas, menus) = Create();
        int taps = 0;
        grid.CellTapped += (_, _) => taps++;

        Touch(canvas, SKTouchAction.Pressed, 60, 100);
        PassThreshold(grid);
        Assert.Single(menus);
        Touch(canvas, SKTouchAction.Released, 60, 100);

        Assert.Single(menus);
        Assert.Equal(0, taps);
    }
}
