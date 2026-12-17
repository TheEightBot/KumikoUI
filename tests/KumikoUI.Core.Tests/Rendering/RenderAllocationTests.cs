using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Rendering;

// Runs alone: other tests change shared state (the accessor registry, the current culture) that rightly
// invalidates the cell text cache, which would show up here as allocation in the measured frames.
[CollectionDefinition(nameof(RenderAllocationCollection), DisableParallelization = true)]
public sealed class RenderAllocationCollection;

/// <summary>
/// The steady-state render loop allocates nothing (#68): once warm-up frames have filled the paint cache and the
/// display text cache, drawing the same data again allocates 0 bytes on the rendering thread, for a bare grid and
/// for one using every feature that draws per frame.
/// </summary>
/// <remarks>
/// Measured with <see cref="GC.GetAllocatedBytesForCurrentThread"/>, which counts only this thread's allocations,
/// so tests running in parallel do not disturb it. The warm-up frames also absorb one-time costs (JIT, type
/// initialization, the caches' first fill); tiered recompilation happens on a background thread and allocates
/// nothing here. The expected value is exactly 0.
/// </remarks>
[Collection(nameof(RenderAllocationCollection))]
public class RenderAllocationTests
{
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 100;
    private const int VisibleRows = 30;
    private const int VisibleColumns = 10;
    private const float ColumnWidth = 110f;

    public sealed class Row
    {
        public string Name { get; set; } = "";
        public int Quantity { get; set; }
        public decimal Price { get; set; }
        public double Ratio { get; set; }
        public DateTime Date { get; set; }
        public bool? Active { get; set; }
        public string City { get; set; } = "";
        public long Code { get; set; }
        public float Score { get; set; }
        public string Notes { get; set; } = "";
    }

    private sealed record Grid(KumikoRenderer Renderer, KumikoSource Source, ScrollState Scroll,
        KumikoSelectionModel Selection, KumikoStyle Style)
    {
        public void Render(IDrawingContext ctx) => Renderer.Render(ctx, Source, Scroll, Selection, Style);
    }

    [Fact]
    public void SteadyState_PlainGrid_AllocatesNothing()
    {
        var grid = CreateGrid(featured: false);

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_Tree_AllocatesNothing()
    {
        // A tree (#470): indentation, chevrons and a filter that keeps ancestors.
        var grid = CreateGrid(featured: false);
        var children = new Dictionary<object, Row[]>(ReferenceEqualityComparer.Instance);
        var roots = Enumerable.Range(0, 50).Select(i => new Row { Name = $"R{i}", Quantity = i }).ToList();
        foreach (var root in roots)
            children[root] = Enumerable.Range(0, 5).Select(i => new Row { Name = $"{root.Name}.{i}", Quantity = i }).ToArray();
        grid.Source.TreeExpandedByDefault = true;
        grid.Source.HierarchyBinding = KumikoUI.Core.Hierarchy.KumikoHierarchyBinding.FromChildren(i => children.GetValueOrDefault(i));
        grid.Source.SetItems(roots);
        grid.Source.SetFilter(i => ((Row)i).Quantity < 3);

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_VisibleTooltip_AllocatesNothing()
    {
        // A tooltip (#344) is laid out once when it opens; every frame after only draws it.
        var grid = CreateGrid(featured: false);
        var input = new KumikoUI.Core.Input.KumikoInputController { CellTooltipMode = KumikoUI.Core.Input.KumikoTooltipMode.Always };
        grid.Renderer.InputController = input;
        grid.Render(new NoOpDrawingContext());
        input.HandlePointer(new KumikoUI.Core.Input.KumikoPointerEventArgs
        {
            X = 40, Y = 60, Action = KumikoUI.Core.Input.InputAction.Hover, Button = KumikoUI.Core.Input.PointerButton.None,
        }, grid.Scroll, grid.Selection, grid.Style, grid.Source);
        input.TooltipTimerElapsed();
        grid.Render(new NoOpDrawingContext());
        Assert.True(input.Tooltip.IsVisible);

        Assert.Equal(0, MeasureSteadyState(grid.Render));
        Assert.True(input.Tooltip.IsVisible);
    }

    [Fact]
    public void SteadyState_CellAndRowBorders_AllocateNothing()
    {
        // Borders (#400) are queued in a reused buffer and flushed after the grid lines
        var grid = CreateGrid(featured: false);
        var cellBorder = new KumikoCellStyle { BorderColor = new KumikoColor(200, 10, 10), BorderWidth = 2 };
        var rowBorder = new KumikoRowStyle { BorderColor = new KumikoColor(10, 10, 200), BorderSides = KumikoBorderSides.Bottom };
        grid.Style.CellStyleResolver = (item, col) => col.PropertyName == "Name" ? cellBorder : null;
        grid.Style.RowStyleResolver = item => ((Row)item).Quantity % 2 == 0 ? rowBorder : null;
        grid.Source.Columns[1].HeaderCellStyle = new KumikoCellStyle { BorderColor = new KumikoColor(0, 120, 0) };

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_HyperlinkColumn_AllocatesNothing()
    {
        // The link renderer remembers where each cell's text is in a reused table (#375)
        var grid = CreateGrid(featured: false);
        grid.Source.Columns[0].ColumnType = KumikoColumnType.Hyperlink;
        grid.Source.Columns[6].ColumnType = KumikoColumnType.Hyperlink;

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_SparklineColumns_AllocateNothing()
    {
        // Arrays and lists are read by index into a reused buffer, and the points go into a reused array (#401)
        var grid = CreateGrid(featured: false);
        var array = Enumerable.Range(0, 40).Select(i => Math.Sin(i / 3.0)).ToArray();
        var list = array.ToList();
        var kinds = new[] { KumikoSparklineKind.Line, KumikoSparklineKind.Column, KumikoSparklineKind.WinLoss };
        for (int i = 0; i < 3; i++)
        {
            var column = grid.Source.Columns[i];
            column.ColumnType = KumikoColumnType.Sparkline;
            column.SparklineKind = kinds[i];
            column.SparklineShowMarkers = true;
            column.ValueAccessor = i == 1 ? _ => list : _ => array;
        }

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_EveryConditionalFormattingRule_AllocatesNothing()
    {
        // Rules (#369) read the value and text from the display text cache and the range from the column: nothing is
        // allocated per cell, whatever the kind of rule
        var grid = CreateGrid(featured: false);
        var columns = grid.Source.Columns;
        var quantity = columns.First(c => c.PropertyName == "Quantity");
        var price = columns.First(c => c.PropertyName == "Price");
        var ratio = columns.First(c => c.PropertyName == "Ratio");
        var name = columns.First(c => c.PropertyName == "Name");

        quantity.FormatRules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.Greater, Value = "10", Style = new KumikoCellStyle { TextColor = new KumikoColor(200, 10, 10), BorderColor = new KumikoColor(0, 0, 0) } });
        quantity.FormatRules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.Between, Value = 2, Value2 = 5, ApplyToRow = true, Style = new KumikoCellStyle { BackgroundColor = new KumikoColor(250, 240, 200) } });
        name.FormatRules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.StartsWith, Value = "R", Style = new KumikoCellStyle { Font = new KumikoFont("Default", 14, bold: true) } });
        price.FormatRules.Add(new KumikoColorScaleRule { MidColor = new KumikoColor(255, 235, 132) });
        ratio.FormatRules.Add(new KumikoDataBarRule());
        ratio.FormatRules.Add(new KumikoIconSetRule());

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_ValueFlashes_AllocateNothing()
    {
        // Flashing cells (#399): a frame with flashes running looks each cell up in a fixed array, and a frame without
        // any pays one check per cell
        var grid = CreateGrid(featured: false, notifying: true);
        foreach (var column in grid.Source.Columns.Where(c => c.PropertyName == nameof(NotifyingRow.Quantity)))
            column.ValueFlash = KumikoUI.Core.Models.KumikoValueFlashMode.UpDown;
        var input = new KumikoUI.Core.Input.KumikoInputController { AnimationsEnabled = true };
        grid.Renderer.InputController = input;
        Assert.Equal(0, MeasureSteadyState(grid.Render)); // flashing columns, nothing flashing

        for (int row = 0; row < 20; row++)
            ((NotifyingRow)grid.Source.GetItem(row)).Quantity += row % 2 == 0 ? 1000 : -1000;
        grid.Render(new NoOpDrawingContext());
        Assert.True(input.Animations.FlashCount > 0);

        Assert.Equal(0, MeasureSteadyState(grid.Render));
        Assert.True(input.Animations.FlashCount > 0);
    }

    [Fact]
    public void SteadyState_EmptyView_AllocatesNothing()
    {
        // The empty view (#326): no items, then every row filtered out, then drawn through a custom renderer.
        var grid = CreateGrid(featured: false);
        grid.Source.SetItems(new List<Row>());
        Assert.Equal(0, MeasureSteadyState(grid.Render));

        grid.Source.SetItems(Enumerable.Range(0, 50).Select(i => new Row { Name = $"R{i}" }).ToList());
        grid.Source.SetFilter(_ => false);
        Assert.Equal(0, grid.Source.RowCount);
        Assert.Equal(0, MeasureSteadyState(grid.Render));

        grid.Renderer.EmptyViewText = "Nothing matches";
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SteadyState_PinnedTopAndBottomWithFrozenRows_AllocatesNothing(bool autoHeight)
    {
        // Pinned and frozen rows at both ends (#356), a selector, and the current cell in a pinned row.
        var grid = CreateGrid(featured: false);
        if (autoHeight) grid.Style.RowHeightMode = KumikoRowHeightMode.Auto;
        var items = Enumerable.Range(0, 10).Select(grid.Source.GetItem).ToArray();
        grid.Source.PinnedItemSelector = o => ReferenceEquals(o, items[7]) ? KumikoPinPosition.Bottom : KumikoPinPosition.None;
        grid.Source.SetPinnedItems(new[] { items[4], items[9] }, new[] { items[2] });
        grid.Source.FrozenRowCount = 1;
        grid.Source.FrozenBottomRowCount = 1;
        grid.Selection.CurrentCell = new CellPosition(0, 0);
        grid.Scroll.OffsetY = 40;

        Assert.Equal(0, MeasureSteadyState(grid.Render));
        Assert.Equal((3, 3), (grid.Source.FixedTopRowCount, grid.Source.FixedBottomRowCount));
    }

    [Theory]
    [InlineData(KumikoRowDetailsHeightMode.Fixed, false)]
    [InlineData(KumikoRowDetailsHeightMode.Auto, false)]
    [InlineData(KumikoRowDetailsHeightMode.Auto, true)]
    public void SteadyState_OpenRowDetails_AllocateNothing(KumikoRowDetailsHeightMode mode, bool featured)
    {
        // The built-in field list and the chevron column (#341), with a frozen and a scrolling row open.
        var grid = CreateGrid(featured);
        var columns = grid.Source.Columns.ToList();
        grid.Source.SetColumns(columns.Prepend(new KumikoRowDetailsColumn()));
        grid.Source.RowDetails.Renderer = new KumikoFieldListRowDetails { Columns = columns, FieldColumns = 2 };
        grid.Source.RowDetails.HeightMode = mode;
        grid.Source.FrozenRowCount = 1;
        foreach (int row in new[] { 0, 1, 2, 4 }) grid.Source.RowDetails.Toggle(row);
        Assert.True(grid.Source.RowDetails.ExpandedCount > 0);

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Theory]
    [InlineData(800f)]
    [InlineData(400f)]
    public void SteadyState_Pager_AllocatesNothing(float width)
    {
        // The pager below the rows (#345), wide and compact, on a middle page; then with the keyboard on it.
        var grid = CreateGrid(featured: false);
        grid.Scroll.ViewportWidth = width;
        grid.Source.SetItems(Enumerable.Range(0, 1000).Select(i => new Row { Name = $"R{i}" }).ToList());
        grid.Source.Paging.PageSize = 25;
        grid.Source.Paging.GoToPage(20);
        Assert.Equal(0, MeasureSteadyState(grid.Render));

        grid.Source.Paging.Component.IsFocused = true;
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_ResizedRows_AllocateNothing()
    {
        var grid = CreateGrid(featured: false); // #403
        grid.Style.AllowRowResize = true;
        grid.Source.SetRowHeight(grid.Source.GetItem(1), 60);
        grid.Source.SetRowHeight(grid.Source.GetItem(3), 25);

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_LoadingPage_AllocatesNothing()
    {
        var grid = CreateGrid(featured: false);
        grid.Source.Remote.Scheduler = static (callback, state) => callback(state);
        grid.Source.Paging.PageSize = 25;
        grid.Source.RemoteSource = new KumikoRemoteSource(KumikoRemoteCapabilities.TotalCount,
            (_, _) => new TaskCompletionSource<KumikoRemoteResult>().Task);
        Assert.True(grid.Source.Paging.IsLoading);

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    private sealed class SilentVirtualSource : IKumikoVirtualSource
    {
        public Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken) => Task.FromResult(2_000_000);

        // Rows up to 1000 load, the others never do
        public Task<IReadOnlyList<object>> GetRangeAsync(int start, int count, KumikoQuery query, CancellationToken cancellationToken) =>
            start >= 1000
                ? new TaskCompletionSource<IReadOnlyList<object>>().Task
                : Task.FromResult<IReadOnlyList<object>>(Enumerable.Range(start, count).Select(i => new Row { Name = $"R{i}" }).ToArray());
    }

    [Fact]
    public void SteadyState_VirtualRows_AllocateNothing()
    {
        // Rows of a virtual source (#360): placeholders on screen, loaded rows, and both.
        SynchronizationContext.SetSynchronizationContext(null);
        var grid = CreateGrid(featured: false);
        grid.Source.VirtualSource = new SilentVirtualSource();
        grid.Source.FrozenRowCount = 1;
        MeasureSteadyState(grid.Render);
        Assert.True(grid.Source.IsRowLoaded(1));
        Assert.Equal(0, MeasureSteadyState(grid.Render));

        foreach (int row in new[] { 997, 50_000 })
        {
            grid.Scroll.OffsetY = row * grid.Style.RowHeight;
            Assert.Equal(0, MeasureSteadyState(grid.Render));
            Assert.False(grid.Source.IsRowLoaded(row + 5));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SteadyState_SkeletonRows_AllocateNothing(bool firstLoad)
    {
        // Pulsing skeletons (#390): instead of every row during the first load, and of a virtual source's unloaded rows.
        SynchronizationContext.SetSynchronizationContext(null);
        var grid = CreateGrid(featured: false);
        grid.Source.ShowSkeletonRows = true;
        grid.Source.IsLoading = true;
        if (firstLoad) grid.Source.SetItems(Array.Empty<object>());
        else grid.Source.VirtualSource = new SilentVirtualSource();
        long clock = 0;
        grid.Renderer.BusyClock = () => clock;
        void Frame(IDrawingContext ctx)
        {
            clock += 100;
            grid.Render(ctx);
        }
        MeasureSteadyState(Frame);
        if (!firstLoad) grid.Scroll.OffsetY = 50_000 * grid.Style.RowHeight;
        Assert.Equal(0, MeasureSteadyState(Frame));
        Assert.True(grid.Renderer.IsSkeletonAnimating);
    }

    private sealed class BadgeGroupHeaderRenderer : IGroupHeaderRenderer
    {
        private readonly KumikoPaint _badge = new() { Color = new KumikoColor(30, 120, 220) };
        private readonly TextGroupHeaderRenderer _text = new();

        public void Render(IDrawingContext ctx, in GroupHeaderRenderContext context)
        {
            var bounds = context.Bounds;
            ctx.FillRoundRect(new KumikoRect(bounds.Right - 40f, bounds.Y + 8f, 36f, bounds.Height - 16f), 6f, _badge);
            ctx.DrawTextInRect(context.CountText, bounds, context.Paints.GroupHeaderCount,
                KumikoTextAlignment.Right, KumikoVerticalAlignment.Center);
            if (context.IsPinned) ctx.DrawLine(bounds.X, bounds.Bottom, bounds.Right, bounds.Bottom, context.Paints.GroupHeaderText);
            _text.Render(ctx, in context);
        }
    }

    [Fact]
    public void SteadyState_CustomGroupHeaderRenderer_AllocatesNothing()
    {
        // A grid-wide renderer, then one on the group level too (#332), with a scrolled grid so a sticky header is
        // drawn over the rows: neither the context nor the renderer allocates.
        var grid = CreateGrid(featured: true);
        grid.Style.StickyGroupHeaders = true;
        grid.Scroll.OffsetY = 300;
        grid.Renderer.GroupHeaderRenderer = new BadgeGroupHeaderRenderer();
        Assert.Equal(0, MeasureSteadyState(grid.Render));

        grid.Source.GroupDescriptions[0].CustomHeaderRenderer = new BadgeGroupHeaderRenderer();
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_GridUsingEveryPerFrameFeature_AllocatesNothing()
    {
        var grid = CreateGrid(featured: true);

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_ReadOnlyCellStyle_AllocatesNothing()
    {
        // Every other row locked by a per-cell rule and drawn in the read-only style (#358).
        var grid = CreateGrid(featured: true);
        var edit = new KumikoUI.Core.Editing.EditSession { CellReadOnlyResolver = static (item, _) => ((Row)item).Code % 2 == 0 };
        grid.Style.ReadOnlyCellStyle = new KumikoCellStyle { TextColor = KumikoColor.Gray };

        Assert.Equal(0, MeasureSteadyState(ctx =>
            grid.Renderer.Render(ctx, grid.Source, grid.Scroll, grid.Selection, grid.Style, editSession: edit)));
    }

    [Fact]
    public void SteadyState_RowBeingEdited_AllocatesNothing()
    {
        // The bar of the edited row, and the message of a refused row at its cell (#351).
        var grid = CreateGrid(featured: true);
        var edit = new KumikoUI.Core.Editing.EditSession { EditCommitUnit = KumikoUI.Core.Editing.KumikoEditCommitUnit.Row };
        edit.RowValidating += (_, e) => e.Result = KumikoUI.Core.Editing.CellValidationResult.Error("no");
        int column = grid.Source.Columns.ToList().FindIndex(c => c.ColumnType == KumikoColumnType.Boolean);
        int row = Enumerable.Range(0, 50).First(r => !grid.Source.IsNonDataRow(r));
        edit.ToggleBooleanCell(row, column, grid.Source.Columns[column], grid.Source);
        Assert.True(edit.IsRowEditing);
        Assert.False(edit.CommitRowEdit(grid.Source));

        Assert.Equal(0, MeasureSteadyState(ctx =>
            grid.Renderer.Render(ctx, grid.Source, grid.Scroll, grid.Selection, grid.Style, editSession: edit)));
    }

    [Theory]
    [InlineData(KumikoNewRowPosition.Top, false)]
    [InlineData(KumikoNewRowPosition.Top, true)]
    [InlineData(KumikoNewRowPosition.Bottom, false)]
    [InlineData(KumikoNewRowPosition.Bottom, true)]
    public void SteadyState_NewItemRow_AllocatesNothing(KumikoNewRowPosition position, bool pending)
    {
        // The placeholder, and the cells of the item being added (#348).
        var grid = CreateGrid(featured: false);
        grid.Source.NewRowPosition = position;
        grid.Source.SetItems(new List<object> { grid.Source.GetItem(0), grid.Source.GetItem(1) });
        var edit = new KumikoUI.Core.Editing.EditSession();
        var item = grid.Source.GetItem(0);
        edit.AddingNewItem += (_, e) => e.NewItem = item;
        Assert.Equal(pending, pending && edit.BeginAddNew(grid.Source));

        Assert.Equal(0, MeasureSteadyState(ctx =>
            grid.Renderer.Render(ctx, grid.Source, grid.Scroll, grid.Selection, grid.Style, editSession: edit)));
    }

    private sealed class BarSummaryRenderer : ISummaryCellRenderer
    {
        private readonly KumikoPaint _bar = new() { Color = new KumikoColor(200, 0, 0) };

        public void Render(IDrawingContext ctx, in SummaryCellRenderContext context)
        {
            ctx.FillRect(new KumikoRect(context.Bounds.X, context.Bounds.Y, context.Bounds.Width / 2, 4), _bar);
            ctx.DrawTextInRect(context.DisplayText, context.Bounds, context.TextPaint, context.TextAlignment,
                KumikoVerticalAlignment.Center);
        }
    }

    [Fact]
    public void SteadyState_CustomSummaryCellRenderers_AllocateNothing()
    {
        // Table (top and bottom) and group summary cells drawn through the grid-wide renderer and a per-summary one (#334).
        var grid = CreateGrid(featured: true);
        grid.Renderer.SummaryCellRenderer = new BarSummaryRenderer();
        grid.Source.TableSummaryRows[0].Columns[0].CustomCellRenderer = new BarSummaryRenderer();

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_CustomHeaderRenderer_AllocatesNothingInAllThreePanes()
    {
        // A custom header renderer (#333) on a left-frozen, a scrolling and a right-frozen column, one more through the
        // grid-wide renderer, and a dragged header ghost drawn through it: none of it allocates per frame.
        var grid = CreateGrid(featured: true);
        var renderer = new MarkerHeaderRenderer();
        grid.Source.Columns[0].CustomHeaderRenderer = renderer;
        grid.Source.Columns[4].CustomHeaderRenderer = renderer;
        grid.Source.Columns[9].CustomHeaderRenderer = renderer;
        grid.Renderer.HeaderCellRenderer = renderer;
        grid.Render(new NoOpDrawingContext());
        Assert.True(renderer.Renders > 0);

        Assert.Equal(0, MeasureSteadyState(grid.Render));
        Assert.Equal(0, MeasureSteadyState(ctx => grid.Renderer.Render(ctx, grid.Source, grid.Scroll, grid.Selection,
            grid.Style, dragColumnIndex: 4, dragColumnScreenX: 300)));
    }

    /// <summary>A header renderer that draws a marker and its header text, with paints it creates once.</summary>
    private sealed class MarkerHeaderRenderer : IHeaderCellRenderer
    {
        private readonly KumikoPaint _marker = new() { Color = new KumikoColor(200, 40, 40) };
        public int Renders { get; private set; }

        public void Render(IDrawingContext ctx, in HeaderCellRenderContext context)
        {
            Renders++;
            var b = context.Bounds;
            ctx.FillRect(new KumikoRect(b.X, b.Y + 8, 4, 4), _marker);
            ctx.DrawTextInRect(context.Column.Header, new KumikoRect(b.X + 8, b.Y, Math.Max(0, b.Width - 8), b.Height),
                context.TextPaint, context.TextAlignment, KumikoVerticalAlignment.Center);
        }

        public float? MeasureWidth(IDrawingContext ctx, in HeaderCellRenderContext context) => 60f;
    }

    [Fact]
    public void SteadyState_RowDragGhostAndDropIndicator_AllocateNothing()
    {
        // A row drag redraws every frame (pointer moves, edge autoscroll): the ghost's texts are read once per drag.
        var grid = CreateGrid(featured: false);
        int frame = 0;

        Assert.Equal(0, MeasureSteadyState(ctx =>
        {
            float ghostTop = frame++ % 2 == 0 ? 200 : 260;
            grid.Renderer.Render(ctx, grid.Source, grid.Scroll, grid.Selection, grid.Style,
                dragRowIndex: 3, dragRowScreenY: ghostTop);
        }));
    }

    [Fact]
    public void SteadyState_HoverAndPressedFeedback_AllocateNothing()
    {
        // A connected controller with a hovered header and a pressed check box (#101): the overlays and the pointer
        // passed to the cell renderer draw from values captured per frame.
        var grid = CreateGrid(featured: true);
        var input = new KumikoUI.Core.Input.KumikoInputController();
        grid.Renderer.InputController = input;
        grid.Render(new NoOpDrawingContext());
        void Pointer(KumikoUI.Core.Input.InputAction action, float x, float y) =>
            input.HandlePointer(new KumikoUI.Core.Input.KumikoPointerEventArgs { Action = action, X = x, Y = y },
                grid.Scroll, grid.Selection, grid.Style, grid.Source);
        Pointer(KumikoUI.Core.Input.InputAction.Hover, 60, grid.Style.GroupPanelHeight + 10);
        Assert.False(input.Feedback.Hover.IsNone);

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void FrozenDivider_HoveringAndDraggingIt_AllocateNothing()
    {
        // The line beside the frozen columns (#381): its hit test on every hover move, and its drag with the landing line
        var grid = CreateGrid(featured: false);
        grid.Source.Columns[0].FreezeMode = ColumnFreezeMode.Left;
        var input = new KumikoUI.Core.Input.KumikoInputController { AllowColumnFreezing = true };
        grid.Renderer.InputController = input;
        grid.Render(new NoOpDrawingContext());
        float line = grid.Source.Columns[0].Width, y = grid.Scroll.ViewportHeight / 2;
        KumikoUI.Core.Input.KumikoPointerEventArgs At(KumikoUI.Core.Input.InputAction action, float x) => new() { Action = action, X = x, Y = y };
        void Send(KumikoUI.Core.Input.KumikoPointerEventArgs e) => input.HandlePointer(e, grid.Scroll, grid.Selection, grid.Style, grid.Source);

        var on = At(KumikoUI.Core.Input.InputAction.Hover, line);
        var near = At(KumikoUI.Core.Input.InputAction.Hover, line + 1);
        Assert.Equal(0, MeasureSteadyState(_ => { Send(on); Send(near); }));
        Assert.Equal(KumikoUI.Core.Input.KumikoCursor.ResizeHorizontal, input.Cursor);

        Send(At(KumikoUI.Core.Input.InputAction.Pressed, line));
        var moved = At(KumikoUI.Core.Input.InputAction.Moved, line + 60);
        var back = At(KumikoUI.Core.Input.InputAction.Moved, line + 20);
        Send(moved);
        Assert.Equal(ColumnFreezeMode.Left, input.FrozenDividerDrag);
        Assert.Equal(0, MeasureSteadyState(ctx => { Send(moved); Send(back); grid.Render(ctx); }));
    }

    [Fact]
    public void Transitions_GroupSlideAndSelectionFade_AllocateNothingPerFrame()
    {
        // A group sliding open and the current row's highlight fading in (#101),
        // stepped by the frame loop between frames: neither the steps nor the frames allocate.
        var grid = CreateGrid(featured: true);
        var input = new KumikoUI.Core.Input.KumikoInputController { AnimationsEnabled = true };
        grid.Renderer.InputController = input;
        grid.Render(new NoOpDrawingContext());
        void Pointer(KumikoUI.Core.Input.InputAction action, float x, float y) =>
            input.HandlePointer(new KumikoUI.Core.Input.KumikoPointerEventArgs { Action = action, X = x, Y = y, TimestampMs = 1 },
                grid.Scroll, grid.Selection, grid.Style, grid.Source);

        float firstRowY = grid.Style.GroupPanelHeight + grid.Style.HeaderHeight + grid.Style.SummaryRowHeight + 10;
        Pointer(KumikoUI.Core.Input.InputAction.Pressed, 400, firstRowY); // the first group header: collapse it
        Pointer(KumikoUI.Core.Input.InputAction.Released, 400, firstRowY);
        Pointer(KumikoUI.Core.Input.InputAction.Pressed, 400, firstRowY); // and expand it again
        Pointer(KumikoUI.Core.Input.InputAction.Released, 400, firstRowY);
        grid.Selection.CurrentCell = new CellPosition(2, 1);
        Assert.True(input.Animations.IsGroupSliding);

        // The clock is held (0 ms steps), so every measured frame draws the transitions in progress
        Assert.Equal(0, MeasureSteadyState(ctx =>
        {
            input.UpdateAnimations(0);
            grid.Render(ctx);
        }));
        Assert.True(input.Animations.IsGroupSliding && input.Animations.IsSelectionFading);
    }

    [Fact]
    public void ScrollBars_FadingAndExpanded_AllocateNothingPerFrame()
    {
        // Both scroll bars (#316): the horizontal one fading out, the vertical one hovered (expanded over its track),
        // stepped by the frame loop between frames.
        var grid = CreateGrid(featured: true);
        grid.Scroll.ViewportWidth -= 300; // columns overflow too
        var input = new KumikoUI.Core.Input.KumikoInputController { AnimationsEnabled = true };
        grid.Renderer.InputController = input;
        grid.Render(new NoOpDrawingContext());
        grid.Scroll.OffsetX = 40;
        grid.Render(new NoOpDrawingContext()); // the horizontal bar shows
        input.UpdateAnimations(KumikoUI.Core.Input.InteractionAnimations.ScrollBarHoldMs + 50); // and starts fading
        input.HandlePointer(new KumikoUI.Core.Input.KumikoPointerEventArgs
        {
            Action = KumikoUI.Core.Input.InputAction.Hover, X = grid.Scroll.ViewportWidth - 3, Y = grid.Scroll.ViewportHeight / 2,
        }, grid.Scroll, grid.Selection, grid.Style, grid.Source);
        Assert.True(input.IsScrollBarExpanded(vertical: true));
        Assert.InRange(input.ScrollBarOpacity(vertical: false, grid.Style), 0.01f, 0.99f);

        // The clock is held (0 ms steps), so every measured frame draws the bars as they are
        Assert.Equal(0, MeasureSteadyState(ctx =>
        {
            input.UpdateAnimations(0);
            grid.Render(ctx);
        }));
    }

    [Fact]
    public void SteadyState_GridUsingEveryPerFrameFeature_WithAFontIconProvider_AllocatesNothing()
    {
        // Every glyph of the featured grid drawn as an icon font glyph (#119): the glyph strings are built once.
        var grid = CreateGrid(featured: true);
        grid.Style.IconProvider = KumikoFontIconProvider.CreateMaterialIcons();

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void TheBuiltInAndTheFontIconProviders_DrawEveryIcon_WithoutAllocating()
    {
        var icons = Enum.GetValues<KumikoIcon>();
        var paint = new KumikoPaint { Color = new KumikoColor(10, 20, 30), StrokeWidth = 1.5f };
        IKumikoIconProvider[] providers =
        {
            KumikoIconProvider.Default,
            KumikoFontIconProvider.CreateMaterialIcons(),
            new KumikoFontIconProvider("Partial").SetGlyph(KumikoIcon.Check, 0xE5CA), // the rest falls back
        };

        foreach (var provider in providers)
        {
            Assert.Equal(0, MeasureSteadyState(ctx =>
            {
                for (int i = 0; i < icons.Length; i++)
                    provider.DrawIcon(ctx, icons[i], new KumikoRect(i * 20f, 4, 16, 16), paint);
            }));
        }
    }

    [Fact]
    public void SteadyState_AGridWideSearch_HighlightsWithoutAllocating()
    {
        // A search active (#317): every visible searchable cell looks for the match, and the matching cells (in the
        // frozen, scrolling and right-frozen panes) draw a highlight, with the current cell on a match.
        var grid = CreateGrid(featured: true);
        grid.Source.SearchText = "o";
        grid.Selection.CurrentCell = new CellPosition(0, 0);

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_AnOpenSearchPanel_AllocatesNothing()
    {
        // The drawn search panel over a grid with a search: its box, the count text (composed when it changes, not
        // per frame) and its buttons.
        var grid = CreateGrid(featured: true);
        var input = new KumikoUI.Core.Input.KumikoInputController { SearchDebounceMs = 0 };
        grid.Source.SearchText = "Oslo";
        input.ShowSearchPanel(grid.Scroll, grid.Selection, grid.Style, grid.Source);
        input.FindNext(grid.Scroll, grid.Selection, grid.Style, grid.Source);

        Assert.Equal(0, MeasureSteadyState(ctx =>
            grid.Renderer.RenderFrame(ctx, grid.Source, grid.Scroll, grid.Selection, grid.Style, -1, 0, -1, 0,
                null, input.PopupManager)));
    }

    [Fact]
    public void SteadyState_TheFilterRow_AllocatesNothing()
    {
        // The filter row (#343) in all three panes: cells with and without a filter, a value list, a Boolean cell, a
        // column with its own operators, and an open editor.
        var grid = CreateGrid(featured: true);
        grid.Style.ShowFilterRow = true;
        var columns = grid.Source.Columns;
        columns[1].AllowedNumericFilterOperators = new[] { NumericFilterOperator.LessThan, NumericFilterOperator.GreaterThan };
        grid.Source.SetColumnFilter(columns[2], new FilterDescription(columns[2])
        {
            Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 12d },
        });
        grid.Source.SetColumnFilter(columns[5], new FilterDescription(columns[5])
        {
            SelectedValues = new HashSet<string> { grid.Source.FormatCellValue(true, columns[5]) },
        });
        grid.Source.SetColumnFilter(columns[6], new FilterDescription(columns[6]) { SelectedValues = new HashSet<string> { "Oslo", "Rome" } });
        Assert.Equal(0, MeasureSteadyState(grid.Render));

        var input = new KumikoUI.Core.Input.KumikoInputController();
        grid.Renderer.InputController = input;
        Assert.True(input.BeginFilterRowEdit(columns[0], grid.Scroll, grid.Selection, grid.Style, grid.Source));
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_TheFilterPanel_AllocatesNothing()
    {
        // The filter panel (#374): its summary is built once per change, and the button is measured every frame.
        var grid = CreateGrid(featured: true);
        grid.Style.FilterPanelVisibility = KumikoFilterPanelVisibility.WhenFiltered;
        var column = grid.Source.Columns[6];
        grid.Source.SetColumnFilter(column, new FilterDescription(column) { SelectedValues = new HashSet<string> { "Oslo", "Rome" } });
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SteadyState_TheAlwaysVisibleGroupPanel_AllocatesNothing(bool grouped)
    {
        var grid = CreateGrid(featured: false);
        grid.Style.ShowGroupPanel = true;
        if (grouped) grid.Source.SetGroupDescriptions([new GroupDescription(grid.Source.Columns[0].PropertyName), new GroupDescription(grid.Source.Columns[1].PropertyName)]);
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_AFocusedColumnHeader_AllocatesNothing()
    {
        var grid = CreateGrid(featured: false);
        var input = new KumikoUI.Core.Input.KumikoInputController();
        grid.Renderer.InputController = input;
        Assert.True(input.FocusColumnHeader(grid.Source.Columns[0], grid.Scroll, grid.Style, grid.Source)); // #370
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_AnAutomaticHeaderHeight_AllocatesNothing()
    {
        // The text itself is drawn through the context's layout cache (SkiaResourceCache); measuring is cached per column (#379).
        var grid = CreateGrid(featured: false);
        grid.Style.HeaderTextWrap = KumikoUI.Core.Rendering.KumikoTextWrap.Word;
        grid.Style.AutoHeaderHeight = true;
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_ThreeBandLevelsAcrossPanes_AllocatesNothing()
    {
        // Header bands (#346) over all three panes, one with its own style, and columns without a band.
        var grid = CreateGrid(featured: true);
        var columns = grid.Source.Columns;
        grid.Source.SetColumnBands(
        [
            new KumikoColumnBand { Key = "a", Header = "Everything" },
            new KumikoColumnBand { Key = "b", Header = "Some of it", ParentKey = "a", HeaderCellStyle = new KumikoCellStyle { TextColor = KumikoColor.Black, BackgroundColor = KumikoColor.White } },
            new KumikoColumnBand { Key = "c", Header = "A little", ParentKey = "b" },
        ]);
        for (int i = 0; i < columns.Count; i++)
            columns[i].BandKey = (i % 4) switch { 0 => "c", 1 => "b", 2 => "a", _ => i == 3 ? null : "c" };
        Assert.Equal(3, grid.Source.BandDepth);
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_ScrollingBackAndForthOverCachedRows_AllocatesNothing()
    {
        var grid = CreateGrid(featured: false);
        int frame = 0;

        // Alternate between two offsets whose rows all fit in the display text cache.
        Assert.Equal(0, MeasureSteadyState(ctx =>
        {
            grid.Scroll.OffsetY = frame++ % 2 == 0 ? 0 : 5 * grid.Style.RowHeight + 7;
            grid.Render(ctx);
        }));
    }

    [Theory]
    [InlineData("Loading")]
    [InlineData("Failed")]
    [InlineData("LoadMore")]
    public void SteadyState_TheLoadMoreRowOnScreen_AllocatesNothing(string state)
    {
        // The load-more row (#318) after the last row, scrolled into view; the busy indicator animates every frame.
        var grid = CreateGrid(featured: true);
        var pending = new TaskCompletionSource<int>();
        var source = new PendingIncrementalSource(pending.Task);
        var loader = grid.Source.IncrementalLoading;
        loader.Scheduler = (_, _) => { };
        loader.Mode = state == "LoadMore" ? KumikoLoadMoreMode.Manual : KumikoLoadMoreMode.None;
        grid.Source.IncrementalSource = source;
        if (state != "LoadMore") _ = loader.LoadMoreAsync();
        if (state == "Failed") pending.SetException(new InvalidOperationException("offline"));
        long clock = 0;
        grid.Renderer.LoadMoreClock = () => clock;
        grid.Render(new NoOpDrawingContext());
        grid.Scroll.OffsetY = grid.Scroll.MaxOffsetY;

        var check = new RecordingDrawingContext();
        grid.Render(check);
        Assert.Contains(check.Texts, o => o.Text is "Loading more..." or "Retry" or "Load more");

        Assert.Equal(0, MeasureSteadyState(ctx =>
        {
            clock += 70;
            grid.Render(ctx);
        }));
    }

    [Theory]
    [InlineData(KumikoBusyIndicatorKind.Bar, true)]
    [InlineData(KumikoBusyIndicatorKind.Overlay, true)]
    [InlineData(KumikoBusyIndicatorKind.Bar, false)]
    [InlineData(KumikoBusyIndicatorKind.Overlay, false)]
    public void SteadyState_ABusyFrame_AllocatesNothing(KumikoBusyIndicatorKind kind, bool animate)
    {
        // The busy indicator (#327) repaints about every 33 ms while it animates: a bar sweeping, a spinner turning.
        var grid = CreateGrid(featured: true);
        grid.Style.BusyIndicatorKind = kind;
        grid.Style.EnableAnimations = animate;
        grid.Renderer.IsBusy = true;
        long clock = 0;
        grid.Renderer.BusyClock = () => clock;
        grid.Render(new NoOpDrawingContext());

        var check = new RecordingDrawingContext();
        grid.Render(check);
        Assert.Contains(check.Ops, o => o.Color.R == grid.Style.BusyIndicatorColor.R && o.Color.G == grid.Style.BusyIndicatorColor.G
            && o.Color.B == grid.Style.BusyIndicatorColor.B);
        Assert.Equal(animate, grid.Renderer.IsBusyIndicatorAnimating);

        Assert.Equal(0, MeasureSteadyState(ctx =>
        {
            clock += 33;
            grid.Render(ctx);
        }));
    }

    private sealed class PendingIncrementalSource(Task<int> pending) : KumikoUI.Core.Data.IKumikoIncrementalSource
    {
        public bool HasMoreItems => true;
        public Task<int> LoadMoreItemsAsync(int count, CancellationToken cancellationToken) => pending;
    }

    [Fact]
    public void SteadyState_StickyGroupHeadersPinnedMidGroup_AllocatesNothing()
    {
        // Two group levels (City, then Active), scrolled into the middle of a group so both levels are pinned (#174),
        // alternating with an offset three rows lower where the next inner header pushes the pinned one up.
        var grid = CreateGrid(featured: true);
        grid.Source.AddGroupDescription(new GroupDescription(nameof(Row.Active)));
        float rowHeight = grid.Style.RowHeight;
        int nextInnerHeader = Enumerable.Range(2, grid.Source.RowCount - 2)
            .First(r => grid.Source.GetGroupHeaderInfo(r)?.Level == 1);
        float pushing = (nextInnerHeader - 2) * rowHeight + 20;   // that header 20 px into the inner slot
        float midGroup = pushing - 3 * rowHeight;
        float rowsTop = grid.Style.GroupPanelHeight + grid.Style.HeaderHeight + grid.Style.SummaryRowHeight;

        grid.Scroll.OffsetY = pushing;
        var check = new RecordingDrawingContext();
        grid.Render(check);
        Assert.True(grid.Style.StickyGroupHeaders);
        Assert.Contains(check.Texts, o => o.Text!.StartsWith("City: ", StringComparison.Ordinal) && Math.Abs(o.Rect.Y - rowsTop) < 0.01f);
        Assert.Contains(check.Texts, o => o.Text!.StartsWith("Active: ", StringComparison.Ordinal)
            && Math.Abs(o.Rect.Y - (rowsTop + rowHeight - 20)) < 0.01f);

        int frame = 0;
        Assert.Equal(0, MeasureSteadyState(ctx =>
        {
            grid.Scroll.OffsetY = frame++ % 2 == 0 ? midGroup : pushing;
            grid.Render(ctx);
        }));
    }

    [Fact]
    public void SteadyState_HeaderFittedAndStarColumns_AllocatesNothing()
    {
        // Columns without an explicit width are fitted to their headers (#182), and star columns are shared out
        // around their header minimums every frame; neither measures nor allocates once the headers are measured.
        var grid = CreateGrid(featured: false);
        var columns = grid.Source.Columns;
        columns[0].Header = "A header much too long for the default width";
        columns[0].HeaderCellStyle = new KumikoCellStyle { Font = new KumikoFont("Default", 15, bold: true) };
        grid.Source.SetColumns(columns.Select((c, i) => new KumikoColumn
        {
            Header = c.Header,
            PropertyName = c.PropertyName,
            ColumnType = c.ColumnType,
            Format = c.Format,
            HeaderCellStyle = c.HeaderCellStyle,
            SizeMode = i % 3 == 0 ? ColumnSizeMode.Star : ColumnSizeMode.Fixed,
        }).ToList());

        Assert.Equal(0, MeasureSteadyState(grid.Render));
        Assert.All(grid.Source.Columns, c => Assert.False(c.HasExplicitWidth));
        Assert.True(grid.Source.Columns[0].Width >= grid.Source.Columns[0].HeaderFitWidth);
    }

    [Fact]
    public async Task SteadyState_ImageColumnsWithCachedImages_AllocateNothing()
    {
        // Image cells resolve their values through the grid's image cache (#63): once the images are decoded, a
        // cache hit (a URL string, a Uri, a byte array) allocates nothing.
        var grid = CreateGrid(featured: false);
        string[] urls = Enumerable.Range(0, 5).Select(i => TestImages.DataUri(8, 8, (byte)(i * 40))).ToArray();
        Uri[] uris = Enumerable.Range(0, 5).Select(i => new Uri(TestImages.DataUri(8, 8, (byte)(i * 40 + 1)))).ToArray();
        byte[][] bytes = Enumerable.Range(0, 5).Select(i => TestImages.Png(8, 8, (byte)(i * 40 + 2))).ToArray();
        var columns = grid.Source.Columns;
        columns[7].ColumnType = KumikoColumnType.Image;
        columns[7].ValueAccessor = item => urls[((Row)item).Quantity % 5];
        columns[8].ColumnType = KumikoColumnType.Image;
        columns[8].ValueAccessor = item => uris[((Row)item).Quantity % 5];
        columns[9].ColumnType = KumikoColumnType.Image;
        columns[9].ValueAccessor = item => bytes[((Row)item).Quantity % 5];
        grid.Source.Refresh();
        using var cache = new KumikoUI.SkiaSharp.KumikoImageCache();
        grid.Renderer.ImageResolver = cache;

        grid.Render(new NoOpDrawingContext());
        await cache.WhenIdleAsync();
        int drawn = 0;
        grid.Render(new NoOpDrawingContext { ImageDrawn = _ => drawn++ });

        Assert.Equal(15, cache.Count);
        Assert.True(drawn >= 3 * VisibleRows, $"every visible image cell draws its image ({drawn})");
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_AnOpenEditorAndFilterPopup_WithAPopupManager_AllocatesNothing()
    {
        // The hosts pass the popup manager and the edit session to every frame: the popup shadow, the popup's rows,
        // its search box and the editor's frame draw without allocating once warm.
        var grid = CreateGrid(featured: true);
        var input = new KumikoUI.Core.Input.KumikoInputController();
        var edit = new KumikoUI.Core.Editing.EditSession();
        grid.Render(new NoOpDrawingContext());

        float x = grid.Style.RowDragHandleWidth + grid.Source.Columns[0].Width + ColumnWidth - 18;   // the funnel at the right of the second header
        float y = grid.Style.GroupPanelHeight + grid.Style.HeaderHeight / 2;
        foreach (var action in new[] { KumikoUI.Core.Input.InputAction.Pressed, KumikoUI.Core.Input.InputAction.Released })
            input.HandlePointer(new KumikoUI.Core.Input.KumikoPointerEventArgs { X = x, Y = y, Action = action },
                grid.Scroll, grid.Selection, grid.Style, grid.Source);
        Assert.True(input.PopupManager.HasActivePopups, "the filter popup is open");
        Assert.True(edit.BeginEdit(2, 0, grid.Source.Columns[0], grid.Source, new KumikoRect(0, 200, 110, 36)));

        Assert.Equal(0, MeasureSteadyState(ctx =>
            grid.Renderer.RenderFrame(ctx, grid.Source, grid.Scroll, grid.Selection, grid.Style, -1, 0, -1, 0,
                edit, input.PopupManager)));
    }

    [Fact]
    public void AnOpenTextEditor_WithAVisibleCaretAndSelection_AllocatesNothing()
    {
        var box = new KumikoUI.Core.Components.DrawnTextBox
        {
            Bounds = new KumikoRect(0, 0, 200, 30),
            Text = "Some editable text",
        };
        box.IsFocused = true;
        box.CursorColor = new KumikoColor(0, 0, 0);
        box.SelectAll();

        // The caret blinks on a wall clock: pin the measurement inside one visible half-period by retrying
        Assert.Equal(0, MeasureSteadyState(box.OnDraw));
    }

    [Fact]
    public void ANumericUpDown_ShowingAndTypingANumber_AllocatesNothing()
    {
        var spin = new KumikoUI.Core.Components.DrawnNumericUpDown
        {
            Bounds = new KumikoRect(0, 0, 200, 30),
            Culture = System.Globalization.CultureInfo.GetCultureInfo("de-DE"),
            Step = 0.1,
            Value = 12.3,
        };
        spin.IsFocused = true;
        Assert.Equal(0, MeasureSteadyState(spin.OnDraw));

        // Typed entry draws its text box
        spin.OnKeyDown(new KumikoUI.Core.Input.KumikoKeyEventArgs { Key = KumikoUI.Core.Input.KumikoKey.Character, Character = '7' });
        Assert.Equal(0, MeasureSteadyState(spin.OnDraw));
    }

    [Fact]
    public void ADatePicker_WithAnOpenCalendar_AllocatesNothing()
    {
        var picker = new KumikoUI.Core.Components.DrawnDatePicker
        {
            Bounds = new KumikoRect(0, 0, 200, 30),
            Culture = System.Globalization.CultureInfo.GetCultureInfo("de-DE"),
            ShowTimePicker = true,
            MinDate = new DateTime(2000, 1, 1),
            MaxDate = new DateTime(2100, 1, 1),
        };
        picker.SelectedDate = new DateTime(2024, 3, 15);
        picker.OpenCalendar();
        Assert.Equal(0, MeasureSteadyState(picker.OnDraw));

        // The year list, then typed entry in the field
        picker.OnPointerDown(new KumikoUI.Core.Input.KumikoPointerEventArgs { X = 150, Y = 50, Action = KumikoUI.Core.Input.InputAction.Pressed });
        Assert.Equal(0, MeasureSteadyState(picker.OnDraw));
        picker.OnPointerDown(new KumikoUI.Core.Input.KumikoPointerEventArgs { X = 500, Y = 500, Action = KumikoUI.Core.Input.InputAction.Pressed }); // closes the dropdown
        picker.IsFocused = true;
        picker.OpenCalendar();
        picker.OnKeyDown(new KumikoUI.Core.Input.KumikoKeyEventArgs { Key = KumikoUI.Core.Input.KumikoKey.Character, Character = '2' });
        Assert.Equal(0, MeasureSteadyState(picker.OnDraw));
    }

    [Fact]
    public void SteadyState_WrappedTextColumns_AllocatesNothing()
    {
        // Text cells of wrapping columns take the wrapping DrawTextInRect overload (#23); choosing it allocates nothing.
        var grid = CreateGrid(featured: false);
        grid.Source.Columns[0].TextWrap = KumikoTextWrap.Word;
        grid.Source.Columns[9].TextWrap = KumikoTextWrap.Character;

        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void SteadyState_AutoColumnsWhileScrolling_AllocatesNothing()
    {
        // Auto columns sample their cells on the first frame and after a data change (#24); frames of unchanged data
        // reuse the measurement, also while the grid scrolls.
        var grid = CreateGrid(featured: false);
        foreach (var column in grid.Source.Columns)
            column.SizeMode = ColumnSizeMode.Auto;
        grid.Source.Columns[1].SizeMode = ColumnSizeMode.Star;
        int frame = 0;

        Assert.Equal(0, MeasureSteadyState(ctx =>
        {
            grid.Scroll.OffsetY = frame++ % 2 == 0 ? 0 : 5 * grid.Style.RowHeight + 7;
            grid.Render(ctx);
        }));
        Assert.True(grid.Source.Columns[0].ContentFitWidth > 0);
    }

    [Fact]
    public void ADataChange_MeasuresAutoColumnsOnce_ThenAllocatesNothingAgain()
    {
        var grid = CreateGrid(featured: false);
        grid.Source.Columns[0].SizeMode = ColumnSizeMode.Auto;
        var ctx = new NoOpDrawingContext();
        MeasureSteadyState(grid.Render);

        grid.Source.Refresh();
        long remeasure = Allocated(() => grid.Render(ctx));

        Assert.True(remeasure > 0, "a data change samples the Auto column's cells again");
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void ChangingTheStyle_RebuildsThePaintsOnce_ThenAllocatesNothingAgain()
    {
        var grid = CreateGrid(featured: false);
        var ctx = new NoOpDrawingContext();
        MeasureSteadyState(grid.Render);

        grid.Style.HeaderBackgroundColor = new KumikoColor(1, 2, 3);
        long rebuild = Allocated(() => grid.Render(ctx));

        Assert.True(rebuild > 0, "a style change rebuilds the paints");
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    [Fact]
    public void AnItemPropertyChange_ReformatsOnlyThatRow()
    {
        var grid = CreateGrid(featured: false, notifying: true);
        var ctx = new NoOpDrawingContext();
        MeasureSteadyState(grid.Render);

        var item = (NotifyingRow)grid.Source.GetItem(2);
        item.Quantity++;
        long oneRow = Allocated(() => grid.Render(ctx));
        item.Quantity++;
        long secondChange = Allocated(() => grid.Render(ctx));

        // Five boxed ints and their text (the row's Quantity cells); reformatting all 300 visible cells would be ~15 KB.
        Assert.InRange(oneRow, 1, 1024);
        Assert.InRange(secondChange, 1, 1024);
        Assert.Equal(0, MeasureSteadyState(grid.Render));
    }

    /// <summary>
    /// Bytes the current thread allocates over <see cref="MeasuredFrames"/> frames after warming up: the least of
    /// three measurements. A real per-frame allocation shows in every measurement; a one-off refill of the caches
    /// (the runtime's tiering, or another test touching shared state such as the accessor registry) shows in at
    /// most one, so the minimum is 0 exactly when the render loop allocates nothing.
    /// </summary>
    private static long MeasureSteadyState(Action<IDrawingContext> render)
    {
        var ctx = new NoOpDrawingContext();
        for (int i = 0; i < WarmUpFrames; i++)
            render(ctx);

        long least = long.MaxValue;
        for (int attempt = 0; attempt < 3 && least > 0; attempt++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < MeasuredFrames; i++)
                render(ctx);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        return least;
    }

    private static long Allocated(Action action)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        action();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    public sealed class NotifyingRow : System.ComponentModel.INotifyPropertyChanged
    {
        private int _quantity;

        public string Name { get; set; } = "";
        public int Quantity
        {
            get => _quantity;
            set
            {
                _quantity = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Quantity)));
            }
        }

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private static Grid CreateGrid(bool featured, bool notifying = false)
    {
        var source = new KumikoSource();
        var style = new KumikoStyle();
        KumikoColumn[] columns;

        if (notifying)
        {
            columns = Enumerable.Range(0, VisibleColumns)
                .Select(i => new KumikoColumn
                {
                    Header = $"C{i}",
                    PropertyName = i % 2 == 0 ? nameof(NotifyingRow.Name) : nameof(NotifyingRow.Quantity),
                    Width = ColumnWidth,
                })
                .ToArray();
            source.SetColumns(columns);
            source.SetItems(Enumerable.Range(0, 1000)
                .Select(i => new NotifyingRow { Name = $"Row {i}", Quantity = i })
                .ToList());
        }
        else
        {
            columns = new[]
            {
                new KumikoColumn { Header = "Name", PropertyName = nameof(Row.Name), Width = ColumnWidth },
                new KumikoColumn { Header = "Quantity", PropertyName = nameof(Row.Quantity), Width = ColumnWidth, ColumnType = KumikoColumnType.Numeric },
                new KumikoColumn { Header = "Price", PropertyName = nameof(Row.Price), Width = ColumnWidth, ColumnType = KumikoColumnType.Numeric, Format = "C2" },
                new KumikoColumn { Header = "Ratio", PropertyName = nameof(Row.Ratio), Width = 60, ColumnType = KumikoColumnType.Numeric, Format = "N3" },
                new KumikoColumn { Header = "Date", PropertyName = nameof(Row.Date), Width = ColumnWidth, ColumnType = KumikoColumnType.Date, Format = "yyyy-MM-dd" },
                new KumikoColumn { Header = "Active", PropertyName = nameof(Row.Active), Width = ColumnWidth, ColumnType = KumikoColumnType.Boolean },
                new KumikoColumn { Header = "City", PropertyName = nameof(Row.City), Width = ColumnWidth },
                new KumikoColumn { Header = "Code", PropertyName = nameof(Row.Code), Width = ColumnWidth, ColumnType = KumikoColumnType.Numeric },
                new KumikoColumn { Header = "Score", PropertyName = nameof(Row.Score), Width = ColumnWidth, ColumnType = KumikoColumnType.Numeric, Format = "N1" },
                new KumikoColumn { Header = "Notes", PropertyName = nameof(Row.Notes), Width = ColumnWidth },
            };
            source.SetColumns(columns);
            source.SetItems(Enumerable.Range(0, 2000).Select(i => new Row
            {
                Name = $"Row {i}",
                Quantity = i % 97,
                Price = 10m + i % 50,
                Ratio = i / 7.0,
                Date = new DateTime(2026, 1, 1).AddDays(i % 365),
                Active = (i % 3) switch { 0 => true, 1 => false, _ => null },
                City = (i % 4) switch { 0 => "Oslo", 1 => "Rome", 2 => "Lima", _ => "Kyiv" },
                Code = 1_000_000L + i,
                Score = i % 100 / 3f,
                Notes = $"Note {i % 10}",
            }).ToList());
        }

        if (featured)
        {
            columns[0].IsFrozen = true;
            columns[9].IsFrozenRight = true;
            columns[2].CellStyle = new KumikoCellStyle { BackgroundColor = new KumikoColor(250, 240, 230), TextColor = new KumikoColor(20, 20, 20) };
            columns[6].HeaderCellStyle = new KumikoCellStyle { BackgroundColor = new KumikoColor(200, 220, 240), TextColor = new KumikoColor(10, 10, 80) };
            columns[3].ColumnType = KumikoColumnType.ProgressBar;
            columns[3].ProgressMaximum = 300;
            columns[5].IsThreeState = true;
            columns[7].CustomCellRenderer = new ProgressBarCellRenderer { Minimum = 1_000_000, Maximum = 1_002_000 };
            columns[8].CustomCellRenderer = new ActionButtonsCellRenderer
            {
                Buttons = new List<IActionButtonDefinition>
                {
                    new ActionButtonDefinition { Label = "Edit", BackgroundColor = new KumikoColor(13, 110, 253) },
                    new ActionButtonDefinition { Label = "Delete", BackgroundColor = new KumikoColor(220, 53, 69) },
                },
            };

            var highlight = new KumikoRowStyle { BackgroundColor = new KumikoColor(255, 250, 200), TextColor = new KumikoColor(90, 0, 0) };
            var emphasis = new KumikoCellStyle { Font = new KumikoFont("Default", 13, bold: true) };
            style.RowStyleResolver = item => ((Row)item).Quantity % 5 == 0 ? highlight : null;
            style.CellStyleResolver = (item, col) => col.PropertyName == nameof(Row.Price) && ((Row)item).Price > 40 ? emphasis : null;
            style.ShowRowDragHandle = true;

            source.BeginUpdate();
            source.ToggleSort(columns[1]);
            source.ToggleMultiSort(columns[2]);
            source.SetColumnFilter(columns[6], new FilterDescription(columns[6])
            {
                Condition1 = new FilterCondition { TextOperator = TextFilterOperator.NotEquals, Value = "Never" },
            });
            source.AddGroupDescription(new GroupDescription(nameof(Row.City)));
            source.AddTableSummaryRow(new TableSummaryRow
            {
                Name = "Top", Title = "Totals", Position = SummaryPosition.Top,
                // Ratio is too narrow for its value, which is drawn after the title instead
                Columns = { new SummaryColumnDescription(nameof(Row.Quantity), SummaryType.Sum), new SummaryColumnDescription(nameof(Row.Ratio), SummaryType.Max) },
            });
            source.AddTableSummaryRow(new TableSummaryRow
            {
                Name = "Bottom", Title = "Averages", Position = SummaryPosition.Bottom,
                Columns = { new SummaryColumnDescription(nameof(Row.Price), SummaryType.Average) },
            });
            source.AddGroupSummaryRow(new GroupSummaryRow
            {
                Name = "Group", Title = "Group total",
                Columns = { new SummaryColumnDescription(nameof(Row.Quantity), SummaryType.Sum), new SummaryColumnDescription(nameof(Row.Ratio), SummaryType.Max) },
            });
            source.CaptionSummary = new CaptionSummaryDescription
            {
                Columns = { new SummaryColumnDescription(nameof(Row.Price), SummaryType.Sum) },
            };
            source.EndUpdate();
        }

        float width = columns.Sum(c => c.Width) + (featured ? style.RowDragHandleWidth : 0);
        var scroll = new ScrollState
        {
            ViewportWidth = width,
            ViewportHeight = style.HeaderHeight + VisibleRows * style.RowHeight
                + (featured ? style.GroupPanelHeight + 2 * style.SummaryRowHeight : 0),
        };
        var selection = new KumikoSelectionModel(source);
        selection.HandleRowSelection(featured ? 4 : 3, shift: false, control: false);
        selection.SetCurrentCell(featured ? 4 : 3, 1);
        return new Grid(new KumikoRenderer(), source, scroll, selection, style);
    }
}
