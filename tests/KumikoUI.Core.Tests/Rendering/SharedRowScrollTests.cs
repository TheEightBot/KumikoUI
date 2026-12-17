using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Rendering;

/// <summary>
/// A grid's rows and a second pane composed on one surface, sharing vertical scrolling and row virtualization through
/// <see cref="KumikoRenderer.RowViewport"/> and one <see cref="ScrollState"/> (#446): the shape of a Gantt chart's
/// grid and timeline.
/// </summary>
public class SharedRowScrollTests
{
    public sealed class Task
    {
        public string Name { get; set; } = "";
        public int Start { get; set; }
        public int Length { get; set; }
    }

    private const float GridWidth = 240, BarsWidth = 260, Height = 300;
    private static readonly KumikoColor BarColor = new(10, 120, 200);

    /// <summary>The sibling pane: one bar per visible row, at the grid's row positions, clipped to its rows area.</summary>
    private sealed class BarPane
    {
        private readonly KumikoPaint _bar = new() { Color = BarColor };
        public int Drawn { get; private set; }

        public void Draw(IDrawingContext ctx, KumikoRowViewport rows, IReadOnlyList<Task> tasks, float left, float width)
        {
            Drawn = 0;
            using (KumikoPaneClip.Begin(ctx, new KumikoRect(left, rows.RowsTop, width, rows.RowsBottom - rows.RowsTop)))
            {
                for (int row = 0; row < rows.FrozenRowCount; row++) DrawBar(ctx, rows, tasks, row, left);
                for (int row = rows.FirstRow; row <= rows.LastRow; row++) DrawBar(ctx, rows, tasks, row, left);
            }
        }

        private void DrawBar(IDrawingContext ctx, KumikoRowViewport rows, IReadOnlyList<Task> tasks, int row, float left)
        {
            var task = tasks[row];
            float top = rows.GetRowTop(row);
            ctx.FillRect(new KumikoRect(left + task.Start, top + 4, task.Length, rows.GetRowHeight(row) - 8), _bar);
            Drawn++;
        }
    }

    private sealed class Surface
    {
        public KumikoRenderer Renderer { get; } = new();
        public KumikoSource Source { get; } = new();
        public KumikoStyle Style { get; } = new();
        public ScrollState Scroll { get; } = new() { ViewportWidth = GridWidth, ViewportHeight = Height };
        public KumikoSelectionModel Selection { get; }
        public KumikoInputController Input { get; } = new();
        public List<Task> Tasks { get; }
        public BarPane Bars { get; } = new();

        public Surface(int rows = 200)
        {
            Selection = new KumikoSelectionModel(Source);
            Tasks = Enumerable.Range(0, rows).Select(i => new Task { Name = $"T{i:D3}", Start = i % 50, Length = 40 }).ToList();
            Source.SetColumns(new[] { new KumikoColumn { Header = "Task", PropertyName = nameof(Task.Name), Width = GridWidth } });
            Source.SetItems(Tasks);
            Renderer.InputController = Input;
        }

        /// <summary>One frame: the grid on the left, the bars on the right, on the same context.</summary>
        public RecordingDrawingContext Frame()
        {
            var ctx = new RecordingDrawingContext();
            Renderer.Render(ctx, Source, Scroll, Selection, Style);
            Bars.Draw(ctx, Renderer.RowViewport, Tasks, GridWidth, BarsWidth);
            return ctx;
        }

        /// <summary>The top of each bar drawn, by task name, against the top of that task's grid cell.</summary>
        public void AssertAligned(RecordingDrawingContext ctx)
        {
            var viewport = Renderer.RowViewport;
            var bars = ctx.Fills.Where(o => o.Color == BarColor).ToList();
            Assert.Equal(Bars.Drawn, bars.Count);
            for (int row = viewport.FirstRow; row <= viewport.LastRow; row++)
            {
                var cell = Assert.Single(ctx.TextsEqual(Tasks[row].Name));
                var bar = bars[row - viewport.FirstRow + viewport.FrozenRowCount];
                Assert.Equal(cell.Rect.Y + 4, bar.Rect.Y, 3);
                Assert.Equal(cell.Rect.Height - 8, bar.Rect.Height, 3);
            }
        }
    }

    [Fact]
    public void TheSiblingPane_DrawsTheGridsVisibleRows_AtTheGridsRowPositions()
    {
        var s = new Surface();

        var ctx = s.Frame();

        var viewport = s.Renderer.RowViewport;
        Assert.True(viewport.IsValid);
        Assert.Equal(0, viewport.FirstRow);
        Assert.InRange(viewport.LastRow, 5, 10); // virtualized: only the rows on screen
        Assert.Equal(viewport.LastRow - viewport.FirstRow + 1, s.Bars.Drawn);
        Assert.Equal(s.Style.HeaderHeight, viewport.RowsTop);
        s.AssertAligned(ctx);
    }

    [Fact]
    public void ScrollingTheGrid_ScrollsTheSiblingPane()
    {
        var s = new Surface();
        s.Frame();

        s.Input.HandlePointer(new KumikoPointerEventArgs
        {
            X = 50, Y = 150, Action = InputAction.Scroll, Button = PointerButton.None, ScrollDeltaY = -3, // three notches down
            ScrollUnit = KumikoScrollUnit.Notches,
        }, s.Scroll, s.Selection, s.Style, s.Source);
        var ctx = s.Frame();

        Assert.True(s.Scroll.OffsetY > 0);
        Assert.True(s.Renderer.RowViewport.FirstRow > 0);
        Assert.Equal(s.Scroll.OffsetY, s.Renderer.RowViewport.OffsetY);
        s.AssertAligned(ctx);
    }

    [Fact]
    public void ScrollingTheSiblingPane_ScrollsTheGrid_ThroughTheSharedScrollState()
    {
        var s = new Surface();
        s.Frame();

        s.Scroll.OffsetY += 7 * s.Style.RowHeight + 10; // the timeline pane panned
        var ctx = s.Frame();

        Assert.Equal(7, s.Renderer.RowViewport.FirstRow);
        Assert.Empty(ctx.TextsEqual("T000"));
        s.AssertAligned(ctx);
    }

    [Fact]
    public void VariableRowHeightsAndFrozenRows_StayAligned()
    {
        var s = new Surface();
        s.Source.FrozenRowCount = 2;
        s.Style.RowHeightResolver = (in KumikoRowHeightContext c) => c.RowIndex % 3 == 0 ? 60 : null;
        s.Frame();
        s.Scroll.OffsetY = 333;

        var ctx = s.Frame();

        var viewport = s.Renderer.RowViewport;
        Assert.Equal(2, viewport.FrozenRowCount);
        Assert.Equal(60, viewport.GetRowHeight(3));
        Assert.True(viewport.ScrollingRowsTop > viewport.RowsTop);
        s.AssertAligned(ctx);
        // The frozen rows' bars stay put at the top of the data area
        Assert.Equal(viewport.RowsTop + 4, ctx.Fills.First(o => o.Color == BarColor).Rect.Y, 3);
    }

    [Fact]
    public void PaneClip_RestoresTheStateItSaved()
    {
        var ctx = new RecordingDrawingContext();
        using (KumikoPaneClip.Begin(ctx, new KumikoRect(10, 10, 50, 50)))
        {
            Assert.Equal(1, ctx.SaveDepth);
            ctx.FillRect(new KumikoRect(0, 0, 100, 100), new KumikoPaint());
        }

        Assert.Equal(0, ctx.SaveDepth);
        Assert.Equal(new KumikoRect(10, 10, 50, 50), ctx.Ops[0].Clip);
        default(KumikoPaneClip).Dispose(); // no-op
        Assert.Equal(0, ctx.UnbalancedRestores);
    }
}
