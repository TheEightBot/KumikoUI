using KumikoUI.Core.Data;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Virtualization;

/// <summary>Skeleton rows (#390): the first load fills every pane, unloaded rows look the same, and the pulse stops when it should.</summary>
public class SkeletonRowTests
{
    private static readonly KumikoColor Bar = new(10, 20, 30), Highlight = new(90, 100, 110);

    private static KumikoGridEngine Create(bool loading = true)
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var source = new KumikoSource();
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Id", PropertyName = nameof(VirtualRow.Id), Width = 100, FreezeMode = ColumnFreezeMode.Left },
            new KumikoColumn { Header = "Name", PropertyName = nameof(VirtualRow.Name), Width = 120, TextAlignment = KumikoTextAlignment.Right },
            new KumikoColumn { Header = "Again", PropertyName = nameof(VirtualRow.Name), Width = 100, FreezeMode = ColumnFreezeMode.Right },
        });
        source.ShowSkeletonRows = true;
        source.IsLoading = loading;
        var engine = new KumikoGridEngine(source);
        engine.Style.SkeletonColor = Bar;
        engine.Style.SkeletonHighlightColor = Highlight;
        engine.Renderer.BusyClock = () => 0;
        engine.InputController.AnimationsEnabled = true; // the hosts turn it on
        return engine;
    }

    private static RecordingDrawingContext Paint(KumikoGridEngine engine)
    {
        var ctx = new RecordingDrawingContext();
        engine.Render(ctx, 400, 300);
        return ctx;
    }

    private static List<KumikoRect> Bars(RecordingDrawingContext ctx, KumikoColor? color = null) =>
        ctx.Ops.Where(o => o.Color == (color ?? Bar)).Select(o => o.Rect).ToList();

    [Fact]
    public void ItIsOffByDefault()
    {
        var source = new KumikoSource();
        Assert.False(source.ShowSkeletonRows);
        Assert.False(source.IsLoading);
        Assert.Equal(4f, new KumikoStyle().SkeletonCornerRadius);

        var engine = Create();
        engine.Source.ShowSkeletonRows = false;
        Assert.Empty(Bars(Paint(engine)));
    }

    [Fact]
    public void TheFirstLoad_FillsEveryPane_AndGivesWayToTheRows()
    {
        var engine = Create();
        var style = engine.Style;
        var bars = Bars(Paint(engine));

        int rows = (int)Math.Ceiling((300 - style.HeaderHeight) / style.RowHeight);
        Assert.Equal(3 * rows, bars.Count);
        Assert.Equal(rows, bars.Count(b => b.X >= 0 && b.X + b.Width <= 100));
        Assert.Equal(rows, bars.Count(b => b.X >= 100 && b.X + b.Width <= 220));
        Assert.Equal(rows, bars.Count(b => b.X >= 300 && b.X + b.Width <= 400));
        Assert.All(bars, b => Assert.True(b.Y >= style.HeaderHeight));

        engine.Source.SetItems(new[] { new VirtualRow(1, "One") }); // IsLoading still set
        Assert.Empty(Bars(Paint(engine)));
    }

    [Fact]
    public void TheBars_AreStable_BetweenFortyAndNinetyPercent_AndAligned()
    {
        var engine = Create();
        float padding = engine.Style.CellPadding;
        var bars = Bars(Paint(engine));
        Assert.Equal(bars, Bars(Paint(engine)));
        Assert.True(bars.Select(b => b.Width).Distinct().Count() > 3);

        foreach (var bar in bars.Where(b => b.X >= 100 && b.X < 220))
        {
            Assert.Equal(220 - padding, bar.X + bar.Width, 2f);
            Assert.InRange(bar.Width, (120 - 2 * padding) * 0.399f, (120 - 2 * padding) * 0.901f);
        }
        Assert.All(bars.Where(b => b.X < 100), b => Assert.Equal(padding, b.X, 2f));
    }

    [Fact]
    public void ThePulse_GoesThereAndBack_OnlyWhileSkeletonsShow()
    {
        var engine = Create();
        Assert.NotEmpty(Bars(Paint(engine)));
        Assert.True(engine.Renderer.IsSkeletonAnimating);
        Assert.Equal(100, engine.Renderer.IndicatorFrameIntervalMs);

        engine.Renderer.BusyClock = () => 800;
        Assert.NotEmpty(Bars(Paint(engine), Highlight));
        engine.Renderer.BusyClock = () => 1600;
        Assert.NotEmpty(Bars(Paint(engine)));

        engine.Renderer.IsBusy = true;
        Paint(engine);
        Assert.Equal(KumikoRenderer.BusyFrameIntervalMs, engine.Renderer.IndicatorFrameIntervalMs);
        engine.Renderer.IsBusy = false;

        engine.Source.IsLoading = false;
        Paint(engine);
        Assert.False(engine.Renderer.IsSkeletonAnimating);
        Assert.Equal(0, engine.Renderer.IndicatorFrameIntervalMs);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutAnimations_TheBarsStandStill(bool byStyle)
    {
        var engine = Create();
        if (byStyle) engine.Style.EnableAnimations = false;
        else engine.InputController.AnimationsEnabled = false; // reduced motion
        engine.Renderer.BusyClock = () => 800;

        Assert.NotEmpty(Bars(Paint(engine)));
        Assert.False(engine.Renderer.IsSkeletonAnimating);
    }

    [Fact]
    public void TheEmptyView_WaitsWhileLoading_WithAndWithoutSkeletons()
    {
        var engine = Create();
        string text = engine.Source.Strings.EmptyViewNoItems;
        Assert.Empty(Paint(engine).TextsEqual(text));
        engine.Source.ShowSkeletonRows = false;
        Assert.Empty(Paint(engine).TextsEqual(text));
        engine.Source.IsLoading = false;
        Assert.Single(Paint(engine).TextsEqual(text));
    }

    [Fact]
    public void ARemoteSource_ShowsThem_UntilItsFirstAnswer()
    {
        var engine = Create(loading: false);
        var answer = new TaskCompletionSource<KumikoRemoteResult>();
        engine.Source.RemoteSource = new KumikoRemoteSource(KumikoRemoteCapabilities.None, (_, _) => answer.Task);
        Assert.NotEmpty(Bars(Paint(engine)));

        answer.SetResult(new KumikoRemoteResult { Items = new object[] { new VirtualRow(1, "One") } });
        Assert.Empty(Bars(Paint(engine)));
        Assert.Equal(1, engine.Source.RowCount);
    }

    [Fact]
    public void AVirtualSource_ShowsThem_WhileTheCountAndTheRowsAreLoaded()
    {
        var engine = Create(loading: false);
        var table = new FakeVirtualSource(1000) { Immediate = false };
        engine.Source.VirtualSource = table;
        Assert.NotEmpty(Bars(Paint(engine)));

        table.Counts[0].Completion.SetResult(1000);
        Assert.NotEmpty(Bars(Paint(engine)));
        Assert.True(engine.Renderer.IsSkeletonAnimating);
        Paint(engine);
        foreach (var range in table.Ranges.ToArray()) range.Return();
        Assert.Empty(Bars(Paint(engine)));
        Assert.False(engine.Renderer.IsSkeletonAnimating);
    }

    [Fact]
    public void ATapOnASkeleton_HitsTheEmptyArea()
    {
        var engine = Create();
        Paint(engine);
        bool tapped = false;
        engine.InputController.RowTapped += (_, _) => tapped = true;
        foreach (var action in new[] { InputAction.Pressed, InputAction.Released })
            engine.HandlePointer(new KumikoPointerEventArgs { X = 150, Y = 120, Action = action, Button = PointerButton.Primary });
        Assert.False(tapped);
        Assert.False(engine.Selection.CurrentCell.IsValid);
    }

    [Fact]
    public void Loading_IsAnnouncedOnceEachTimeTheyAppear()
    {
        var source = Create().Source;
        var announcer = new SkeletonAnnouncer();
        Assert.Equal("Loading", announcer.Observe(source, isBusy: false));
        Assert.Null(announcer.Observe(source, isBusy: false));
        source.IsLoading = false;
        Assert.Null(announcer.Observe(source, isBusy: false));
        source.IsLoading = true;
        Assert.Null(announcer.Observe(source, isBusy: true)); // the busy grid said so
        Assert.Null(announcer.Observe(source, isBusy: false));
    }
}
