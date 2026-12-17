using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>Drawn tooltips (#344): arming, the delay, hiding, deciding what to show, placing, and the touch long press.</summary>
public class TooltipTests
{
    private sealed class Harness
    {
        public InputGrid Grid { get; }
        public List<int> TimerRequests { get; } = new();
        public Harness(Action<InputGrid>? configure = null, KumikoTooltipMode cell = KumikoTooltipMode.Always,
            KumikoTooltipMode header = KumikoTooltipMode.Never)
        {
            Grid = new InputGrid(rows: 30, configure: g =>
            {
                g.Input.CellTooltipMode = cell;
                g.Input.HeaderTooltipMode = header;
                configure?.Invoke(g);
            });
            Grid.Input.TooltipTimerRequested += TimerRequests.Add;
        }

        public KumikoInputController Input => Grid.Input;
        public bool Visible => Input.Tooltip.IsVisible;
        public string? Text => Input.Tooltip.Text;
        public KumikoRect Bounds => Input.Tooltip.Bounds;

        public void HoverCell(int row, float x = 10f) => Grid.Hover(x, Grid.RowY(row));
        public void HoverHeader(float x = 10f) => Grid.Hover(x, InputGrid.HeaderY);

        /// <summary>The delay runs out and the next frame decides.</summary>
        public void Settle()
        {
            Input.TooltipTimerElapsed();
            Grid.Render();
        }

        public void HoverAndSettle(int row, float x = 10f)
        {
            HoverCell(row, x);
            Settle();
        }
    }

    // ── Off by default ──

    [Fact]
    public void NeverIsTheDefault_AndChangesNothing()
    {
        var g = new InputGrid();
        var requests = new List<int>();
        g.Input.TooltipTimerRequested += requests.Add;

        g.Hover(10, g.RowY(1));
        g.Hover(10, InputGrid.HeaderY);
        g.Input.TooltipTimerElapsed();
        g.Render();

        Assert.Equal(KumikoTooltipMode.Never, g.Input.CellTooltipMode);
        Assert.Equal(KumikoTooltipMode.Never, g.Input.HeaderTooltipMode);
        Assert.Empty(requests);
        Assert.False(g.Input.Tooltip.IsVisible);
        Assert.False(g.Input.ShowTooltipOnLongPress);
        Assert.Equal(TimeSpan.FromMilliseconds(600), g.Input.TooltipDelay);
    }

    // ── Delay and restart ──

    [Fact]
    public void HoveringACell_RequestsTheTimerOnce_AndMovesWithinTheCellDoNotRestartIt()
    {
        var h = new Harness();

        h.HoverCell(2, 10);
        h.HoverCell(2, 30);
        h.HoverCell(2, 60);

        Assert.Equal(new[] { 600 }, h.TimerRequests);
        Assert.False(h.Visible);
    }

    [Fact]
    public void MovingToAnotherCell_RestartsTheDelay()
    {
        var h = new Harness();

        h.HoverCell(2);
        h.HoverCell(3);
        h.HoverCell(3, 150); // another column

        Assert.Equal(new[] { 600, 600, 600 }, h.TimerRequests);
    }

    [Fact]
    public void TheDelayIsTheTooltipDelay()
    {
        var h = new Harness(g => g.Input.TooltipDelay = TimeSpan.FromMilliseconds(250));

        h.HoverCell(1);

        Assert.Equal(new[] { 250 }, h.TimerRequests);
    }

    [Fact]
    public void ZeroDelay_ShowsInTheNextFrame_WithoutATimer()
    {
        var h = new Harness(g => g.Input.TooltipDelay = TimeSpan.FromMilliseconds(-5));

        h.HoverCell(1);
        h.Grid.Render();

        Assert.Equal(TimeSpan.Zero, h.Input.TooltipDelay);
        Assert.Empty(h.TimerRequests);
        Assert.True(h.Visible);
    }

    [Fact]
    public void TheTimerFiring_ShowsTheTooltipInTheFollowingFrame()
    {
        var h = new Harness();
        h.HoverCell(1);
        Assert.False(h.Visible);

        h.Input.TooltipTimerElapsed();
        Assert.False(h.Visible); // decided when a frame can measure
        h.Grid.Render();

        Assert.True(h.Visible);
        Assert.Equal("N01", h.Text);
    }

    [Fact]
    public void LeavingTheGrid_CancelsTheTimer_AndHidesTheTooltip()
    {
        var h = new Harness();
        h.HoverAndSettle(1);
        Assert.True(h.Visible);

        h.Grid.Pointer(InputAction.Exited, 0, 0);

        Assert.False(h.Visible);
        Assert.Equal(-1, h.TimerRequests[^1]);
        Assert.False(h.Input.HasTooltipTarget);
    }

    [Fact]
    public void MovingOffTheTargetOntoNothing_CancelsThePendingTooltip()
    {
        var h = new Harness();
        h.HoverCell(1);

        h.Grid.Hover(10, 5000); // below the rows

        Assert.Equal(-1, h.TimerRequests[^1]);
        h.Settle();
        Assert.False(h.Visible);
    }

    [Fact]
    public void ATimerThatFiresAfterTheTargetLeft_ShowsNothing()
    {
        var h = new Harness();
        h.HoverCell(1);
        h.Grid.Pointer(InputAction.Exited, 0, 0);

        h.Settle();

        Assert.False(h.Visible);
    }

    [Fact]
    public void AFinger_NeverHoversATooltip()
    {
        var h = new Harness();

        h.Grid.Pointer(InputAction.Hover, 10, h.Grid.RowY(1), button: PointerButton.None, deviceType: KumikoPointerDeviceType.Touch);

        Assert.Empty(h.TimerRequests);
    }

    [Fact]
    public void AGroupHeaderRow_HasNoTooltip()
    {
        var h = new Harness(g => g.Source.AddGroupDescription(new GroupDescription("City")));

        h.HoverCell(0);

        Assert.Empty(h.TimerRequests);
    }

    [Fact]
    public void ChangingTheMode_DropsTheTooltip()
    {
        var h = new Harness();
        h.HoverAndSettle(1);
        Assert.True(h.Visible);

        h.Input.CellTooltipMode = KumikoTooltipMode.Never;

        Assert.False(h.Visible);
        Assert.False(h.Input.HasTooltipTarget);
    }

    // ── Hiding ──

    [Fact]
    public void APress_HidesIt_AndItDoesNotComeBackUnderAStillPointer()
    {
        var h = new Harness();
        h.HoverAndSettle(1);

        h.Grid.Press(10, h.Grid.RowY(1));
        Assert.False(h.Visible);
        h.Grid.Release(10, h.Grid.RowY(1));
        h.TimerRequests.Clear();
        h.Settle();

        Assert.False(h.Visible);
        Assert.Empty(h.TimerRequests);
    }

    [Fact]
    public void AfterAPress_AnotherCellShowsTooltipsAgain()
    {
        var h = new Harness();
        h.HoverAndSettle(1);
        h.Grid.Press(10, h.Grid.RowY(1));
        h.Grid.Release(10, h.Grid.RowY(1));

        h.HoverAndSettle(2);

        Assert.True(h.Visible);
        Assert.Equal("N02", h.Text);
    }

    [Fact]
    public void TheWheel_HidesIt()
    {
        var h = new Harness();
        h.HoverAndSettle(1);

        h.Grid.Pointer(InputAction.Scroll, 10, h.Grid.RowY(1), scrollDy: -1);

        Assert.False(h.Visible);
    }

    [Fact]
    public void AKey_HidesIt()
    {
        var h = new Harness();
        h.HoverAndSettle(1);

        h.Grid.Key(KumikoKey.Down);

        Assert.False(h.Visible);
    }

    [Fact]
    public void StartingAnEdit_HidesIt()
    {
        var h = new Harness();
        h.Grid.Select(1, 0);
        h.HoverAndSettle(1);

        h.Grid.Key(KumikoKey.F2);

        Assert.True(h.Grid.Edit.IsEditing);
        Assert.False(h.Visible);
    }

    [Fact]
    public void AnEditorOnTheCell_ShowsNoTooltip()
    {
        var h = new Harness();
        h.Grid.Select(1, 0);
        h.Grid.Key(KumikoKey.F2);

        h.HoverAndSettle(1);

        Assert.False(h.Visible);
    }

    [Fact]
    public void AnOpenPopup_HidesIt()
    {
        var h = new Harness();
        h.HoverAndSettle(1);

        h.Input.ShowColumnChooser(h.Grid.Scroll, h.Grid.Selection, h.Grid.Style, h.Grid.Source);
        h.Grid.Render();

        Assert.False(h.Visible);
    }

    [Fact]
    public void AViewThatMoved_HidesIt()
    {
        var h = new Harness();
        h.HoverAndSettle(1);

        h.Grid.Scroll.ScrollBy(0, 36);
        h.Grid.Render();

        Assert.False(h.Visible);
    }

    [Fact]
    public void ARowThatChangedItsItem_HidesIt()
    {
        var h = new Harness();
        h.HoverAndSettle(1);

        h.Grid.Source.SetSort(h.Grid.Score, KumikoSortDirection.Descending);
        h.Grid.Render();

        Assert.False(h.Visible);
    }

    [Fact]
    public void TheTooltip_StaysWhileThePointerStaysOnItsTarget()
    {
        var h = new Harness();
        h.HoverAndSettle(1);

        h.HoverCell(1, 40);
        h.HoverCell(1, 70);
        h.Grid.Render();

        Assert.True(h.Visible);
    }

    [Fact]
    public void Escape_HidesItAndIsConsumedOnlyThen()
    {
        var h = new Harness();
        h.Grid.Select(3, 1);
        h.HoverAndSettle(1);

        var first = h.Grid.Key(KumikoKey.Escape);

        Assert.True(first.Handled);
        Assert.False(h.Visible);
        Assert.Equal(new CellPosition(3, 1), h.Grid.Selection.CurrentCell); // not cleared by this Escape

        var second = h.Grid.Key(KumikoKey.Escape);
        Assert.True(second.Handled);
        Assert.False(h.Grid.Selection.CurrentCell.IsValid); // now it clears
    }

    [Fact]
    public void Escape_WithNothingToHide_IsUnhandledAsBefore()
    {
        var h = new Harness();

        Assert.False(h.Grid.Key(KumikoKey.Escape).Handled);
    }

    [Fact]
    public void Escape_WhileOnlyArmed_DoesNotConsumeTheKey()
    {
        var h = new Harness();
        h.HoverCell(1);

        Assert.False(h.Grid.Key(KumikoKey.Escape).Handled);
    }

    // ── What shows ──

    [Fact]
    public void Always_ShowsTheDisplayText()
    {
        var h = new Harness();
        h.HoverAndSettle(4, 130); // the Age column

        Assert.Equal("24", h.Text);
    }

    [Fact]
    public void WhenTruncated_ShowsOnlyForCutText()
    {
        var h = new Harness(g => g.Name.Width = 30, KumikoTooltipMode.WhenTruncated);

        h.HoverAndSettle(1);
        Assert.True(h.Visible); // "N01" needs 24 px, the cell has 14

        h.HoverCell(1, 150);
        h.Settle();
        Assert.False(h.Visible); // the Age column's "21" fits
    }

    [Fact]
    public void WhenTruncated_DoesNotShowForTextThatFits()
    {
        var h = new Harness(cell: KumikoTooltipMode.WhenTruncated);

        h.HoverAndSettle(1);

        Assert.False(h.Visible);
    }

    [Fact]
    public void WhenTruncated_WrappedText_ShowsWhenMoreLinesThanTheRowShows()
    {
        var h = new Harness(g =>
        {
            g.Name.TextWrap = KumikoTextWrap.Word;
            g.Items[1].Name = "alpha beta gamma delta epsilon zeta eta theta iota kappa";
            g.Items[2].Name = "alpha beta";
            g.Source.Refresh();
        }, KumikoTooltipMode.WhenTruncated);

        h.HoverAndSettle(1);
        Assert.True(h.Visible);
        Assert.StartsWith("alpha beta gamma", h.Text);

        h.HoverCell(2);
        h.Settle();
        Assert.False(h.Visible); // fits in two lines of a 36 px row? "alpha beta" is 80 px in a 104 px cell: one line
    }

    [Fact]
    public void ACustomRenderedCell_NeverQualifiesWhenTruncated_ButAlwaysShowsItsSelectorText()
    {
        var h = new Harness(g =>
        {
            g.City.CustomCellRenderer = new TextCellRenderer();
            g.City.Width = 20;
            g.City.TooltipSelector = item => "city of " + ((InputGrid.Item)item).Name;
        }, KumikoTooltipMode.WhenTruncated);

        h.HoverAndSettle(1, 205);
        Assert.False(h.Visible);

        h.Grid.City.TooltipMode = KumikoTooltipMode.Always;
        h.HoverCell(2, 205);
        h.Settle();
        Assert.Equal("city of N02", h.Text);
    }

    [Fact]
    public void TheSelector_ReplacesTheDisplayText_AndNullShowsNone()
    {
        var h = new Harness(g => g.Name.TooltipSelector = item => ((InputGrid.Item)item).Age == 21 ? null : "Hint for " + ((InputGrid.Item)item).Name);

        h.HoverAndSettle(2);
        Assert.Equal("Hint for N02", h.Text);

        h.HoverCell(1); // age 21
        h.Settle();
        Assert.False(h.Visible);
    }

    [Fact]
    public void WhenTruncated_WithASelector_ShowsTheSelectorTextOnlyForCutCells()
    {
        var h = new Harness(g =>
        {
            g.Name.Width = 30;
            g.City.TooltipSelector = _ => "city hint";
        }, KumikoTooltipMode.WhenTruncated);

        h.HoverAndSettle(1);
        Assert.False(h.Visible == false); // the Name cell is cut: shows "N01"
        Assert.Equal("N01", h.Text);

        h.HoverCell(1, 230); // the City column: its text fits, so no tooltip
        h.Settle();
        Assert.False(h.Visible);
    }

    [Fact]
    public void AColumnsModeOverridesTheGrids_BothWays()
    {
        var h = new Harness(g =>
        {
            g.Name.TooltipMode = KumikoTooltipMode.Never;
            g.Age.TooltipMode = KumikoTooltipMode.Always;
        }, KumikoTooltipMode.Never);

        h.HoverCell(1, 10);
        Assert.Empty(h.TimerRequests); // Name: never

        h.HoverCell(1, 130);
        Assert.Equal(new[] { 600 }, h.TimerRequests); // Age: always, though the grid says never
    }

    [Fact]
    public void ANeverColumn_UnderAnAlwaysGrid_ShowsNothing()
    {
        var h = new Harness(g => g.Name.TooltipMode = KumikoTooltipMode.Never);

        h.HoverCell(1, 10);

        Assert.Empty(h.TimerRequests);
    }

    [Fact]
    public void AnEmptyCell_ShowsNoTooltip()
    {
        var h = new Harness(g => { g.Items[1].City = ""; g.Source.Refresh(); });

        h.HoverAndSettle(1, 230);

        Assert.False(h.Visible);
    }

    // ── Headers ──

    [Fact]
    public void HeaderAlways_ShowsTheHeaderTooltipText_ElseTheHeader()
    {
        var h = new Harness(g => g.Age.HeaderTooltip = "Net of returns", header: KumikoTooltipMode.Always);

        h.HoverHeader(130);
        h.Settle();
        Assert.Equal("Net of returns", h.Text);

        h.HoverHeader(10);
        h.Settle();
        Assert.Equal("Name", h.Text);
    }

    [Fact]
    public void HeaderWhenTruncated_ShowsOnlyForACutHeader()
    {
        var h = new Harness(g => g.Name.Width = 40, header: KumikoTooltipMode.WhenTruncated);

        h.HoverHeader(10);
        h.Settle();
        Assert.True(h.Visible); // "Name" is 32 px, the header has 40 - 2 padding

        h.HoverHeader(150); // the Age header: "Age" fits
        h.Settle();
        Assert.False(h.Visible);
    }

    [Fact]
    public void HeaderWhenTruncated_AccountsForTheSortGlyph()
    {
        var h = new Harness(g => g.Name.Width = 70, header: KumikoTooltipMode.WhenTruncated);
        h.HoverHeader(10);
        h.Settle();
        Assert.False(h.Visible);

        h.Grid.Name.SortDirection = KumikoSortDirection.Ascending; // the arrow takes 12 px of the header
        h.Grid.Render();
        h.HoverHeader(150); // another header, then back: a target that showed nothing is not asked again under a still pointer
        h.HoverHeader(12);
        h.Settle();
        Assert.True(h.Visible);
    }

    [Fact]
    public void HeaderModeNever_ShowsNoHeaderTooltip_WhateverTheCellMode()
    {
        var h = new Harness(g => g.Age.HeaderTooltip = "x");

        h.HoverHeader(130);

        Assert.Empty(h.TimerRequests);
    }

    // ── TooltipOpening ──

    [Fact]
    public void TooltipOpening_ReportsTheTarget_AndCanReplaceTheText()
    {
        var h = new Harness();
        KumikoTooltipOpeningEventArgs? seen = null;
        h.Input.TooltipOpening += (_, e) => { seen = e; e.Text = "custom"; };

        h.HoverAndSettle(3, 130);

        Assert.NotNull(seen);
        Assert.Equal(HitRegion.Cell, seen!.Region);
        Assert.Equal(3, seen.RowIndex);
        Assert.Same(h.Grid.Age, seen.Column);
        Assert.Same(h.Grid.Items[3], seen.DataItem);
        Assert.Equal("custom", h.Text);
    }

    [Fact]
    public void TooltipOpening_ForAHeader_HasNoRowAndNoItem()
    {
        var h = new Harness(header: KumikoTooltipMode.Always);
        KumikoTooltipOpeningEventArgs? seen = null;
        h.Input.TooltipOpening += (_, e) => seen = e;

        h.HoverHeader(10);
        h.Settle();

        Assert.Equal(HitRegion.HeaderCell, seen!.Region);
        Assert.Equal(-1, seen.RowIndex);
        Assert.Null(seen.DataItem);
        Assert.Equal("Name", seen.Text);
    }

    [Fact]
    public void TooltipOpening_Cancel_ShowsNothing()
    {
        var h = new Harness();
        h.Input.TooltipOpening += (_, e) => e.Cancel = true;

        h.HoverAndSettle(1);

        Assert.False(h.Visible);
    }

    [Fact]
    public void TooltipOpening_EmptyText_ShowsNothing()
    {
        var h = new Harness();
        h.Input.TooltipOpening += (_, e) => e.Text = "";

        h.HoverAndSettle(1);

        Assert.False(h.Visible);
    }

    [Fact]
    public void TooltipOpening_IsNotRaisedWhenThereIsNothingToShow()
    {
        var h = new Harness(cell: KumikoTooltipMode.WhenTruncated);
        int raised = 0;
        h.Input.TooltipOpening += (_, _) => raised++;

        h.HoverAndSettle(1); // fits

        Assert.Equal(0, raised);
    }

    // ── Drawing and placement ──

    [Fact]
    public void TheTooltip_IsDrawnWithTheStyleColors_AfterTheCells()
    {
        var h = new Harness(g =>
        {
            g.Style.TooltipBackgroundColor = new KumikoColor(1, 2, 3);
            g.Style.TooltipTextColor = new KumikoColor(250, 251, 252);
        });
        h.HoverAndSettle(1);

        var ctx = h.Grid.RenderRecorded();

        var back = ctx.Ops.Last(o => o.Kind == DrawOpKind.FillRoundRect);
        Assert.Equal(new KumikoColor(1, 2, 3), back.Color);
        var text = ctx.Ops.Last(o => o.IsText && o.Text == "N01");
        Assert.Equal(new KumikoColor(250, 251, 252), text.Color);
        Assert.True(ctx.Ops.LastIndexOf(back) > ctx.Ops.FindLastIndex(o => o.Kind == DrawOpKind.Line)); // over the grid
        Assert.True(back.Rect.Contains(text.Rect.X + 1, text.Rect.Y + 1));
    }

    [Fact]
    public void ThePlacement_IsBelowThePointer()
    {
        var h = new Harness();
        float y = h.Grid.RowY(1);
        h.HoverAndSettle(1, 20);

        Assert.True(h.Bounds.Y > y);
        Assert.Equal(20, h.Bounds.X, 1);
    }

    [Fact]
    public void ThePlacement_IsClampedToTheViewport_AtTheRightEdge()
    {
        var h = new Harness(g => g.City.TooltipSelector = _ => "A fairly long department name here");
        float x = InputGrid.ViewportWidth - 40; // in the City column

        h.Grid.Hover(x, h.Grid.RowY(1));
        h.Settle();

        Assert.True(h.Visible);
        Assert.True(h.Bounds.Width > 40f);
        Assert.True(h.Bounds.Right <= InputGrid.ViewportWidth + 0.01f);
        Assert.True(h.Bounds.X >= 0);
    }

    [Fact]
    public void ThePlacement_FlipsAbove_AtTheBottomEdge()
    {
        var h = new Harness(configure: null);
        var g = h.Grid;
        float y = g.RowY(5);
        h.Grid.Hover(10, y);
        h.Settle();
        Assert.True(h.Visible);

        // Viewport 256 tall, row 5 at y=238: a tooltip about 24 tall does not fit below
        Assert.True(h.Bounds.Bottom <= 256f + 0.01f);
        Assert.True(h.Bounds.Y < y);
    }

    [Fact]
    public void LongText_WrapsWithinTheMaxWidth()
    {
        string longText = string.Join(" ", Enumerable.Repeat("word", 60));
        var h = new Harness(g => g.Name.TooltipSelector = _ => longText);
        h.Grid.Style.TooltipMaxWidth = 150;

        h.HoverAndSettle(1);

        Assert.True(h.Bounds.Width <= 150f + 0.01f);
        Assert.True(h.Bounds.Height > 40f);
    }

    [Fact]
    public void TheMaxWidth_IsNeverMoreThanTheViewport()
    {
        string longText = string.Join(" ", Enumerable.Repeat("word", 60));
        var h = new Harness(g => g.Name.TooltipSelector = _ => longText);
        h.Grid.Style.TooltipMaxWidth = 5000;

        h.HoverAndSettle(1);

        Assert.True(h.Bounds.Width <= InputGrid.ViewportWidth);
    }

    // ── Touch ──

    [Fact]
    public void LongPress_ShowsTheTooltipInsteadOfTheContextMenu_AndTheReleaseHidesIt()
    {
        var h = new Harness(g => g.Input.ShowTooltipOnLongPress = true);
        int context = 0;
        h.Input.ContextRequested += (_, _) => context++;
        float y = h.Grid.RowY(2);

        h.Grid.Pointer(InputAction.Pressed, 10, y, deviceType: KumikoPointerDeviceType.Touch);
        h.Grid.Pointer(InputAction.LongPress, 10, y, deviceType: KumikoPointerDeviceType.Touch);
        h.Grid.Render();

        Assert.Equal(0, context);
        Assert.True(h.Visible);
        Assert.Equal("N02", h.Text);

        h.Grid.Pointer(InputAction.Released, 10, y, deviceType: KumikoPointerDeviceType.Touch);
        Assert.False(h.Visible);
        Assert.Equal(0, context);
    }

    [Fact]
    public void LongPress_ByDefault_IsStillTheContextMenu()
    {
        var h = new Harness();
        int context = 0;
        h.Input.ContextRequested += (_, _) => context++;
        float y = h.Grid.RowY(2);

        h.Grid.Pointer(InputAction.Pressed, 10, y, deviceType: KumikoPointerDeviceType.Touch);
        h.Grid.Pointer(InputAction.LongPress, 10, y, deviceType: KumikoPointerDeviceType.Touch);
        h.Grid.Render();

        Assert.Equal(1, context);
        Assert.False(h.Visible);
    }

    [Fact]
    public void LongPress_OnACellWithNoTooltipMode_StaysTheContextMenu()
    {
        var h = new Harness(g => g.Input.ShowTooltipOnLongPress = true, cell: KumikoTooltipMode.Never);
        int context = 0;
        h.Input.ContextRequested += (_, _) => context++;
        float y = h.Grid.RowY(2);

        h.Grid.Pointer(InputAction.Pressed, 10, y, deviceType: KumikoPointerDeviceType.Touch);
        h.Grid.Pointer(InputAction.LongPress, 10, y, deviceType: KumikoPointerDeviceType.Touch);

        Assert.Equal(1, context);
    }

    [Fact]
    public void LongPress_OnAHeader_ShowsTheHeaderTooltip()
    {
        var h = new Harness(g => g.Input.ShowTooltipOnLongPress = true, header: KumikoTooltipMode.Always);

        h.Grid.Pointer(InputAction.Pressed, 160, InputGrid.HeaderY, deviceType: KumikoPointerDeviceType.Touch);
        h.Grid.Pointer(InputAction.LongPress, 160, InputGrid.HeaderY, deviceType: KumikoPointerDeviceType.Touch);
        h.Grid.Render();

        Assert.Equal("Age", h.Text);
    }

    // ── Theming ──

    [Theory]
    [InlineData(KumikoThemeMode.Light)]
    [InlineData(KumikoThemeMode.Dark)]
    [InlineData(KumikoThemeMode.HighContrast)]
    public void EveryTheme_HasReadableTooltipColors(KumikoThemeMode mode)
    {
        var style = KumikoTheme.Create(mode);

        Assert.True(KumikoThemeTokens.ContrastRatio(style.TooltipTextColor, style.TooltipBackgroundColor) >= 4.5);
        Assert.True(style.TooltipMaxWidth > 0);
        Assert.True(style.TooltipFont.Size > 0);
    }

    [Fact]
    public void ADarkTheme_TooltipDiffersFromTheGridBackground()
    {
        var style = KumikoTheme.Create(KumikoThemeMode.Dark);

        Assert.NotEqual(style.BackgroundColor, style.TooltipBackgroundColor);
    }
}
