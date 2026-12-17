using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Accessibility;
using KumikoUI.Core.Tests.Kernel;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Combined;

/// <summary>
/// The grid with every band at once, zoomed or not: the order of the bands, and pointers, selection, undo, tooltips and
/// flashes in between them.
/// </summary>
public class EveryBandTogetherTests
{
    private sealed class FakeClipboard : IKumikoClipboard
    {
        public string? Text;
        public bool TrySetText(string text) { Text = text; return true; }
        public Task<string?> GetTextAsync() => Task.FromResult(Text);
    }

    /// <summary>The grid of <see cref="AccessibilityOfNewerPartsTests"/> with a host, and points given in body rows and columns.</summary>
    private sealed class Rig
    {
        private long _now = 1000;

        public Rig(float zoom, Action<SemanticGrid>? configure = null, KumikoNewRowPosition newRow = KumikoNewRowPosition.Top)
        {
            Grid = AccessibilityOfNewerPartsTests.WithEverything(zoom, grouped: false, newRow);
            configure?.Invoke(Grid);
            Host = new FakeEngineHost(Grid.Engine, Grid.Width, Grid.Height) { Clipboard = Clipboard };
            Grid.Engine.Detach();
            Host.Attach();
            Host.Paint();
        }

        public SemanticGrid Grid { get; }
        public FakeEngineHost Host { get; }
        public FakeClipboard Clipboard { get; } = new();

        /// <summary>The row pinned to the bottom.</summary>
        public int LastRow => Grid.Source.RowCount - 1;

        public KumikoSelectionModel Selection => Grid.Engine.Selection;
        public KumikoInputController Input => Grid.Engine.InputController;

        public (float X, float Y) Center(int row, int column)
        {
            var bounds = Grid.Node(Grid.At(row, column)).Bounds;
            return (bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        }

        public void Press(int row, int column) { var (x, y) = Center(row, column); Pointer(InputAction.Pressed, x, y); }
        public void Move(int row, int column) { var (x, y) = Center(row, column); Pointer(InputAction.Moved, x, y); }
        public void Release(int row, int column) { var (x, y) = Center(row, column); Pointer(InputAction.Released, x, y); }
        public void Pointer(InputAction action, float x, float y) => Host.Pointer(action, x, y, _now += 400, KumikoPointerDeviceType.Mouse);
    }

    // ── Order ──

    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void FromTopToBottom_TheBandsAreInTheirOrder(float zoom)
    {
        var rig = new Rig(zoom, g =>
        {
            g.Source.Paging.PageSize = 8; // all rows of the page are in view
            g.Source.RowDetails.CollapseAll();
            g.Engine.Style.PinBottomSummaryRows = false;
            g.Source.NewRowPosition = KumikoNewRowPosition.Bottom;
        });
        var ctx = rig.Host.Paint();
        float Y(string text) => ctx.TextsEqual(text).First().Rect.Y;
        var strings = rig.Grid.Source.Strings;
        // Header bands, column headers, the rows pinned to the top, the page, the rows pinned to the bottom
        float[] drawn =
        [
            Y("Band"), Y("Name"), Y("P03"), Y("P00"), Y("P05"), Y(strings.NewRowPlaceholder), Y(strings.FilterPanelNoFilters),
        ];
        Assert.Equal(drawn.Order(), drawn);
        Assert.Equal(drawn.Distinct().Count(), drawn.Length);

        // The same order for the hit tester, with the bands that have no text of their own
        var seen = new List<HitRegion>();
        for (float y = 1; y < rig.Grid.Height; y += 1)
        {
            var region = rig.Input.HitTester.HitTest(20, y / zoom, rig.Grid.Engine.Scroll, rig.Grid.Engine.Style,
                rig.Grid.Source.Columns, rig.Grid.Source.RowCount, rig.Grid.Source).Region;
            if (seen.Count == 0 || seen[^1] != region) seen.Add(region);
        }
        Assert.Equal(
            [
                HitRegion.EmptyArea, HitRegion.BandHeader, HitRegion.HeaderCell, HitRegion.FilterRowOperator, HitRegion.TableSummaryRow,
                HitRegion.Cell, HitRegion.NewItemRow, HitRegion.TableSummaryRow, HitRegion.EmptyArea, HitRegion.FilterPanel, HitRegion.Pager,
            ], seen.Where(r => r is not (HitRegion.BandResizeGrip or HitRegion.RowDetailsToggle)));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void TheLastRow_ScrollsClearOfEverythingBelowIt(float zoom)
    {
        var rig = new Rig(zoom, newRow: KumikoNewRowPosition.Bottom);
        rig.Grid.Engine.Scroll.ScrollTo(0, float.MaxValue);
        rig.Host.Paint();
        // The last row that scrolls, the pinned one; then the new-item row, the pinned summary, the panel and the pager
        var last = rig.Grid.Node(rig.Grid.At(rig.LastRow - 1, 0));
        var pinned = rig.Grid.Node(rig.Grid.At(rig.LastRow, 0));
        Assert.Equal(30 * zoom, last.Bounds.Height, 1);
        Assert.Equal(last.Bounds.Bottom, pinned.Bounds.Y, 1);
        var children = rig.Grid.Children(rig.Grid.Tree.Root).TakeLast(4).Select(id => rig.Grid.Node(id).Bounds).ToList();
        Assert.Equal(pinned.Bounds.Bottom, children[0].Y, 1);
        for (int i = 1; i < children.Count; i++) Assert.Equal(children[i - 1].Bottom, children[i].Y, 1);
        Assert.Equal(rig.Grid.Height, children[^1].Bottom, 1);
    }

    // ── Pointers ──

    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void ADragSelection_GoesFromAPinnedRowIntoTheOthers(float zoom)
    {
        var rig = new Rig(zoom, g => g.Engine.Selection.Unit = KumikoSelectionUnit.Cell);
        rig.Press(0, 1);
        rig.Move(3, 2);
        rig.Release(3, 2);
        Assert.Equal(new KumikoCellRange(0, 3, 1, 2), Assert.Single(rig.Selection.SelectedRanges));
        rig.Press(2, 0);
        rig.Move(rig.LastRow, 1); // the row pinned to the bottom of the page
        rig.Release(rig.LastRow, 1);
        Assert.Equal(rig.LastRow, Assert.Single(rig.Selection.SelectedRanges).BottomRow);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void DraggingBelowTheRows_ScrollsThem(float zoom)
    {
        var rig = new Rig(zoom, g => g.Engine.Selection.Unit = KumikoSelectionUnit.Cell);
        rig.Press(2, 1);
        var (x, _) = rig.Center(2, 1);
        rig.Pointer(InputAction.Moved, x, rig.Grid.Height - 4 * zoom); // over the pager
        Assert.True(rig.Input.IsAutoScrolling);
        for (int i = 0; i < 400 && rig.Input.UpdateAutoScroll(rig.Grid.Engine.Scroll, 100); i++) { }
        Assert.Equal(rig.Grid.Engine.Scroll.MaxOffsetY, rig.Grid.Engine.Scroll.OffsetY);
        Assert.True(Assert.Single(rig.Selection.SelectedRanges).BottomRow >= rig.LastRow - 1);
    }

    [Fact]
    public void APressOnABandOrTheFilterRow_SelectsNoColumn()
    {
        var rig = new Rig(2, g =>
        {
            g.Engine.Selection.Unit = KumikoSelectionUnit.Cell;
            g.Engine.Selection.HeaderClickAction = KumikoHeaderClickAction.SelectColumn;
            g.Source.Columns[0].BandKey = g.Source.Columns[1].BandKey = "b";
        });
        var header = rig.Grid.Node(rig.Grid.Header(2)).Bounds; // not under the band, so as tall as band and header
        float x = header.X + header.Width / 2;
        var filter = rig.Grid.Children(rig.Grid.Children(rig.Grid.Tree.Root)[2])[2];
        var filterBounds = rig.Grid.Node(filter).Bounds;
        rig.Pointer(InputAction.Pressed, x, filterBounds.Y + 10);
        rig.Pointer(InputAction.Released, x, filterBounds.Y + 10);
        Assert.Empty(rig.Selection.SelectedRanges);
        var band = rig.Grid.Node(rig.Grid.Header(0)).Bounds;
        rig.Pointer(InputAction.Pressed, band.X + 20, band.Y - 10);
        rig.Pointer(InputAction.Released, band.X + 20, band.Y - 10);
        Assert.Empty(rig.Selection.SelectedRanges);
        rig.Pointer(InputAction.Pressed, x, header.Bottom - 10);
        rig.Pointer(InputAction.Released, x, header.Bottom - 10);
        Assert.Equal(2, Assert.Single(rig.Selection.SelectedRanges).FirstDisplayColumn);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void PointerEvents_NameTheCell_AndEndOverEveryBand(float zoom)
    {
        var rig = new Rig(zoom);
        var log = new List<string>();
        (float X, float Y) at = default;
        rig.Input.CellPointerEntered += (_, e) => { log.Add($"in {e.RowIndex},{e.ColumnIndex}"); at = (e.X, e.Y); };
        rig.Input.CellPointerExited += (_, e) => log.Add($"out {e.RowIndex},{e.ColumnIndex}");
        void Over(KumikoSemanticId id)
        {
            var bounds = rig.Grid.Node(id).Bounds;
            rig.Pointer(InputAction.Moved, bounds.X + 5 * zoom, bounds.Bottom - 5 * zoom);
        }
        var root = rig.Grid.Children(rig.Grid.Tree.Root);
        rig.Move(0, 1); // pinned to the top
        Assert.Equal(rig.Center(0, 1), at); // in the control's units
        rig.Move(rig.LastRow, 1); // pinned to the bottom
        foreach (var band in new[] { root[2], root[4], root[^2], root[^1] }) // filter row, new-item row, filter panel, pager
        {
            Over(band);
            rig.Move(2, 1);
        }
        Over(rig.Grid.At(1, -1)); // the details panel of row 1
        Assert.Equal(
            ["in 0,1", "out 0,1", $"in {rig.LastRow},1", $"out {rig.LastRow},1", "in 2,1", "out 2,1", "in 2,1", "out 2,1", "in 2,1", "out 2,1", "in 2,1", "out 2,1"], log);
    }

    [Fact]
    public void ATooltip_IsShownAtItsCell_WhenZoomed_AndNotForTheBands()
    {
        var rig = new Rig(2, g => g.Engine.InputController.CellTooltipMode = KumikoTooltipMode.Always);
        var (x, y) = rig.Center(2, 1);
        rig.Pointer(InputAction.Moved, x, y);
        rig.Input.TooltipTimerElapsed();
        rig.Host.Paint();
        Assert.True(rig.Input.Tooltip.IsVisible);
        Assert.Equal(rig.Grid.Node(rig.Grid.At(2, 1)).Value, rig.Input.Tooltip.Text);
        var bounds = rig.Input.Tooltip.Bounds; // in the grid's units
        Assert.InRange(bounds.Y, y / 2 - 60, y / 2 + 60);
        Assert.True(bounds.Right <= rig.Grid.Width / 2 && bounds.Bottom <= rig.Grid.Height / 2);

        var filterRow = rig.Grid.Node(rig.Grid.Children(rig.Grid.Tree.Root)[2]).Bounds;
        rig.Pointer(InputAction.Moved, x, filterRow.Y + 10);
        rig.Input.TooltipTimerElapsed();
        rig.Host.Paint();
        Assert.False(rig.Input.Tooltip.IsVisible);
    }

    // ── Editing ──

    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void PastingAcrossThePinnedRow_IsOneStep_AndItsRowStaysPinned(float zoom)
    {
        var rig = new Rig(zoom, g =>
        {
            g.Engine.Selection.Unit = KumikoSelectionUnit.Cell;
            g.Engine.EditSession.UndoStack.IsEnabled = true;
            g.Engine.InputController.AllowPasting = true;
        });
        rig.Selection.SetCurrentCell(0, 0); // P03, pinned; then P00
        rig.Clipboard.Text = "x\ny";
        rig.Host.Key(KumikoKey.V, InputModifiers.Control);
        Assert.Equal(("x", "y"), (rig.Grid.People[3].Name, rig.Grid.People[0].Name));
        Assert.Equal(KumikoPinPosition.Top, rig.Grid.Source.GetRowPinPosition(0));
        Assert.True(rig.Grid.Engine.EditSession.UndoStack.Undo());
        Assert.Equal(("P03", "P00"), (rig.Grid.People[3].Name, rig.Grid.People[0].Name));
        Assert.False(rig.Grid.Engine.EditSession.UndoStack.CanUndo);
    }

    private sealed class DeafPopup : KumikoUI.Core.Components.DrawnComponent
    {
        public override void OnDraw(IDrawingContext ctx) { }
    }

    [Fact]
    public void ACommandShortcut_DoesNotReachTheGrid_WhileAColumnsOwnFilterPopupIsOpen()
    {
        var rig = new Rig(1, g =>
        {
            g.Engine.Selection.Unit = KumikoSelectionUnit.Cell;
            g.Engine.EditSession.UndoStack.IsEnabled = true;
            g.Engine.InputController.AllowPasting = true;
            g.Engine.InputController.AllowHeaderKeyboardNavigation = true;
            g.Source.Columns[0].FilterPopupFactory = _ => new DeafPopup { Bounds = new KumikoRect(0, 0, 100, 60) };
        });
        rig.Selection.SetCurrentCell(0, 0);
        rig.Clipboard.Text = "x";
        rig.Host.Key(KumikoKey.V, InputModifiers.Control);
        Assert.Equal("x", rig.Grid.People[3].Name);
        rig.Clipboard.Text = "y";
        rig.Grid.Do(rig.Grid.Header(0), KumikoSemanticActions.OpenFilter);
        Assert.IsType<DeafPopup>(rig.Input.ActivePopup);
        int page = rig.Grid.Source.Paging.PageIndex;

        foreach (var key in new[] { KumikoKey.V, KumikoKey.Z, KumikoKey.X, KumikoKey.A, KumikoKey.PageDown })
            rig.Host.Key(key, InputModifiers.Control);
        rig.Host.Key(KumikoKey.Delete);

        Assert.IsType<DeafPopup>(rig.Input.ActivePopup);
        Assert.Equal("x", rig.Grid.People[3].Name);
        Assert.Equal((page, new CellPosition(0, 0)), (rig.Grid.Source.Paging.PageIndex, rig.Selection.CurrentCell));
        rig.Host.Key(KumikoKey.Escape);
        rig.Host.Key(KumikoKey.Z, InputModifiers.Control);
        Assert.Equal("P03", rig.Grid.People[3].Name);
    }

    // ── Styles ──

    [Fact]
    public void AStyleMember_ComesFromTheStrongestThatSetsIt()
    {
        KumikoColor Background(int strongest)
        {
            var colors = Enumerable.Range(1, 5).Select(i => new KumikoColor((byte)(i * 40), 0, 0)).ToArray();
            var g = new SemanticGrid(2, g =>
            {
                var column = g.Source.Columns[0];
                var style = g.Engine.Style;
                if (strongest <= 0) style.CellStyleResolver = (_, c) => c == column ? new KumikoCellStyle { BackgroundColor = colors[0] } : null;
                if (strongest <= 1)
                    column.FormatRules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.IsNotBlank, Style = new KumikoCellStyle { BackgroundColor = colors[1] } });
                if (strongest <= 2) column.CellStyle = new KumikoCellStyle { BackgroundColor = colors[2] };
                if (strongest <= 3) style.ReadOnlyCellStyle = new KumikoCellStyle { BackgroundColor = colors[3] };
                g.Engine.EditSession.CellReadOnlyResolver = (_, c) => c == column;
                style.RowStyleResolver = _ => new KumikoRowStyle { BackgroundColor = colors[4] };
            });
            var ctx = new RecordingDrawingContext();
            g.Engine.Render(ctx, g.Width, g.Height);
            // What was filled last below the text of the first cell
            var text = ctx.SingleText("P00");
            return ctx.Ops.Last(o => o.Kind == DrawOpKind.FillRect && o.Index < text.Index && o.Rect.Contains(50, 45)).Color;
        }
        for (int i = 0; i < 5; i++) Assert.Equal((byte)((i + 1) * 40), Background(i).R);
    }

    [Fact]
    public void AFlash_IsDrawnOverARulesColor_InTheZoomedCell()
    {
        var rig = new Rig(2, g =>
        {
            g.Engine.InputController.AnimationsEnabled = true;
            g.Source.Columns[1].ValueFlash = KumikoValueFlashMode.Changed;
            g.Source.Columns[1].FormatRules.Add(new KumikoValueRule
            {
                Operator = KumikoRuleOperator.IsNotBlank, Style = new KumikoCellStyle { BackgroundColor = new KumikoColor(1, 2, 3) },
            });
        });
        rig.Host.Paint();
        var changed = (SemanticGrid.Person)rig.Grid.Source.GetItem(2);
        changed.Age = 99;
        changed.Changed(nameof(changed.Age));
        var ctx = rig.Host.Paint();
        var bounds = rig.Grid.Node(rig.Grid.At(2, 1)).Bounds;
        var flash = rig.Grid.Engine.Style.ValueFlashColor;
        var ops = ctx.Ops.Where(o => o.Kind == DrawOpKind.FillRect).ToList();
        var flashed = Assert.Single(ops, o => o.Color.R == flash.R && o.Color.G == flash.G && o.Color.B == flash.B && o.Color.A < 255 && o.Rect.Height < 60);
        Assert.InRange(flashed.Rect.Y * 2, bounds.Y - 2, bounds.Y + 2);
        Assert.Contains(ops, o => o.Index < flashed.Index && o.Color == new KumikoColor(1, 2, 3) && Math.Abs(o.Rect.Y - flashed.Rect.Y) < 2);
    }
}
