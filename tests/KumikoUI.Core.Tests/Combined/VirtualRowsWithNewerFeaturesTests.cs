using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.Kernel;
using KumikoUI.Core.Tests.TestHelpers;
using KumikoUI.Core.Tests.Virtualization;

namespace KumikoUI.Core.Tests.Combined;

/// <summary>
/// A virtual source (#360) with the features that read rows: cell ranges, paste, cut and clear, undo, details, row resizing,
/// pinned rows, rules over a column. They use the rows that are there and load nothing themselves.
/// </summary>
public class VirtualRowsWithNewerFeaturesTests
{
    private const int Million2 = 2_000_000;

    private sealed class Row(int id)
    {
        public int Id { get; set; } = id;
        public string Name { get; set; } = "Row " + id;
    }

    private sealed class FakeClipboard : IKumikoClipboard
    {
        public string? Text;
        public bool TrySetText(string text) { Text = text; return true; }
        public Task<string?> GetTextAsync() => Task.FromResult(Text);
    }

    private readonly FakeClipboard _clipboard = new();

    private sealed class Grid
    {
        public required KumikoGridEngine Engine;
        public required FakeEngineHost Host;
        public required FakeVirtualSource Rows;
        public required ManualTimeProvider Clock;

        /// <summary>Paint and let the scroll settle, when the rows on screen are asked for.</summary>
        public void Settle()
        {
            Host.Paint();
            Clock.Advance(TimeSpan.FromSeconds(1));
            Host.Paint();
        }

        public KumikoSource Source => Engine.Source;
        public KumikoSelectionModel Selection => Engine.Selection;
        public string NameOf(int row) => ((Row)Source.GetItem(row)).Name;
    }

    private Grid Create(int count = Million2, Action<KumikoGridEngine>? configure = null)
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var source = new KumikoSource { Culture = System.Globalization.CultureInfo.InvariantCulture };
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Id", PropertyName = "Id", Width = 100, ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 200 },
        });
        var engine = new KumikoGridEngine(source);
        engine.Style.EnableAnimations = false;
        engine.Selection.Unit = KumikoSelectionUnit.Cell;
        engine.InputController.AllowPasting = true;
        var rows = new FakeVirtualSource(count) { Item = i => new Row(i) };
        source.VirtualSource = rows;
        var clock = new ManualTimeProvider();
        source.VirtualRowsOrNull!.TimeProvider = clock;
        configure?.Invoke(engine);
        var host = new FakeEngineHost(engine, 400, 400) { Clipboard = _clipboard };
        host.Attach();
        host.Paint();
        host.Paint();
        return new Grid { Engine = engine, Host = host, Rows = rows, Clock = clock };
    }

    private static int Loaded(Grid g)
    {
        int loaded = 0;
        for (int row = g.Source.NextLoadedRow(0); row < g.Source.RowCount; row = g.Source.NextLoadedRow(row + 1)) loaded++;
        return loaded;
    }

    // ── Cell ranges ──

    [Fact]
    public void ARange_SelectsTheRowsThatAreThere_AndTheOthersOnceTheyAre()
    {
        var g = Create();
        int asked = g.Rows.Ranges.Count;
        g.Selection.CurrentCell = new CellPosition(1, 0);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(1, 1000, 0, 1) });
        int loaded = Loaded(g);
        Assert.Equal((loaded - 1) * 2, g.Selection.CellSelection.CellCount);
        Assert.Equal(loaded - 1, g.Selection.CellSelection.EnumerateRows().Count());
        Assert.True(g.Selection.IsCellSelected(1, 0));
        Assert.True(g.Selection.IsCellSelected(g.Source.GetItem(1), g.Source.Columns[0]));
        Assert.False(g.Selection.IsCellSelected(900, 0));
        Assert.Equal(asked, g.Rows.Ranges.Count);

        g.Engine.Scroll.ScrollTo(0, 900 * g.Engine.Style.RowHeight);
        g.Settle();
        Assert.True(g.Selection.IsCellSelected(900, 0));
        Assert.False(g.Selection.IsCellSelected(1001, 0));
    }

    [Fact]
    public void SelectAll_CopyCutAndClear_TakeTheLoadedRowsOnly()
    {
        var g = Create();
        int loaded = Loaded(g), asked = g.Rows.Ranges.Count;
        g.Host.Key(KumikoKey.A, InputModifiers.Control);
        g.Host.Key(KumikoKey.C, InputModifiers.Control);
        Assert.Equal(loaded, _clipboard.Text!.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);

        g.Host.Key(KumikoKey.Delete);
        Assert.Equal(string.Empty, g.NameOf(0) ?? string.Empty);
        Assert.Equal(asked, g.Rows.Ranges.Count);
        Assert.Equal(loaded, Loaded(g));
    }

    [Fact]
    public void AnotherQuery_DropsTheRanges_ButNotWholeColumns()
    {
        var g = Create(1000);
        g.Selection.CurrentCell = new CellPosition(1, 0);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(1, 5, 0, 1), KumikoCellRange.EntireDisplayColumns(1, 1) });
        g.Source.ToggleSort(g.Source.Columns[0]);
        g.Host.Paint();
        Assert.True(Assert.Single(g.Selection.SelectedRanges).SpansAllRows);

        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(990, 999, 0, 0) });
        g.Rows.Count = 995;
        g.Source.Refresh();
        g.Host.Paint();
        Assert.True(g.Selection.CellSelection.CellCount <= 5); // no more rows than there are, and no exception
        g.Source.VirtualSource = null;
        g.Host.Paint();
        Assert.Equal(0, g.Selection.CellSelection.CellCount);
    }

    [Fact]
    public void ToTheLastRow_GoesThere_AndSelectsItWhenItArrives()
    {
        var g = Create();
        g.Selection.CurrentCell = new CellPosition(3, 0);
        g.Rows.Immediate = false;
        g.Host.Key(KumikoKey.Down, InputModifiers.Control);
        Assert.Equal(Million2 - 1, g.Selection.CurrentCell.Row);
        Assert.False(g.Selection.IsCellSelected(Million2 - 1, 0));
        g.Settle();
        foreach (var range in g.Rows.Ranges.Where(r => !r.Completion.Task.IsCompleted).ToArray()) range.Return();
        g.Host.Paint();
        Assert.True(g.Selection.IsCellSelected(Million2 - 1, 0));
    }

    // ── Pasting and undo ──

    [Fact]
    public void ABlock_IsWrittenToRowsThatAreThere_AndEndsAtTheFirstThatIsNot()
    {
        var g = Create(configure: e => e.EditSession.UndoStack.IsEnabled = true);
        int last = Loaded(g) - 1;
        Assert.False(g.Source.IsRowLoaded(last + 1));
        int asked = g.Rows.Ranges.Count;
        KumikoCellsPastingEventArgs? pasting = null;
        g.Engine.InputController.CellsPasting += (_, e) => pasting = e;
        _clipboard.Text = "a\nb\nc";
        g.Selection.CurrentCell = new CellPosition(last, 1);
        g.Host.Key(KumikoKey.V, InputModifiers.Control);
        Assert.Equal("a", g.NameOf(last));
        Assert.Equal(2, pasting!.ClippedRows);
        Assert.Equal(asked, g.Rows.Ranges.Count(r => r.Start <= last));

        Assert.True(g.Engine.EditSession.UndoStack.Undo());
        Assert.Equal("Row " + last, g.NameOf(last));
    }

    [Fact]
    public void ABlockOverARangeWithUnloadedRows_IsNotSpreadOverTheLoadedOnes()
    {
        var g = Create();
        int last = Loaded(g) - 1;
        g.Selection.CurrentCell = new CellPosition(last - 1, 1);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(last - 1, last + 300, 1, 1) });
        _clipboard.Text = "a\nb";
        g.Host.Key(KumikoKey.V, InputModifiers.Control);
        Assert.Equal(("a", "b"), (g.NameOf(last - 1), g.NameOf(last)));
    }

    // ── What needs all rows, or heights of their own ──

    [Fact]
    public void DetailsAndRowResizing_AreOff()
    {
        var g = Create(configure: e =>
        {
            e.Style.AllowRowResize = true;
            e.Source.RowDetails.Renderer = new KumikoFieldListRowDetails();
            e.Source.RowDetails.Triggers = KumikoRowDetailsTriggers.Toggle | KumikoRowDetailsTriggers.RowTap;
        });
        float rowHeight = g.Engine.Style.RowHeight;
        g.Source.RowDetails.SetExpanded(g.Source.GetItem(0), true);
        g.Source.SetRowHeight(g.Source.GetItem(0), 100);
        g.Host.Paint();
        Assert.Equal(rowHeight, g.Source.RowLayout.GetRowHeight(0, g.Engine.Style));
        var hit = g.Engine.InputController.HitTester.HitTest(50, g.Engine.Style.HeaderHeight + rowHeight, g.Engine.Scroll, g.Engine.Style,
            g.Source.Columns, g.Source.RowCount, g.Source, KumikoPointerDeviceType.Mouse);
        Assert.Equal(HitRegion.Cell, hit.Region);

        // Back on bound items both work again
        g.Source.VirtualSource = null;
        var row = new Row(1);
        g.Source.SetItems(new[] { row });
        g.Source.RowDetails.SetExpanded(row, true);
        g.Host.Paint();
        Assert.True(g.Source.RowLayout.GetRowHeight(0, g.Engine.Style) > rowHeight);
    }

    [Fact]
    public void PinnedItemsAndTheNewItemRow_AreNotShown()
    {
        var g = Create(configure: e =>
        {
            e.Source.Pin(new Row(5), KumikoPinPosition.Top);
            e.Source.NewRowPosition = KumikoNewRowPosition.Bottom;
        });
        Assert.Equal((0, 0, false), (g.Source.FixedTopRowCount, g.Source.FixedBottomRowCount, g.Source.IsNewRowShown));
        Assert.Equal(Million2, g.Source.RowCount);
        Assert.False(g.Engine.EditSession.BeginAddNew(g.Source));
    }

    [Fact]
    public void Grouping_IsOff_WithItsPanelAndTheColumnsItHides()
    {
        var g = Create(configure: e =>
        {
            e.Style.ShowGroupPanel = true;
            e.Source.ShowGroupedColumns = false;
            e.Source.AddGroupDescription(new GroupDescription("Name"));
        });
        Assert.False(g.Source.IsGroupingActive);
        Assert.True(g.Source.Columns[1].IsShown);
        Assert.Equal(0f, KumikoGridGeometry.Compute(g.Engine.Style, g.Source).GroupPanelHeight);

        g.Source.VirtualSource = null;
        g.Source.SetItems(new[] { new Row(1), new Row(2) });
        Assert.True(g.Source.IsGroupingActive);
        Assert.False(g.Source.Columns[1].IsShown);
        Assert.True(KumikoGridGeometry.Compute(g.Engine.Style, g.Source).GroupPanelHeight > 0);

        g.Source.VirtualSource = g.Rows;
        Assert.True(g.Source.Columns[1].IsShown);
    }

    [Fact]
    public void ARuleOverAColumn_ReadsTheLoadedRows()
    {
        var g = Create(configure: e => e.Source.Columns[0].FormatRules.Add(new KumikoDataBarRule()));
        Assert.Equal((0d, Loaded(g) - 1d), (g.Source.Columns[0].RangeMin, g.Source.Columns[0].RangeMax));
    }

    // ── Rows that cannot be put in another order ──

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RowsOfAPageOrAVirtualSource_HaveNoDragHandles_ButTheirStrip(bool virtualRows)
    {
        var plain = Draw(draggable: true, _ => { });
        var fixedRows = Draw(draggable: false, g =>
        {
            if (virtualRows) g.Source.VirtualSource = new FakeVirtualSource(30) { Item = i => new InputGrid.Item { Name = "V" + i } };
            else g.Source.Paging.PageSize = 10;
        });
        Assert.True(plain.Grips > 0);
        Assert.Equal(0, fixedRows.Grips);
        Assert.Equal(plain.HeaderX, fixedRows.HeaderX);

        (int Grips, float HeaderX) Draw(bool draggable, Action<InputGrid> configure)
        {
            SynchronizationContext.SetSynchronizationContext(null);
            var icons = new CountingIcons();
            var g = new InputGrid(configure: g =>
            {
                g.Style.ShowRowDragHandle = true;
                g.Style.AllowRowDragDrop = true;
                configure(g);
            });
            g.Render();
            g.Style.IconProvider = icons;
            var ctx = g.RenderRecorded();
            if (!draggable)
            {
                g.Hover(5, g.RowY(1));
                Assert.DoesNotContain(KumikoCursor.Hand, g.Cursors);
                g.Press(5, g.RowY(1));
                g.Move(5, g.RowY(3));
                Assert.Empty(g.RenderRecorded().TextsEqual(g.NameAt(1)).Skip(1)); // no ghost
                g.Release(5, g.RowY(3));
            }
            return (icons.Grips, ctx.TextsEqual("Name").First().Rect.X);
        }
    }

    private sealed class CountingIcons : IKumikoIconProvider
    {
        public int Grips;
        public void DrawIcon(IDrawingContext ctx, KumikoIcon icon, KumikoRect bounds, KumikoPaint paint)
        {
            if (icon == KumikoIcon.DragHandle) Grips++;
        }
    }
}
