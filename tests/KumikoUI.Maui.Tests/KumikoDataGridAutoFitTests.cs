using System.Collections.ObjectModel;
using KumikoUI.Core.Models;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// The MAUI grid's grid-wide auto-fit (#380): <c>AutoFitColumns</c> and <c>AutoFitColumnsAsync</c> fit the visible
/// columns once the grid has a size, make the widths explicit and leave the grid untouched before that.
/// </summary>
public class KumikoDataGridAutoFitTests
{
    private const string LongName = "A considerably longer name than any other row has";

    private sealed record Row(string Name, string City);

    private static KumikoDataGrid Grid(int rows = 200)
    {
        var items = new ObservableCollection<Row>(Enumerable.Range(0, rows).Select(i => new Row($"R{i}", "Oslo")));
        items[rows - 1] = new Row(LongName, "Oslo");
        var grid = new KumikoDataGrid
        {
            ItemsSource = items,
            RenderMode = KumikoRenderMode.Software,
            AnnounceChanges = false, // the screen reader has no implementation in the test host
        };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = nameof(Row.Name), Width = 60, MaxWidth = 2000, SizeMode = ColumnSizeMode.Star });
        grid.Columns.Add(new KumikoColumn { Header = "City", PropertyName = nameof(Row.City), Width = 60 });
        return grid;
    }

    /// <summary>Paints the grid's software surface as its handler would, which gives it a size.</summary>
    private static void Paint(KumikoDataGrid grid)
    {
        var view = Assert.IsType<SKCanvasView>(((Grid)grid.Content).Children[0]);
        var info = new SKImageInfo(300, 400, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        ((ISKCanvasView)view).OnPaintSurface(new SKPaintSurfaceEventArgs(surface, info));
    }

    [Fact]
    public async Task BeforeTheFirstLayout_NothingIsFitted()
    {
        var grid = Grid();

        Assert.False(grid.AutoFitColumns());
        Assert.False(await grid.AutoFitColumnsAsync());
        Assert.Equal(60f, grid.Columns[0].Width);
        Assert.Equal(ColumnSizeMode.Star, grid.Columns[0].SizeMode);
    }

    [Fact]
    public void Sampled_FitsTheVisibleColumns_AndMakesTheWidthsExplicit()
    {
        var grid = Grid();
        grid.Columns[1].IsVisible = false;
        Paint(grid);

        Assert.True(grid.AutoFitColumns());

        Assert.Equal(ColumnSizeMode.Fixed, grid.Columns[0].SizeMode);
        Assert.True(grid.Columns[0].HasExplicitWidth);
        Assert.True(grid.Columns[0].Width > 60f); // the last row is within the sampled tail
        Assert.Equal(60f, grid.Columns[1].Width);  // hidden columns are left alone
    }

    [Fact]
    public void GivenColumns_AreTheOnlyOnesFitted()
    {
        var grid = Grid();
        Paint(grid);
        float starWidth = grid.Columns[0].Width;

        Assert.True(grid.AutoFitColumns(KumikoAutoFitScope.AllRows, new[] { grid.Columns[1] }));

        Assert.Equal(ColumnSizeMode.Star, grid.Columns[0].SizeMode);
        Assert.Equal(starWidth, grid.Columns[0].Width);
        Assert.True(grid.Columns[1].HasExplicitWidth);
    }

    [Fact]
    public void AllRows_FindsARowOutsideTheSample()
    {
        var grid = Grid(rows: 1000);
        var items = (ObservableCollection<Row>)grid.ItemsSource!;
        items[999] = new Row("R999", "Oslo"); // the long name sits outside the sampled rows
        items[500] = new Row(LongName, "Oslo");
        Paint(grid);

        grid.AutoFitColumns(KumikoAutoFitScope.Sampled);
        float sampled = grid.Columns[0].Width;
        grid.AutoFitColumns(KumikoAutoFitScope.AllRows);

        Assert.True(grid.Columns[0].Width > sampled);
    }

    [Fact]
    public Task Async_AppliesTheSameWidthsAsTheSyncCall() => OnUiThread(async () =>
    {
        var sync = Grid(rows: 3000);
        var async = Grid(rows: 3000);
        Paint(sync);
        Paint(async);

        sync.AutoFitColumns(KumikoAutoFitScope.AllRows);
        bool applied = await async.AutoFitColumnsAsync();

        Assert.True(applied);
        Assert.Equal(sync.Columns[0].Width, async.Columns[0].Width);
        Assert.Equal(sync.Columns[1].Width, async.Columns[1].Width);
    });

    [Fact]
    public Task Async_Canceled_LeavesTheWidthsAsTheyWere() => OnUiThread(async () =>
    {
        var grid = Grid(rows: 3000);
        Paint(grid);
        float before = grid.Columns[0].Width;
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            grid.AutoFitColumnsAsync(cancellationToken: cts.Token));

        Assert.Equal(before, grid.Columns[0].Width);
        Assert.Equal(ColumnSizeMode.Star, grid.Columns[0].SizeMode);
    });

    /// <summary>
    /// Runs <paramref name="body"/> on one thread with a synchronization context that queues onto it, as an app's UI
    /// thread does: the source belongs to that thread, and the awaits in the auto-fit continue on it.
    /// </summary>
    private static Task OnUiThread(Func<Task> body)
    {
        var done = new TaskCompletionSource();
        var thread = new Thread(() =>
        {
            var context = new QueueContext();
            SynchronizationContext.SetSynchronizationContext(context);
            Task task = body();
            task.ContinueWith(t =>
            {
                if (t.IsFaulted) done.SetException(t.Exception!.InnerExceptions);
                else done.SetResult();
                context.Complete();
            }, TaskScheduler.Default);
            context.Run();
        })
        { IsBackground = true };
        thread.Start();
        return done.Task;
    }

    private sealed class QueueContext : SynchronizationContext
    {
        private readonly System.Collections.Concurrent.BlockingCollection<(SendOrPostCallback, object?)> _queue = new();

        public override void Post(SendOrPostCallback d, object? state) => _queue.Add((d, state));

        public void Complete() => _queue.CompleteAdding();

        public void Run()
        {
            foreach (var (callback, state) in _queue.GetConsumingEnumerable()) callback(state);
        }
    }
}
