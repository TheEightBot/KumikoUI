using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Rendering;

/// <summary>
/// Fitting several columns in one call (#380). The recording context measures 8 px per character and cells have 8 px
/// of padding on each side, so a cell fit is 8 n + 32 for an n-character text.
/// </summary>
public class AutoFitColumnsTests
{
    private const string LongName = "A considerably longer name"; // 26 characters
    private const float LongNameFit = 26 * 8 + 16 + 16;           // 240

    [Fact]
    public void Sampled_GivesTheSameWidthsAsFittingEachColumn()
    {
        var one = RenderHarness.Create(rows: 1000);
        var all = RenderHarness.Create(rows: 1000);
        one.People[500].Name = LongName;
        all.People[500].Name = LongName;
        one.Scroll.OffsetY = all.Scroll.OffsetY = 495 * one.Style.RowHeight;
        one.Render();
        all.Render();

        foreach (var column in one.Source.Columns)
            one.Renderer.AutoFitColumn(column, one.Source, new RecordingDrawingContext(), one.Style);
        int fitted = all.Renderer.AutoFitColumns(all.Source.Columns, all.Source, new RecordingDrawingContext(),
            all.Style, KumikoAutoFitScope.Sampled);

        Assert.Equal(4, fitted);
        for (int i = 0; i < 4; i++)
            Assert.Equal(one.Source.Columns[i].Width, all.Source.Columns[i].Width, 0.01f);
        Assert.Equal(LongNameFit, all.Column("Name").Width, 0.01f);
    }

    [Fact]
    public void Sampled_MissesARowOutsideTheSample_AllRowsFindsIt()
    {
        var h = RenderHarness.Create(rows: 1000);
        h.People[500].Name = LongName;
        h.Render();
        var name = h.Column("Name");

        h.Renderer.AutoFitColumns(h.Source.Columns, h.Source, new RecordingDrawingContext(), h.Style,
            KumikoAutoFitScope.Sampled);
        float sampled = name.Width;
        h.Renderer.AutoFitColumns(h.Source.Columns, h.Source, new RecordingDrawingContext(), h.Style,
            KumikoAutoFitScope.AllRows);

        Assert.True(sampled < LongNameFit);
        Assert.Equal(LongNameFit, name.Width, 0.01f);
    }

    [Fact]
    public void FittedColumns_BecomeExplicitAndFixed()
    {
        var h = RenderHarness.Create();
        foreach (var column in h.Source.Columns) column.SizeMode = ColumnSizeMode.Star;

        h.Renderer.AutoFitColumns(h.Source.Columns, h.Source, new RecordingDrawingContext(), h.Style,
            KumikoAutoFitScope.AllRows);

        foreach (var column in h.Source.Columns)
        {
            Assert.Equal(ColumnSizeMode.Fixed, column.SizeMode);
            Assert.True(column.HasExplicitWidth);
        }
    }

    [Fact]
    public void OnlyTheGivenColumns_AreFitted_AndHiddenOnesAreSkipped()
    {
        var h = RenderHarness.Create();
        h.People[3].Name = LongName;
        h.Column("City").IsVisible = false;
        float cityWidth = h.Column("City").Width;
        float ageWidth = h.Column("Age").Width;

        h.Renderer.AutoFitColumns(new[] { h.Column("Name"), h.Column("City") }, h.Source,
            new RecordingDrawingContext(), h.Style, KumikoAutoFitScope.AllRows);

        Assert.Equal(LongNameFit, h.Column("Name").Width, 0.01f);
        Assert.Equal(cityWidth, h.Column("City").Width);
        Assert.Equal(ageWidth, h.Column("Age").Width);
    }

    [Fact]
    public void AllRows_SkipsGroupHeaderRows()
    {
        var h = RenderHarness.Create(rows: 20);
        h.Source.AddGroupDescription(new GroupDescription("City"));
        var name = h.Column("Name");

        h.Renderer.AutoFitColumns(new[] { name }, h.Source, new RecordingDrawingContext(), h.Style,
            KumikoAutoFitScope.AllRows);

        // "P00" fits the header ("Name": 78 px) rather than a group header's text
        Assert.Equal(78f, name.Width, 0.01f);
    }

    [Fact]
    public void BooleanColumn_FitsItsHeaderOnly()
    {
        var h = RenderHarness.Create();
        var active = new KumikoColumn { Header = "Active", PropertyName = "Active", ColumnType = KumikoColumnType.Boolean, Width = 300 };
        h.Source.SetColumns(new[] { active });

        h.Renderer.AutoFitColumns(h.Source.Columns, h.Source, new RecordingDrawingContext(), h.Style,
            KumikoAutoFitScope.AllRows);

        Assert.Equal(6 * 8 + 46, active.Width, 0.01f); // header text plus its padding and sort arrow, like "Name" (78)
    }

    [Fact]
    public void Widths_SurviveACapturedLayoutState()
    {
        var h = RenderHarness.Create();
        h.People[3].Name = LongName;
        h.Renderer.AutoFitColumns(h.Source.Columns, h.Source, new RecordingDrawingContext(), h.Style,
            KumikoAutoFitScope.AllRows);
        var state = KumikoLayoutState.Capture(h.Source);

        var other = RenderHarness.Create();
        state.ApplyTo(other.Source);

        Assert.Equal(LongNameFit, other.Column("Name").Width, 0.01f);
    }

    // KumikoSource belongs to the UI thread (and its synchronization context), so the async tests run on one.
    [Fact]
    public async Task Async_AppliesTheSameWidthsAsTheSyncPath()
    {
        using var ui = new TestUiThread();
        var sync = RenderHarness.Create(rows: 5000);
        var async = ui.Invoke(() => RenderHarness.Create(rows: 5000));
        sync.People[4321].Name = LongName;
        async.People[4321].Name = LongName;

        sync.Renderer.AutoFitColumns(sync.Source.Columns, sync.Source, new RecordingDrawingContext(), sync.Style,
            KumikoAutoFitScope.AllRows);
        bool applied = await ui.Invoke(() => async.Renderer.AutoFitColumnsAsync(async.Source.Columns, async.Source,
            new RecordingDrawingContext(), async.Style, KumikoAutoFitScope.AllRows));

        Assert.True(applied);
        for (int i = 0; i < 4; i++)
            Assert.Equal(sync.Source.Columns[i].Width, async.Source.Columns[i].Width, 0.01f);
    }

    [Fact]
    public async Task Async_Canceled_LeavesEveryWidthUntouched()
    {
        using var ui = new TestUiThread();
        var h = ui.Invoke(() => RenderHarness.Create(rows: 20_000));
        var before = h.Source.Columns.Select(c => c.Width).ToArray();
        using var cts = new CancellationTokenSource();
        var ctx = new HookedContext(3000, cts.Cancel);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ui.Invoke(() => h.Renderer.AutoFitColumnsAsync(
            h.Source.Columns, h.Source, ctx, h.Style, KumikoAutoFitScope.AllRows, cts.Token)));

        Assert.Equal(before, h.Source.Columns.Select(c => c.Width).ToArray());
    }

    [Fact]
    public async Task Async_RestartsOnceWhenTheViewChanges_ThenGivesUp()
    {
        using var ui = new TestUiThread();
        var h = ui.Invoke(() => RenderHarness.Create(rows: 20_000));
        var before = h.Source.Columns.Select(c => c.Width).ToArray();
        int changes = 0;
        var ctx = new HookedContext(3000, () => { changes++; h.Source.SetItems(h.People.ToList()); });

        bool applied = await ui.Invoke(() => h.Renderer.AutoFitColumnsAsync(h.Source.Columns, h.Source, ctx, h.Style,
            KumikoAutoFitScope.AllRows));

        Assert.False(applied);
        Assert.Equal(2, changes); // measured, restarted once, abandoned at the second change
        Assert.Equal(before, h.Source.Columns.Select(c => c.Width).ToArray());
    }

    [Fact]
    public async Task Async_RestartsOnceWhenTheViewChanges_AndAppliesWhenItSettles()
    {
        using var ui = new TestUiThread();
        var h = ui.Invoke(() => RenderHarness.Create(rows: 20_000));
        h.People[19_999].Name = LongName;
        int changes = 0;
        var ctx = new HookedContext(3000, () =>
        {
            if (changes++ == 0) h.Source.SetItems(h.People.ToList());
        });

        bool applied = await ui.Invoke(() => h.Renderer.AutoFitColumnsAsync(h.Source.Columns, h.Source, ctx, h.Style,
            KumikoAutoFitScope.AllRows));

        Assert.True(applied);
        float expected = new KumikoUI.Core.Layout.KumikoLayoutEngine().CalculateAutoFitWidth(h.Column("Name"),
            h.Source, new NoOpDrawingContext(), h.Style, 0, -1, KumikoAutoFitScope.AllRows);
        Assert.Equal(expected, h.Column("Name").Width, 0.01f);
        Assert.True(expected > 78f); // the long name decided it, not the header
    }

    [Fact]
    public async Task Async_YieldsToTheHostBetweenChunks()
    {
        using var ui = new TestUiThread();
        var h = ui.Invoke(() => RenderHarness.Create(rows: 20_000));
        int posted = 0, ran = 0;
        var ranAtChunk = new List<int>();
        // One hook per 2,000-cell chunk: each posts a marker that must have run before the next chunk starts
        var ctx = new HookedContext(KumikoRenderer.AutoFitChunkCells, () =>
        {
            lock (ranAtChunk) ranAtChunk.Add(Volatile.Read(ref ran));
            posted++;
            SynchronizationContext.Current!.Post(_ => Interlocked.Increment(ref ran), null);
        });

        bool applied = await ui.Invoke(() => h.Renderer.AutoFitColumnsAsync(h.Source.Columns, h.Source, ctx, h.Style,
            KumikoAutoFitScope.AllRows));

        Assert.True(applied);
        Assert.True(posted >= 40); // 4 columns of 10 chunks
        Assert.Equal(Enumerable.Range(0, posted), ranAtChunk);
    }

    /// <summary>Measures like a no-op context and runs an action every <c>every</c> measurements.</summary>
    private sealed class HookedContext(int every, Action hook) : IDrawingContext
    {
        private readonly NoOpDrawingContext _inner = new();
        private int _measured;

        public KumikoSize MeasureText(string text, KumikoPaint paint)
        {
            if (++_measured % every == 0) hook();
            return _inner.MeasureText(text, paint);
        }

        public void DrawRect(KumikoRect rect, KumikoPaint paint) { }
        public void FillRect(KumikoRect rect, KumikoPaint paint) { }
        public void DrawRoundRect(KumikoRect rect, float cornerRadius, KumikoPaint paint) { }
        public void FillRoundRect(KumikoRect rect, float cornerRadius, KumikoPaint paint) { }
        public void DrawLine(float x1, float y1, float x2, float y2, KumikoPaint paint) { }
        public void DrawText(string text, float x, float y, KumikoPaint paint) { }
        public void DrawTextInRect(string text, KumikoRect rect, KumikoPaint paint,
            KumikoTextAlignment hAlign = KumikoTextAlignment.Left,
            KumikoVerticalAlignment vAlign = KumikoVerticalAlignment.Center,
            bool clip = true)
        { }
        public KumikoFontMetrics GetFontMetrics(KumikoPaint paint) => _inner.GetFontMetrics(paint);
        public void ClipRect(KumikoRect rect) { }
        public void Save() { }
        public void Restore() { }
        public void Translate(float dx, float dy) { }
        public void DrawImage(object image, KumikoRect destRect) { }
    }
}
