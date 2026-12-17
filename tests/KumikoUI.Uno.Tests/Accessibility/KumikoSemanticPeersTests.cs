using System.Collections.ObjectModel;
using System.Reflection;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Hosting.Accessibility;
using KumikoUI.SkiaSharp;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using SkiaSharp;

namespace KumikoUI.Uno.Tests.Accessibility;

/// <summary>Tests that create a whole control: Uno's static state is not made for creating them on several threads at once.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class UnoControlCollection
{
    public const string Name = "Uno control";
}

/// <summary>
/// The grid through UI Automation's eyes (#456): a real <see cref="KumikoDataGrid"/>, its automation peer and the events it
/// raises, with a recording listener in the place of the platform's bridge.
/// </summary>
[Collection(UnoControlCollection.Name)]
public sealed class KumikoSemanticPeersTests : IDisposable
{
    public sealed class Person
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public string City { get; set; } = "";
        public bool Active { get; set; }
    }

    private const int Rows = 100;
    private readonly AutomationEventLog _log = AutomationEventLog.Install();
    private readonly bool _showsVirtualPeers = KumikoDataGrid.ShowsVirtualPeers;
    private readonly SKSurface _surface = SKSurface.Create(new SKImageInfo(400, 300));
    private readonly ObservableCollection<Person> _people;
    private readonly KumikoDataGrid _grid;

    public KumikoSemanticPeersTests()
    {
        KumikoDataGrid.ShowsVirtualPeers = true;
        _people = new ObservableCollection<Person>(Enumerable.Range(0, Rows).Select(i => new Person
        {
            Name = $"P{i:00}", Age = 20 + i % 5, City = i % 2 == 0 ? "Oslo" : "Rome", Active = i % 3 == 0,
        }));
        _grid = new KumikoDataGrid
        {
            Columns =
            [
                new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 100 },
                new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 80, IsReadOnly = true },
                new KumikoColumn { Header = "City", PropertyName = "City", Width = 90 },
                new KumikoColumn { Header = "Active", PropertyName = "Active", Width = 70, ColumnType = KumikoColumnType.Boolean },
            ],
            ItemsSource = _people,
        };
        _grid.Selection.Mode = KumikoSelectionMode.Extended;
        Draw();
    }

    public void Dispose()
    {
        KumikoDataGrid.ShowsVirtualPeers = _showsVirtualPeers;
        AutomationEventLog.Uninstall();
        _surface.Dispose();
    }

    private AutomationPeer Root => FrameworkElementAutomationPeer.CreatePeerForElement(_grid);

    private KumikoSemanticPeers Peers => _grid.SemanticPeers!;

    private void Draw()
    {
        using var context = new SkiaDrawingContext(_surface.Canvas);
        _grid.Host.Engine.Render(context, 400, 300);
        _grid.SemanticPeers?.Flush();
    }

    private static IList<AutomationPeer> Children(AutomationPeer peer) => peer.GetChildren() ?? [];

    private static T Pattern<T>(AutomationPeer peer, PatternInterface pattern) where T : class =>
        Assert.IsAssignableFrom<T>(peer.GetPattern(pattern));

    private static AutomationPeer Peer(IRawElementProviderSimple? provider) =>
        (AutomationPeer)typeof(IRawElementProviderSimple)
            .GetProperty("AutomationPeer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(provider)!;

    private AutomationPeer Cell(int row, int column) =>
        Peer(Pattern<IGridProvider>(Root, PatternInterface.Grid).GetItem(row, column));

    // ── Elements ─────────────────────────────────────────────────

    [Fact]
    public void TheGrid_HasItsHeaderAndTheVisibleRowsAsChildren()
    {
        var children = Children(Root);

        Assert.Equal(AutomationControlType.DataGrid, Root.GetAutomationControlType());
        Assert.Equal(AutomationControlType.Header, children[0].GetAutomationControlType());
        Assert.InRange(children.Count, 5, 20); // what fits, not the 100 rows
        Assert.All(children.Skip(1), row => Assert.Equal(AutomationControlType.DataItem, row.GetAutomationControlType()));
        Assert.Equal(["Name", "Age", "City", "Active"], Children(children[0]).Select(h => h.GetName()));

        var cells = Children(children[1]);
        Assert.Equal(["P00", "20", "Oslo", "Active"], cells.Select(c => c.GetName()));
        Assert.Equal("cell", cells[0].GetLocalizedControlType());
        Assert.Same(children[1], cells[0].GetParent());
        Assert.Same(Root, children[1].GetParent());
        Assert.Equal("Name", Children(children[0])[0].GetAutomationId());
    }

    [Fact]
    public void TheGridPattern_CountsAllRows_AndAnswersForRowsOffScreen()
    {
        var grid = Pattern<IGridProvider>(Root, PatternInterface.Grid);
        Assert.Equal((Rows, 4), (grid.RowCount, grid.ColumnCount));

        var cell = Cell(90, 2);
        Assert.Equal("Oslo", cell.GetName());
        Assert.True(cell.IsOffscreen());
        var item = Pattern<IGridItemProvider>(cell, PatternInterface.GridItem);
        Assert.Equal((90, 2, 1, 1), (item.Row, item.Column, item.RowSpan, item.ColumnSpan));
        Assert.Same(Root, Peer(item.ContainingGrid));
        Assert.Equal("P90", Children(cell.GetParent()!)[0].GetName());
        var headers = Pattern<ITableItemProvider>(cell, PatternInterface.TableItem).GetColumnHeaderItems();
        Assert.Equal("City", Peer(Assert.Single(headers)).GetName());

        Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetItem(Rows, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetItem(0, -1));
    }

    [Fact]
    public void TheTablePattern_ListsTheHeaders()
    {
        var table = Pattern<ITableProvider>(Root, PatternInterface.Table);
        Assert.Equal(RowOrColumnMajor.RowMajor, table.RowOrColumnMajor);
        Assert.Equal(4, table.GetColumnHeaders().Length);
        Assert.Empty(table.GetRowHeaders());
    }

    [Fact]
    public void APeer_StaysWithItsRow_WhenTheGridIsSortedAndScrolled()
    {
        var cell = Cell(1, 0);
        Assert.Equal("P01", cell.GetName());

        _grid.DataSource.SetSort(_grid.Columns[0], KumikoSortDirection.Descending);
        Draw();
        Assert.Equal("P01", cell.GetName());
        Assert.Same(cell, Cell(Rows - 2, 0));

        Pattern<IVirtualizedItemProvider>(cell, PatternInterface.VirtualizedItem).Realize();
        Draw();
        Assert.False(cell.IsOffscreen());
        Assert.Contains(cell.GetParent(), Children(Root));
    }

    [Fact]
    public void APeerOfARemovedRow_AnswersNothing_AndItsPatternsFail()
    {
        var cell = Cell(1, 0);
        var value = Pattern<IValueProvider>(cell, PatternInterface.Value);

        _people.RemoveAt(1);
        Draw();

        Assert.Equal("", cell.GetName());
        Assert.False(cell.IsEnabled());
        Assert.Empty(Children(cell));
        Assert.Throws<ElementNotAvailableException>(() => value.Value);
    }

    [Fact]
    public void Peers_OfElementsLongGone_AreDropped()
    {
        _ = Children(Root);
        for (int row = 0; row < Rows; row++)
            for (int column = 0; column < 4; column++) _ = Cell(row, column);
        Assert.True(Peers.Count > KumikoSemanticPeers.MaxUnrealized + 50);

        _grid.DataSource.SetSort(_grid.Columns[0], KumikoSortDirection.Descending);
        Draw();

        Assert.InRange(Peers.Count, KumikoSemanticPeers.MaxUnrealized, KumikoSemanticPeers.MaxUnrealized + 100);
    }

    [Fact]
    public void GroupRows_ExpandAndCollapse_WithLevelAndPosition()
    {
        _grid.DataSource.SetGroupDescriptions([new GroupDescription("City")]);
        Draw();

        var group = Children(Root).First(p => p.GetLevel() == 1);
        Assert.Equal((1, 2), (group.GetPositionInSet(), group.GetSizeOfSet()));
        var expansion = Pattern<IExpandCollapseProvider>(group, PatternInterface.ExpandCollapse);
        Assert.Equal(ExpandCollapseState.Expanded, expansion.ExpandCollapseState);
        _log.Clear();

        expansion.Collapse();
        Draw();

        Assert.Equal(ExpandCollapseState.Collapsed, expansion.ExpandCollapseState);
        Assert.Contains(_log.Properties, p => p.Peer == group &&
            p.Property == ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty && Equals(p.New, ExpandCollapseState.Collapsed));
        Assert.True(_log.StructureChanges > 0);
    }

    // ── Patterns that act ────────────────────────────────────────

    [Fact]
    public void AHeader_Sorts_AndSaysSo()
    {
        var header = Children(Children(Root)[0])[0];
        Assert.Equal("", header.GetItemStatus());
        _log.Clear();

        Pattern<IInvokeProvider>(header, PatternInterface.Invoke).Invoke();
        Draw();

        Assert.Equal(KumikoSortDirection.Ascending, _grid.Columns[0].SortDirection);
        Assert.Equal("sorted ascending", header.GetItemStatus());
        Assert.Contains(_log.Properties, p => p.Peer == header && p.Property == AutomationElementIdentifiers.ItemStatusProperty);
    }

    [Fact]
    public void AValue_IsSetThroughTheGridsEditing_AndReadOnlyCellsRefuse()
    {
        var name = Pattern<IValueProvider>(Cell(0, 0), PatternInterface.Value);
        Assert.False(name.IsReadOnly);
        name.SetValue("Ann");
        Draw();
        Assert.Equal("Ann", _people[0].Name);
        Assert.Equal("Ann", name.Value);

        var age = Pattern<IValueProvider>(Cell(0, 1), PatternInterface.Value);
        Assert.True(age.IsReadOnly);
        Assert.Throws<InvalidOperationException>(() => age.SetValue("5"));
        Assert.Equal(20, _people[0].Age);
    }

    [Fact]
    public void ACheckBoxCell_Toggles()
    {
        var toggle = Pattern<IToggleProvider>(Cell(0, 3), PatternInterface.Toggle);
        Assert.Equal(ToggleState.On, toggle.ToggleState);
        toggle.Toggle();
        Assert.Equal(ToggleState.Off, toggle.ToggleState);
        Assert.False(_people[0].Active);
        Assert.Null(Cell(0, 0).GetPattern(PatternInterface.Toggle));
    }

    [Fact]
    public void Rows_AreSelected_AndTheSelectionIsTold()
    {
        _ = Children(Root);
        var selection = Pattern<ISelectionProvider>(Root, PatternInterface.Selection);
        Assert.True(selection.CanSelectMultiple);
        Assert.Empty(selection.GetSelection());
        var first = Cell(0, 0).GetParent()!;
        var second = Cell(1, 0).GetParent()!;
        Draw();
        _log.Clear();

        Pattern<ISelectionItemProvider>(first, PatternInterface.SelectionItem).Select();
        Draw();
        Assert.Contains((first, AutomationEvents.SelectionItemPatternOnElementSelected), _log.Events);

        Pattern<ISelectionItemProvider>(second, PatternInterface.SelectionItem).AddToSelection();
        Draw();
        Assert.Contains((second, AutomationEvents.SelectionItemPatternOnElementAddedToSelection), _log.Events);
        Assert.Equal([first, second], selection.GetSelection().Select(Peer));

        Pattern<ISelectionItemProvider>(first, PatternInterface.SelectionItem).RemoveFromSelection();
        Draw();
        Assert.Contains((first, AutomationEvents.SelectionItemPatternOnElementRemovedFromSelection), _log.Events);
        Assert.Same(second, Peer(Assert.Single(selection.GetSelection())));
    }

    [Fact]
    public void ARowTheSelectionRuleRejects_HasNoSelectionItemPattern_AndItsBoxIsDisabled()
    {
        _grid.Columns.Add(new KumikoColumn { PropertyName = "check", ColumnType = KumikoColumnType.Selection, Width = 40 });
        _grid.CanSelectItem = item => ((Person)item).City == "Oslo";
        _ = Children(Root);
        Draw();

        var accepted = Cell(0, 0).GetParent()!;
        var rejected = Cell(1, 0).GetParent()!;
        Assert.NotNull(accepted.GetPattern(PatternInterface.SelectionItem));
        Assert.True(Cell(0, 4).IsEnabled());
        Assert.Null(rejected.GetPattern(PatternInterface.SelectionItem));
        Assert.Null(Cell(1, 0).GetPattern(PatternInterface.SelectionItem));
        var box = Cell(1, 4);
        Assert.False(box.IsEnabled());
        Assert.Null(box.GetPattern(PatternInterface.Invoke));
        Assert.Throws<ElementNotEnabledException>(() => Pattern<IToggleProvider>(box, PatternInterface.Toggle).Toggle());
        Assert.True(Cell(1, 0).IsEnabled());
        Assert.Empty(_grid.Selection.SelectedItems);
    }

    [Fact]
    public void AChangeOfTheSelectionRule_IsTold()
    {
        bool locked = true;
        _grid.Columns.Add(new KumikoColumn { PropertyName = "check", ColumnType = KumikoColumnType.Selection, Width = 40 });
        _grid.CanSelectItem = item => !locked || ((Person)item).City == "Oslo";
        _ = Children(Root);
        var row = Cell(1, 0).GetParent()!;
        var box = Cell(1, 4);
        Draw();
        _log.Clear();

        locked = false;
        _grid.RefreshSelectability();
        Draw();

        Assert.Contains(_log.Properties, p => p.Peer == box && p.Property == AutomationElementIdentifiers.IsEnabledProperty && Equals(p.New, true));
        Assert.DoesNotContain(_log.Properties, p => p.Peer == Cell(0, 4));
        Pattern<ISelectionItemProvider>(row, PatternInterface.SelectionItem).Select();
        Assert.Same(_people[1], _grid.SelectedItem);

        _grid.CanSelectItem = item => ((Person)item).City == "Oslo";
        Draw();

        Assert.Null(row.GetPattern(PatternInterface.SelectionItem));
        Assert.Contains(_log.Properties, p => p.Peer == box && p.Property == AutomationElementIdentifiers.IsEnabledProperty && Equals(p.New, false));
        Assert.Null(_grid.SelectedItem);
    }

    [Fact]
    public void ManySelectionChanges_AreOneEvent()
    {
        for (int row = 0; row < 50; row++) _ = Cell(row, 0);
        Draw();
        _log.Clear();

        _grid.Selection.SelectAll();
        Draw();

        Assert.Contains(_log.Events, e => e.Event == AutomationEvents.SelectionPatternOnInvalidated && e.Peer == Root);
        Assert.DoesNotContain(_log.Events, e => e.Event == AutomationEvents.SelectionItemPatternOnElementAddedToSelection);
    }

    [Fact]
    public void AHugeSelection_IsCapped_AndTheStatusHasTheTotal()
    {
        for (int i = 0; i < 1500; i++) _people.Add(new Person { Name = $"Q{i}" });
        _grid.Selection.SelectAll();
        Draw();

        Assert.Equal(KumikoSemanticPeers.MaxSelection, Pattern<ISelectionProvider>(Root, PatternInterface.Selection).GetSelection().Length);
        Assert.Equal($"{Rows + 1500} selected", Root.GetItemStatus());
    }

    [Fact]
    public void TheGrid_Scrolls()
    {
        var scroll = Pattern<IScrollProvider>(Root, PatternInterface.Scroll);
        Assert.True(scroll.VerticallyScrollable);
        Assert.False(scroll.HorizontallyScrollable);
        Assert.Equal((0d, -1d, 100d), (scroll.VerticalScrollPercent, scroll.HorizontalScrollPercent, scroll.HorizontalViewSize));

        scroll.Scroll(ScrollAmount.NoAmount, ScrollAmount.LargeIncrement);
        Assert.InRange(scroll.VerticalScrollPercent, 1, 99);
        scroll.SetScrollPercent(ScrollPatternIdentifiers.NoScroll, 100);
        Assert.Equal(100, scroll.VerticalScrollPercent);
        Draw();
        Assert.Equal("P99", Children(Children(Root)[^1])[0].GetName());
        Assert.Throws<ArgumentOutOfRangeException>(() => scroll.SetScrollPercent(-1, 101));
    }

    [Fact]
    public void Enabled_AndFocusable_FollowTheGrid()
    {
        var cell = Cell(0, 0);
        var scroll = Pattern<IScrollItemProvider>(cell, PatternInterface.ScrollItem);
        Assert.True(cell.IsEnabled());
        Assert.True(cell.IsKeyboardFocusable());
        _grid.InputController.IsEnabled = false;
        Assert.False(cell.IsEnabled());
        Assert.Throws<ElementNotEnabledException>(scroll.ScrollIntoView);
    }

    // ── Frames and modes ─────────────────────────────────────────

    [Fact]
    public void NothingIsMade_UntilAClientAsks_AndOffKeepsOneElement()
    {
        Assert.Null(_grid.GetSemanticTree());
        _ = Root.GetName();
        _ = Root.GetHelpText();
        Draw();
        Assert.Null(_grid.GetSemanticTree());

        _ = Children(Root);
        Assert.NotNull(_grid.GetSemanticTree());

        _grid.AccessibilityTreeMode = KumikoAccessibilityTreeMode.Off;
        Assert.Null(_grid.GetSemanticTree());
        Assert.Null(Root.GetPattern(PatternInterface.Grid));
        Assert.DoesNotContain(Root.GetChildren() ?? [], p => p is KumikoNodePeer);
        Assert.Null(_grid.GetSemanticTree());
        Assert.Equal("Data grid", Root.GetName());

        _grid.AccessibilityTreeMode = KumikoAccessibilityTreeMode.Auto;
        Assert.NotEmpty(Children(Root));
    }

    [Fact]
    public void OnAHeadThatIgnoresVirtualPeers_TheGridStaysOneElement()
    {
        KumikoDataGrid.ShowsVirtualPeers = false;
        Assert.DoesNotContain(Root.GetChildren() ?? [], p => p is KumikoNodePeer);
        Assert.Null(Root.GetPattern(PatternInterface.Grid));
        Assert.Null(_grid.GetSemanticTree());
    }

    [Fact]
    public void TheTreeIsActive_OnlyWhileAClientReadsAndListens()
    {
        _ = Children(Root);
        Assert.True(Peers.IsActive);

        _log.IsListening = false;
        Draw();
        Assert.False(Peers.IsActive);

        _log.IsListening = true;
        Draw();
        Assert.True(Peers.IsActive);
    }

    [Fact]
    public void NameAndHint_OfTheGrid_AreThoseOfTheTree()
    {
        _ = Children(Root);
        _grid.GridDescription = "People";
        _grid.GridHint = "All of them";

        var tree = _grid.GetSemanticTree()!;
        Assert.True(tree.TryGetNode(tree.Root, out var node));
        Assert.Equal(("People", "All of them"), (node.Name, node.Description));
        Assert.Equal("People", Root.GetName());
        Assert.Equal("All of them", Root.GetHelpText());
    }

    [Fact]
    public void AClientsOwnFocusChange_IsNotSentBack()
    {
        var cell = Cell(2, 1);
        Draw();
        _log.Clear();

        cell.SetFocus();
        Draw();

        Assert.Equal(new CellPosition(2, 1), _grid.Selection.CurrentCell);
        Assert.DoesNotContain(_log.Events, e => e.Event == AutomationEvents.AutomationFocusChanged);
    }

    [Fact]
    public void AFrame_PublishesOnceTheThreadIsFree()
    {
        _ = Children(Root);
        Draw();
        UnoTestRuntime.RunPosted();
        _log.Clear();
        _grid.DataSource.SetSort(_grid.Columns[0], KumikoSortDirection.Descending);

        Peers.OnFrameRendered(_grid.DispatcherQueue);
        Peers.OnFrameRendered(_grid.DispatcherQueue);
        Assert.Equal(0, _log.StructureChanges);

        UnoTestRuntime.RunPosted();
        Assert.Equal(1, _log.StructureChanges);
    }

    [Fact]
    public void TheCurrentCell_IsAnnounced_UnlessAClientReadsTheCells()
    {
        _ = Root.GetName();
        _grid.Selection.CurrentCell = new CellPosition(0, 0);
        _log.Clear();
        _grid.AnnounceCurrentCell();
        Assert.Contains("P00", Assert.Single(_log.Notifications));

        _ = Children(Root);
        _log.Clear();
        _grid.AnnounceCurrentCell();
        Assert.Empty(_log.Notifications);

        _log.IsListening = false;
        Draw();
        _grid.AnnounceCurrentCell();
        Assert.Single(_log.Notifications);
    }

    /// <summary>A control that has the keyboard, which a grid outside a window cannot.</summary>
    private sealed partial class FocusedHost(KumikoDataGrid grid) : AutomationPeer, IKumikoPeerHost
    {
        public new bool HasKeyboardFocus { get; set; } = true;
        public AutomationPeer RootPeer => this;
        public KumikoStrings Strings => grid.DataSource.Strings;
        public ScrollState? Scroll => null;
        public void TakeKeyboardFocus() => HasKeyboardFocus = true;
        public void RequestRedraw() { }
        public Windows.Foundation.Rect ToPeerSpace(in KumikoUI.Core.Rendering.KumikoRect bounds) => new(bounds.X + 50, bounds.Y + 60, bounds.Width, bounds.Height);
        public Windows.Foundation.Point FromWindow(Windows.Foundation.Point point) => new(point.X - 50, point.Y - 60);
        public string? GetAutomationId(in KumikoSemanticId id) => null;
        public IRawElementProviderSimple ToProvider(AutomationPeer peer) => ProviderFromPeer(peer);
    }

    [Fact]
    public void AnArrowKey_MovesTheClientToTheCell_OnlyWhileTheGridHasTheKeyboard()
    {
        var engine = (KumikoUI.Core.Kernel.KumikoGridEngine)_grid.Host.Engine;
        var host = new FocusedHost(_grid);
        using var peers = new KumikoSemanticPeers(new KumikoSemanticTree(new KumikoGridElementSource(engine)), host);
        _ = peers.GetChildren(peers.Tree.Root);
        _grid.Selection.CurrentCell = new CellPosition(0, 0);
        peers.Flush();
        _log.Clear();

        engine.HandleKey(new KumikoKeyEventArgs { Key = KumikoKey.Down });
        peers.Flush();
        var focused = Assert.Single(_log.Events, e => e.Event == AutomationEvents.AutomationFocusChanged).Peer;
        Assert.Equal("P01", focused.GetName());
        Assert.True(focused.HasKeyboardFocus());
        Assert.Same(focused, peers.GetFocusedPeer());

        host.HasKeyboardFocus = false;
        _log.Clear();
        engine.HandleKey(new KumikoKeyEventArgs { Key = KumikoKey.Down });
        peers.Flush();
        Assert.DoesNotContain(_log.Events, e => e.Event == AutomationEvents.AutomationFocusChanged);
    }

    [Fact]
    public void BoundsAndHitTest_UseTheWindowsCoordinates()
    {
        var engine = (KumikoUI.Core.Kernel.KumikoGridEngine)_grid.Host.Engine;
        using var peers = new KumikoSemanticPeers(new KumikoSemanticTree(new KumikoGridElementSource(engine)), new FocusedHost(_grid));
        var cell = Children(peers.GetChildren(peers.Tree.Root)[2])[1];
        var bounds = cell.GetBoundingRectangle();

        Assert.True(bounds is { X: >= 50, Y: >= 60, Width: > 0, Height: > 0 });
        Assert.Same(cell, peers.HitTest(cell.GetClickablePoint()));
        Assert.Null(peers.HitTest(new Windows.Foundation.Point(0, 0)));
    }

    [Theory]
    [InlineData(10, 20, 1)] // the window's own units
    [InlineData(20, 40, 2)] // pixels of the window
    [InlineData(520, 340, 2)] // pixels of the screen
    public void AnElementsBounds_FollowTheSpaceTheControlsPeerAnswersIn(double x, double y, double scale)
    {
        var whole = new Windows.Foundation.Rect(10, 20, 400, 300);
        var reported = new Windows.Foundation.Rect(x, y, 400 * scale, 300 * scale);
        var cell = KumikoPeerGeometry.FromReported(new(60, 50, 100, 30), whole, reported, 2, new(800, 600));
        Assert.Equal(new Windows.Foundation.Rect(x + 50 * scale, y + 30 * scale, 100 * scale, 30 * scale), cell);

        // Scrolled partly out of the window on the left: a peer reports only what is inside
        whole = new Windows.Foundation.Rect(-100, 20, 400, 300);
        reported = new Windows.Foundation.Rect(x, y, 300 * scale, 300 * scale);
        cell = KumikoPeerGeometry.FromReported(new(60, 50, 100, 30), whole, reported, 2, new(800, 600));
        Assert.Equal(new Windows.Foundation.Rect(x + 60 * scale, y + 30 * scale, 100 * scale, 30 * scale), cell);
    }

    [Fact]
    public void AnEmptyGrid_HasTheEmptyViewsTextInItsTree_UnlessItHasAHintOfItsOwn()
    {
        _ = Children(Root);
        var source = (KumikoGridElementSource)Peers.Tree.Source;
        Assert.Null(source.Description);

        _people.Clear();
        Draw();
        Assert.Equal(_grid.DataSource.Strings.EmptyViewNoItems, source.Description);
        _grid.EmptyViewText = "Nothing yet";
        Assert.Equal("Nothing yet", source.Description);
        _grid.GridHint = "A list";
        Assert.Equal("A list", source.Description);
    }
}
