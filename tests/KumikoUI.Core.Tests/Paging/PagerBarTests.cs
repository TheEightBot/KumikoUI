using KumikoUI.Core.Components;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Kernel;
using KumikoUI.Core.Tests.Remote;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Paging;

/// <summary>The drawn pager below the rows (#345): its layout, pointer, keyboard, and the space it takes.</summary>
public class PagerBarTests
{
    private const float Width = 800, Height = 400;

    private static (KumikoGridEngine Engine, FakeEngineHost Host) Create(int rows = 1234, int pageSize = 50, float width = Width)
    {
        var source = new KumikoSource { Culture = System.Globalization.CultureInfo.InvariantCulture };
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Id", PropertyName = nameof(PageItem.Id), Width = 100, ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "Region", PropertyName = nameof(PageItem.Region), Width = 100 },
        });
        source.Paging.PageSize = pageSize;
        source.SetItems(Enumerable.Range(1, rows).Select(i => new PageItem(i)).ToList());
        var engine = new KumikoGridEngine(source);
        engine.Style.EnableAnimations = false;
        var host = new FakeEngineHost(engine, width, Height);
        host.Attach();
        host.Paint();
        return (engine, host);
    }

    private static DrawnPager Bar(KumikoGridEngine engine) => engine.Source.Paging.Component;

    private static void Click(FakeEngineHost host, KumikoRect bounds,
        KumikoPointerDeviceType device = KumikoPointerDeviceType.Mouse)
    {
        float x = bounds.X + bounds.Width / 2, y = bounds.Y + bounds.Height / 2;
        host.Pointer(InputAction.Pressed, x, y, device: device);
        host.Pointer(InputAction.Released, x, y, 10, device);
        host.Paint();
    }

    private static KumikoRect Button(KumikoGridEngine engine, PagerPart part, int page = 0) =>
        Bar(engine).Buttons.Single(b => b.Part == part && b.Page == page).Bounds;

    private static int[] Pages(KumikoGridEngine engine) =>
        Bar(engine).Buttons.Where(b => b.Part == PagerPart.Page).Select(b => b.Page + 1).ToArray();

    // ── Space ──

    [Fact]
    public void ThePager_TakesItsHeightFromTheRows()
    {
        var (engine, host) = Create();
        float pager = engine.Style.PagerHeight;

        Assert.Equal(Height - pager, engine.Scroll.ViewportHeight);
        Assert.Equal(new KumikoRect(0, Height - pager, Width, pager), Bar(engine).Bounds);

        // The last row of the page can be scrolled fully above the pager
        engine.Scroll.ScrollTo(0, float.MaxValue);
        Assert.Equal(engine.Style.HeaderHeight + 50 * engine.Style.RowHeight - (Height - pager), engine.Scroll.MaxOffsetY, 1);

        engine.Source.Paging.Position = KumikoPagerPosition.None;
        var frame = host.Paint();
        Assert.Equal(Height, engine.Scroll.ViewportHeight);
        Assert.Empty(frame.TextsEqual("1-50 of 1,234"));

        engine.Source.Paging.Position = KumikoPagerPosition.Bottom;
        host.Paint();
        engine.Source.Paging.PageSize = 0;
        host.Paint();
        Assert.Equal(Height, engine.Scroll.ViewportHeight);
    }

    [Fact]
    public void AHitOnThePager_IsNoRow()
    {
        var (engine, _) = Create();
        var hit = new KumikoHitTester().HitTest(20, Height - 5, engine.Scroll, engine.Style, engine.Source.Columns,
            engine.Source.RowCount, engine.Source);

        Assert.Equal(HitRegion.Pager, hit.Region);
        Assert.Equal(-1, hit.RowIndex);
    }

    // ── Layout ──

    [Theory]
    [InlineData(0, new[] { 1, 2, 3, 4, 5, 25 })]
    [InlineData(3, new[] { 1, 2, 3, 4, 5, 25 })]
    [InlineData(10, new[] { 1, 10, 11, 12, 25 })]
    [InlineData(24, new[] { 1, 21, 22, 23, 24, 25 })]
    public void ThePageNumbers_AreAWindowAroundTheCurrentPage(int page, int[] expected)
    {
        var (engine, host) = Create();
        engine.Source.Paging.GoToPage(page);
        host.Paint();

        Assert.Equal(expected, Pages(engine));
    }

    [Theory]
    [InlineData(1, new[] { 1 })]
    [InlineData(51, new[] { 1, 2 })]
    [InlineData(300, new[] { 1, 2, 3, 4, 5, 6 })]
    [InlineData(0, new int[0])]
    public void FewPages_AreAllShown(int rows, int[] expected)
    {
        var (engine, _) = Create(rows);
        Assert.Equal(expected, Pages(engine));
    }

    [Fact]
    public void ANarrowPager_ShowsThePageOfPages()
    {
        var (engine, host) = Create(width: 320);

        Assert.Empty(Pages(engine));
        Assert.Contains("Page 1 of 25", Bar(engine).Labels);
        Click(host, Button(engine, PagerPart.Next));
        Assert.Contains("Page 2 of 25", Bar(engine).Labels);
        Assert.All(Bar(engine).Buttons, b => Assert.True(b.Bounds.Right <= 320));
    }

    [Fact]
    public void TheRowsAndThePageSize_AreShown()
    {
        var (engine, host) = Create();
        engine.Source.Paging.GoToPage(1);

        var frame = host.Paint();

        Assert.NotEmpty(frame.TextsEqual("51-100 of 1,234"));
        Assert.Equal("50", Bar(engine).Buttons.Single(b => b.Part == PagerPart.PageSize).Name.Split(' ')[^1]);
    }

    // ── Pointer ──

    [Theory]
    [InlineData(KumikoPointerDeviceType.Mouse)]
    [InlineData(KumikoPointerDeviceType.Touch)]
    public void TheButtons_ChangeThePage_AsTheUser(KumikoPointerDeviceType device)
    {
        var (engine, host) = Create();
        var reasons = new HashSet<KumikoPageChangeReason>();
        var pager = engine.Source.Paging;
        pager.PageChanging += (_, e) => reasons.Add(e.Reason);

        Click(host, Button(engine, PagerPart.Next), device);
        Assert.Equal(1, pager.PageIndex);
        Click(host, Button(engine, PagerPart.Page, 3), device);
        Assert.Equal(3, pager.PageIndex);
        Click(host, Button(engine, PagerPart.Previous), device);
        Assert.Equal(2, pager.PageIndex);
        Click(host, Button(engine, PagerPart.Last), device);
        Assert.Equal(24, pager.PageIndex);
        Click(host, Button(engine, PagerPart.Next), device); // disabled
        Assert.Equal(24, pager.PageIndex);
        Click(host, Button(engine, PagerPart.First), device);
        Assert.Equal(0, pager.PageIndex);
        Assert.Equal(KumikoPageChangeReason.User, Assert.Single(reasons));
        Assert.False(engine.Selection.CurrentCell.IsValid); // no press reached the rows
    }

    [Fact]
    public void AReleaseElsewhere_DoesNothing()
    {
        var (engine, host) = Create();
        var next = Button(engine, PagerPart.Next);

        host.Pointer(InputAction.Pressed, next.X + 5, next.Y + 5);
        host.Pointer(InputAction.Moved, next.X + 5, 100, 10);
        host.Pointer(InputAction.Released, next.X + 5, 100, 20);

        Assert.Equal(0, engine.Source.Paging.PageIndex);
        Assert.False(engine.Selection.CurrentCell.IsValid);
    }

    [Fact]
    public void TheHover_ShowsAHand_OverTheEnabledButtons()
    {
        var (engine, host) = Create();
        var next = Button(engine, PagerPart.Next);

        host.Pointer(InputAction.Hover, next.X + 5, next.Y + 5);

        Assert.Equal(KumikoCursor.Hand, engine.Cursor);
        var first = Button(engine, PagerPart.First);
        host.Pointer(InputAction.Hover, first.X + 5, first.Y + 5);
        Assert.Equal(KumikoCursor.Default, engine.Cursor);
    }

    [Fact]
    public void ThePageSizeButton_OpensAMenu()
    {
        var (engine, host) = Create();

        Click(host, Button(engine, PagerPart.PageSize));
        var menu = engine.InputController.PageSizeMenu!;
        Assert.Equal(new[] { "10", "25", "50", "100" }, menu.Items.Select(i => i.Text));
        Assert.True(menu.Items[2].IsChecked);
        Assert.True(menu.Bounds.Bottom <= Button(engine, PagerPart.PageSize).Y + 1);
        menu.InvokeItem(3);

        Assert.Equal(100, engine.Source.Paging.PageSize);
        Assert.Null(engine.InputController.PageSizeMenu);
    }

    [Fact]
    public void WithOneOption_ThereIsNoPageSizeButton()
    {
        var (engine, host) = Create();
        engine.Source.Paging.PageSizeOptions = new[] { 50 };
        host.Paint();
        Assert.DoesNotContain(Bar(engine).Buttons, b => b.Part == PagerPart.PageSize);
    }

    [Fact]
    public void AStandalonePager_StepsThePageSize()
    {
        var source = new KumikoSource();
        source.Paging.PageSize = 100;
        var bar = new DrawnPager(source.Paging) { Bounds = new KumikoRect(0, 0, 600, 40) };
        bar.OnDraw(new RecordingDrawingContext());
        var at = bar.PageSizeBounds;

        bar.OnPointerDown(new KumikoPointerEventArgs { X = at.X + 5, Y = at.Y + 5 });
        bar.OnPointerUp(new KumikoPointerEventArgs { X = at.X + 5, Y = at.Y + 5 });

        Assert.Equal(10, source.Paging.PageSize);
    }

    // ── The new page ──

    [Fact]
    public void AnotherPage_StartsAtTheTop_InTheSameColumn()
    {
        var (engine, _) = Create();
        engine.Selection.SetCurrentCell(30, 1);
        engine.Scroll.ScrollTo(0, 500);

        engine.Source.Paging.GoToNext();

        Assert.Equal(0, engine.Scroll.OffsetY);
        Assert.Equal(new CellPosition(0, 1), engine.Selection.CurrentCell);
    }

    [Fact]
    public void AnOpenEdit_IsCommitted_AndARefusedOneKeepsThePage()
    {
        var (engine, _) = Create();
        var column = engine.Source.Columns[1];
        var item = (PageItem)engine.Source.GetItem(2);
        Assert.True(engine.EditSession.BeginEdit(2, 1, column, engine.Source, new KumikoRect(100, 100, 100, 30)));
        ((DrawnTextBox)engine.EditSession.ActiveEditor!).Text = "North";

        Assert.True(engine.Source.Paging.GoToNext());
        Assert.Equal("North", item.Region);
        Assert.False(engine.EditSession.IsEditing);

        engine.EditSession.CellValidator = (_, _, value) =>
            Equals(value, "South") ? CellValidationResult.Error("No") : CellValidationResult.Valid;
        Assert.True(engine.EditSession.BeginEdit(2, 1, column, engine.Source, new KumikoRect(100, 100, 100, 30)));
        ((DrawnTextBox)engine.EditSession.ActiveEditor!).Text = "South";

        Assert.False(engine.Source.Paging.GoToNext());
        Assert.True(engine.EditSession.IsEditing);
        Assert.Equal(1, engine.Source.Paging.PageIndex);
    }

    // ── Keyboard ──

    [Fact]
    public void TheShortcuts_ChangeThePage()
    {
        var (engine, host) = Create();
        var pager = engine.Source.Paging;
        engine.Selection.SetCurrentCell(3, 0);

        Assert.True(host.Key(KumikoKey.PageDown, InputModifiers.Control).Handled);
        Assert.Equal(1, pager.PageIndex);
        host.Key(KumikoKey.End, InputModifiers.Alt);
        Assert.Equal(24, pager.PageIndex);
        host.Key(KumikoKey.PageUp, InputModifiers.Control);
        Assert.Equal(23, pager.PageIndex);
        host.Key(KumikoKey.Home, InputModifiers.Alt);
        Assert.Equal(0, pager.PageIndex);

        host.Key(KumikoKey.PageDown); // a screen of rows, not a page of items
        Assert.Equal(0, pager.PageIndex);
        Assert.True(engine.Selection.CurrentCell.Row > 0);

        pager.Position = KumikoPagerPosition.None; // the app's own pager
        host.Key(KumikoKey.PageDown, InputModifiers.Control);
        Assert.Equal(1, pager.PageIndex);
    }

    [Theory]
    [InlineData(KumikoKey.PageDown, InputModifiers.Control, 1)]
    [InlineData(KumikoKey.End, InputModifiers.Alt, 24)]
    public void TheShortcuts_CommitAnOpenEdit(KumikoKey key, InputModifiers modifiers, int page)
    {
        var (engine, host) = Create();
        var item = (PageItem)engine.Source.GetItem(2);
        engine.Selection.SetCurrentCell(2, 1);
        Assert.True(engine.EditSession.BeginEdit(2, 1, engine.Source.Columns[1], engine.Source, new KumikoRect(100, 100, 100, 30)));
        ((DrawnTextBox)engine.EditSession.ActiveEditor!).Text = "North";

        Assert.True(host.Key(key, modifiers).Handled);

        Assert.Equal(page, engine.Source.Paging.PageIndex);
        Assert.Equal("North", item.Region);
        Assert.False(engine.EditSession.IsEditing);
    }

    [Fact]
    public void TheSelection_IsThePagesOwn()
    {
        var (engine, _) = Create();
        engine.Selection.SelectRange(3, 4);
        Assert.Equal(2, engine.Selection.SelectedRows.Count);
        engine.Source.Paging.GoToNext();
        Assert.Empty(engine.Selection.SelectedRows);
    }

    [Fact]
    public void Tab_GoesFromTheLastCellToThePager_AndOut()
    {
        var (engine, host) = Create();
        var spoken = new List<string>();
        engine.InputController.AnnouncementRequested += spoken.Add;
        engine.Selection.SetCurrentCell(49, 1);

        Assert.True(host.Key(KumikoKey.Tab).Handled);
        Assert.True(engine.InputController.IsPagerFocused);
        Assert.Equal("Page 1", spoken[^1]);

        host.Key(KumikoKey.Right);
        Assert.Equal("Page 2", spoken[^1]);
        host.Key(KumikoKey.Enter);
        Assert.Equal(1, engine.Source.Paging.PageIndex);
        host.Paint();
        host.Key(KumikoKey.End);
        host.Key(KumikoKey.Enter);
        Assert.NotNull(engine.InputController.PageSizeMenu);
        host.Key(KumikoKey.Escape);
        Assert.Null(engine.InputController.PageSizeMenu);
        Assert.True(engine.InputController.IsPagerFocused);

        Assert.True(host.Key(KumikoKey.Tab, InputModifiers.Shift).Handled);
        Assert.False(engine.InputController.IsPagerFocused);
        Assert.True(engine.Selection.CurrentCell.IsValid);

        engine.Selection.SetCurrentCell(49, 1);
        host.Key(KumikoKey.Tab);
        Assert.False(host.Key(KumikoKey.Tab).Handled); // on to the control after the grid
        Assert.False(engine.InputController.IsPagerFocused);
    }

    // ── Server ──

    private static (KumikoGridEngine, FakeEngineHost, FakeRemoteSource) CreateServer()
    {
        var source = new KumikoSource { Culture = System.Globalization.CultureInfo.InvariantCulture };
        source.Remote.Scheduler = static (callback, state) => callback(state);
        source.SetColumns(new[] { new KumikoColumn { PropertyName = nameof(Order.Id), Header = "Id", AllowFiltering = true } });
        source.Paging.PageSize = 10;
        var remote = new FakeRemoteSource(KumikoRemoteCapabilities.Filter | KumikoRemoteCapabilities.TotalCount);
        source.RemoteSource = remote;
        remote.Last.Return(Enumerable.Range(1, 10).Select(i => (object)new Order(i, "East", i)).ToList(), total: 100);
        var engine = new KumikoGridEngine(source);
        var host = new FakeEngineHost(engine, Width, Height);
        host.Attach();
        host.Paint();
        return (engine, host, remote);
    }

    [Fact]
    public void AServerPage_ShowsItIsLoading_ThenAFailureWithRetry()
    {
        var (engine, host, remote) = CreateServer();
        engine.InputController.AnimationsEnabled = true; // as the hosts do
        Assert.False(engine.Renderer.IsBusyIndicatorAnimating);

        Click(host, Button(engine, PagerPart.Next));

        Assert.True(engine.Renderer.IsBusyIndicatorAnimating);
        engine.Style.EnableAnimations = false;
        host.Paint();
        Assert.False(engine.Renderer.IsBusyIndicatorAnimating);

        remote.Last.Fail(new InvalidOperationException("boom"));
        var frame = host.Paint();
        Assert.NotEmpty(frame.TextsEqual(engine.Source.Strings.PagerLoadFailed));
        Click(host, Button(engine, PagerPart.Retry));

        Assert.Equal(3, remote.Calls.Count);
        Assert.Equal(10, remote.Last.Request.Skip);
        remote.Last.Return(Enumerable.Range(11, 10).Select(i => (object)new Order(i, "East", i)).ToList(), total: 100);
        host.Paint();
        Assert.DoesNotContain(Bar(engine).Buttons, b => b.Part == PagerPart.Retry);
    }

    [Fact]
    public void TheFilterPopup_SaysWhenItListsOnlyThePage()
    {
        var (engine, _, _) = CreateServer();
        var popup = new DrawnFilterPopup(engine.Source.Columns[0], engine.Source);
        Assert.Equal(10, popup.ValueCount);
        Assert.Equal(engine.Source.Strings.FilterPageValuesOnly, popup.ValuesNote);
        var ctx = new RecordingDrawingContext();
        popup.OnDraw(ctx);
        Assert.NotEmpty(ctx.TextsEqual(engine.Source.Strings.FilterPageValuesOnly));

        var (client, _) = Create();
        Assert.Null(new DrawnFilterPopup(client.Source.Columns[0], client.Source).ValuesNote);
    }

    [Fact]
    public void TheFilterPopup_ListsTheServersValues_WhenItHasThem()
    {
        // The test framework's context would resume the popup on another thread, at any time
        SynchronizationContext.SetSynchronizationContext(null);
        var values = new TaskCompletionSource<KumikoDistinctValuesResult>();
        var amounts = new TaskCompletionSource<KumikoDistinctValuesResult>();
        var source = new KumikoSource();
        source.Remote.Scheduler = static (callback, state) => callback(state);
        var id = new KumikoColumn { PropertyName = nameof(Order.Region), Header = "Region" };
        var amount = new KumikoColumn { PropertyName = nameof(Order.Amount), Header = "Amount", ColumnType = KumikoColumnType.Numeric, Format = "N1" };
        source.Culture = System.Globalization.CultureInfo.InvariantCulture;
        source.SetColumns(new[] { id, amount });
        source.Paging.PageSize = 10;
        source.RemoteSource = new KumikoRemoteSource(KumikoRemoteCapabilities.Filter,
            (_, _) => Task.FromResult(new KumikoRemoteResult { Items = new List<object> { new Order(1, "East", 1) } }),
            (property, _, _) => property == nameof(Order.Region) ? values.Task : amounts.Task);

        var popup = new DrawnFilterPopup(id, source);
        Assert.Equal(0, popup.ValueCount);
        Assert.NotNull(popup.ValuesNote);

        // Another popup opened meanwhile has a list of its own: the late result does not reach it
        source.SetColumnFilter(amount, new FilterDescription(amount) { SelectedValues = new HashSet<string> { "9.0" } });
        var other = new DrawnFilterPopup(amount, source);
        values.SetResult(KumikoDistinctValuesResult.FromValues(new object?[] { "East", "North", "West" }));
        Assert.Equal(new[] { "East", "North", "West" }, popup.VisibleValues);
        Assert.Null(popup.ValuesNote);
        Assert.Equal(0, other.ValueCount);

        // Raw values are shown as the column formats them; a list that is cut off says so and keeps the chosen value
        amounts.SetResult(new KumikoDistinctValuesResult(new KumikoDistinctValue[] { new(1m), new(2.25m, "2.3") }) { IsTruncated = true });
        Assert.Equal(new[] { "1.0", "2.3", "9.0" }, other.VisibleValues);
        Assert.Equal(source.Strings.FilterValuesTruncated, other.ValuesNote);
    }
}
