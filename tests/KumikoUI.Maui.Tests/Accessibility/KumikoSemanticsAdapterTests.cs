using System.Collections.ObjectModel;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Maui.Accessibility;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace KumikoUI.Maui.Tests.Accessibility;

/// <summary>
/// What the Android, iOS and Mac Catalyst adapters share (#456): the flat list of elements and their words over a real
/// <see cref="KumikoDataGrid"/>, when changes are published, and where the reading position goes. The native part is a fake.
/// </summary>
public sealed class KumikoSemanticsAdapterTests : IDisposable
{
    public sealed class Person
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public string City { get; set; } = "";
        public bool Active { get; set; }
    }

    private sealed class Adapter(IKumikoSemanticsOwner owner) : KumikoSemanticsAdapter(owner)
    {
        public bool Listening { get; set; } = true;
        public bool Inside { get; set; }
        public bool Moves { get; set; } = true;
        public bool Disposed { get; private set; }
        public List<KumikoSemanticsChangeKind> Published { get; } = [];
        public List<KumikoSemanticId> MovedTo { get; } = [];

        public KumikoSpokenElements Spoken => Elements!;

        protected override bool IsListening => Listening;
        protected override bool IsReaderInside => Inside;

        protected override bool MoveReader(in KumikoSemanticId id)
        {
            if (Moves) MovedTo.Add(id);
            return Moves;
        }

        protected override void Publish(in KumikoSemanticsChange change) => Published.Add(change.Kind);

        public override void Dispose()
        {
            Disposed = true;
            base.Dispose();
        }
    }

    private readonly SKSurface _surface = SKSurface.Create(new SKImageInfo(400, 300));
    private readonly KumikoDataGrid _grid;
    private readonly Adapter _adapter;

    public KumikoSemanticsAdapterTests()
    {
        _grid = new KumikoDataGrid
        {
            RenderMode = KumikoRenderMode.Software,
            Columns =
            [
                new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 100 },
                new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 80, IsReadOnly = true },
                new KumikoColumn { Header = "City", PropertyName = "City", Width = 90 },
                new KumikoColumn { Header = "Active", PropertyName = "Active", Width = 70, ColumnType = KumikoColumnType.Boolean },
            ],
            ItemsSource = new ObservableCollection<Person>(Enumerable.Range(0, 100).Select(i => new Person
            {
                Name = $"P{i:00}", Age = 20 + i % 5, City = i % 2 == 0 ? "Oslo" : "Rome", Active = i % 3 == 0,
            })),
            AnnounceChanges = false, // the screen reader has no implementation in the test host
        };
        _adapter = new Adapter(_grid);
        _grid.SetSemanticsAdapter(() => _adapter);
        Draw();
    }

    public void Dispose() => _surface.Dispose();

    private void Draw()
    {
        var view = Assert.IsType<SKCanvasView>(((Grid)_grid.Content).Children[0]);
        ((ISKCanvasView)view).OnPaintSurface(new SKPaintSurfaceEventArgs(_surface, new SKImageInfo(400, 300)));
    }

    private KumikoSemanticTree Tree => _grid.GetSemanticTree()!;

    private KumikoSemanticId Cell(int row, int column)
    {
        _ = _adapter.Spoken;
        return Tree.GetItem(Tree.Root, row + 1, column);
    }

    private KumikoSemanticId Header(int column)
    {
        _ = _adapter.Spoken;
        return Tree.GetItem(Tree.Root, 0, column);
    }

    private KumikoSpokenElement Say(KumikoSemanticId id)
    {
        Assert.True(_adapter.Spoken.TryDescribe(id, out var element));
        return element;
    }

    private string[] Actions(KumikoSemanticId id)
    {
        var actions = new List<KumikoSpokenAction>();
        _adapter.Spoken.GetActions(id, actions);
        return [.. actions.Select(action => action.Label)];
    }

    private void Move(CellPosition cell, KumikoKey key)
    {
        _grid.Selection.CurrentCell = cell;
        Draw();
        _grid.Host.Engine.HandleKey(new KumikoKeyEventArgs { Key = key });
        Draw();
    }

    [Fact]
    public void ARowTheSelectionRuleRejects_IsNotOfferedForSelection_AndItsBoxIsDisabled()
    {
        _grid.Columns.Add(new KumikoColumn { PropertyName = "check", ColumnType = KumikoColumnType.Selection, Width = 40 });
        _grid.CanSelectItem = item => ((Person)item).City == "Oslo";
        Draw();
        const KumikoSemanticActions Select = KumikoSemanticActions.Select | KumikoSemanticActions.AddToSelection;

        Assert.Equal(Select, _adapter.Spoken.GetSelectionActions(Say(Cell(0, 0)).Node) & Select);
        Assert.Equal(KumikoSemanticActions.None, _adapter.Spoken.GetSelectionActions(Say(Cell(1, 0)).Node));
        Assert.False(_adapter.Spoken.Perform(Cell(1, 0), KumikoSemanticActions.AddToSelection));
        Assert.False(_adapter.Spoken.Perform(Cell(1, 0), KumikoSemanticActions.Select));

        var box = Say(Cell(1, 4)).Node;
        Assert.True(box.States.HasFlag(KumikoSemanticStates.Disabled));
        Assert.Equal(KumikoSemanticActions.None, box.Actions & KumikoSemanticActions.Toggle);
        _adapter.Spoken.Activate(Cell(1, 4));
        Assert.Empty(_grid.Selection.SelectedItems);
        Assert.True(_adapter.Spoken.Activate(Cell(0, 4)));
        Assert.Single(_grid.Selection.SelectedItems);
        Assert.Equal(KumikoSemanticActions.RemoveFromSelection,
            _adapter.Spoken.GetSelectionActions(Say(Cell(0, 0)).Node) & KumikoSemanticActions.RemoveFromSelection);
    }

    [Fact]
    public void AChangeOfTheSelectionRule_IsPublished()
    {
        _ = Cell(0, 0);
        Draw();
        Tree.Flush();
        _adapter.Published.Clear();

        _grid.CanSelectItem = item => ((Person)item).City == "Oslo";
        Draw();
        Tree.Flush();

        Assert.Contains(_adapter.Published, kind => kind.HasFlag(KumikoSemanticsChangeKind.State));
        Assert.Equal(KumikoSemanticActions.None, _adapter.Spoken.GetSelectionActions(Say(Cell(1, 0)).Node));
    }

    [Fact]
    public void TheOldAdapter_Disposed_BeforeTheNewOneIsMade()
    {
        _ = _adapter.Spoken;
        Assert.NotNull(_grid.GetSemanticTree());
        Adapter? made = null;
        _grid.SetSemanticsAdapter(() =>
        {
            Assert.True(_adapter.Disposed);
            Assert.Null(_grid.GetSemanticTree());
            return made = new Adapter(_grid);
        });
        Assert.NotNull(made);
        Assert.False(made.Disposed);
    }

    // ── Elements ─────────────────────────────────────────────────

    [Fact]
    public void Elements_AreTheHeadersAndCellsOnScreen_RowByRow_WithoutTheRows()
    {
        var elements = _adapter.Spoken.Elements;

        Assert.DoesNotContain(elements, id => id.Role is KumikoSemanticRole.Row or KumikoSemanticRole.HeaderRow or KumikoSemanticRole.Grid);
        Assert.Equal(["Name", "Age", "City", "Active"], elements.Take(4).Select(id => Say(id).Label));
        Assert.Equal(["P00", "20", "Oslo", "Active"], elements.Skip(4).Take(4).Select(id => Say(id).Label));
        Assert.InRange(elements.Count, 12, 60); // not the 400 cells of the data
        Assert.All(elements, id => Assert.True(Say(id).Node.Bounds is { Width: > 0, Height: > 0 }));
        for (int i = 0; i < elements.Count; i++) Assert.Equal(i, _adapter.Spoken.IndexOf(elements[i]));
    }

    [Fact]
    public void AnElement_KeepsItsHandle_WhenTheGridIsSorted()
    {
        var first = Cell(0, 0);
        int handle = Tree.GetHandle(first);

        _grid.DataSource.SetSort(_grid.Columns[1], KumikoSortDirection.Ascending);
        Draw();

        Assert.Equal(handle, Tree.GetHandle(Cell(0, 0)));
        Assert.Equal("P00", Say(first).Label);
    }

    [Fact]
    public void HitTest_FindsTheCell_AndNothingOutside()
    {
        var bounds = Say(Cell(1, 2)).Node.Bounds;

        Assert.Equal(Cell(1, 2), _adapter.Spoken.HitTest(bounds.X + 5, bounds.Y + 5));
        Assert.True(_adapter.Spoken.HitTest(-10, -10).IsEmpty);
    }

    [Fact]
    public void WhileAPopupIsOpen_OnlyItsElementsAreThere()
    {
        Assert.True(_adapter.Spoken.Perform(Header(2), KumikoSemanticActions.OpenFilter));
        Draw();

        var elements = _adapter.Spoken.Elements;
        Assert.NotEmpty(elements);
        Assert.DoesNotContain(elements, id => id.Role is KumikoSemanticRole.Cell or KumikoSemanticRole.ColumnHeader);
        Assert.Contains(elements, id => Say(id).Label == "Oslo");
    }

    [Fact]
    public void TheOpenEditor_StandsForItsCell()
    {
        var cell = Cell(0, 0);
        Assert.True(_adapter.Spoken.Perform(cell, KumikoSemanticActions.BeginEdit));
        Draw();

        Assert.Equal(-1, _adapter.Spoken.IndexOf(cell));
        var editor = Say(Tree.Focused);
        Assert.Equal(KumikoSemanticRole.TextBox, editor.Node.Role);
        Assert.Equal(("Name", "P00"), (editor.Label, editor.Value));
        Assert.True(_adapter.Spoken.IndexOf(Tree.Focused) >= 0);
    }

    // ── Words ────────────────────────────────────────────────────

    [Fact]
    public void States_AreSaid()
    {
        Assert.Equal("checked", Say(Cell(0, 3)).State);
        Assert.Equal("not checked", Say(Cell(1, 3)).State);
        Assert.Null(Say(Cell(0, 0)).State);

        _grid.DataSource.SetSort(_grid.Columns[0], KumikoSortDirection.Descending);
        _grid.DataSource.SetColumnFilter(_grid.Columns[0],
            new FilterDescription(_grid.Columns[0]) { SelectedValues = new HashSet<string> { "P01", "P02" } });
        Draw();
        Assert.Equal("sorted descending, filtered", Say(Header(0)).State);
    }

    [Fact]
    public void AGroupHeader_SaysItsStateLevelAndPosition_AndOffersToCollapse()
    {
        _grid.DataSource.AddGroupDescription(new GroupDescription("City"));
        Draw();

        var header = _adapter.Spoken.Elements.First(id => Say(id).Label.StartsWith("City: Oslo", StringComparison.Ordinal));
        Assert.Equal("expanded, level 1, 1 of 2", Say(header).State);
        Assert.Contains("Collapse", Actions(header));

        Assert.True(_adapter.Spoken.Activate(header));
        Draw();
        Assert.Equal("collapsed, level 1, 1 of 2", Say(header).State);
    }

    [Fact]
    public void TheGridsStrings_AreUsed()
    {
        _grid.DataSource.Strings = new KumikoStrings { CheckStateChecked = "an", AccessibleActionEdit = "Bearbeiten" };
        Draw();

        Assert.Equal("an", Say(Cell(0, 3)).State);
        Assert.Contains("Bearbeiten", Actions(Cell(0, 0)));
    }

    // ── Actions ──────────────────────────────────────────────────

    [Fact]
    public void ACell_OffersWhatItsRowCanDo()
    {
        Assert.Equal(["Edit"], Actions(Cell(1, 0)));
        Assert.Empty(Actions(Cell(1, 1))); // read-only

        _grid.Selection.Mode = KumikoSelectionMode.Extended;
        Assert.True(_adapter.Spoken.Perform(Cell(1, 1), KumikoSemanticActions.AddToSelection));
        Assert.True(_adapter.Spoken.Perform(Cell(2, 1), KumikoSemanticActions.AddToSelection));
        Assert.Equal([1, 2], _grid.Selection.SelectedRows.Order());
        Assert.False(_adapter.Spoken.Perform(Cell(1, 1), KumikoSemanticActions.SetValue, "1")); // not the row's, not the cell's
    }

    [Fact]
    public void AHeader_Sorts_WhenActivated()
    {
        Assert.Contains("Sort", Actions(Header(0)));
        Assert.True(_adapter.Spoken.Activate(Header(0)));
        Assert.Equal(KumikoSortDirection.Ascending, _grid.Columns[0].SortDirection);
    }

    [Fact]
    public void ActivatingACell_MakesItCurrent_AndAgain_EditsIt()
    {
        var cell = Cell(2, 0);
        Assert.Null(Say(cell).Hint);

        Assert.True(_adapter.Spoken.Activate(cell));
        Assert.Equal(new CellPosition(2, 0), _grid.Selection.CurrentCell);
        if (!_grid.EditSession.IsEditing)
        {
            Assert.Equal("Double-tap to edit.", Say(cell).Hint);
            Assert.True(_adapter.Spoken.Activate(cell));
        }
        Assert.True(_grid.EditSession.IsEditing);
    }

    // ── Frames and focus ─────────────────────────────────────────

    [Fact]
    public void TheTree_IsMadeWhenAskedFor_AndOffTakesItAway()
    {
        Assert.Null(_grid.GetSemanticTree());
        _ = _adapter.Spoken;
        Assert.NotNull(_grid.GetSemanticTree());

        _grid.AccessibilityTreeMode = KumikoAccessibilityTreeMode.Off;
        Assert.True(_adapter.Disposed);
        Assert.Null(_grid.GetSemanticTree());
        Assert.False(_adapter.SpeaksCurrentCell);
        Draw();
    }

    [Fact]
    public void Changes_ArePublishedAfterAFrame_OnlyWhileSomethingListens()
    {
        _ = _adapter.Spoken;
        Draw();
        _adapter.Published.Clear();

        _grid.DataSource.SetSort(_grid.Columns[1], KumikoSortDirection.Descending);
        Draw();
        Assert.Contains(_adapter.Published, kind => (kind & KumikoSemanticsChangeKind.Structure) != 0);

        _adapter.Published.Clear();
        _adapter.Listening = false;
        _grid.DataSource.SetSort(_grid.Columns[1], KumikoSortDirection.Ascending);
        Draw();
        Assert.Empty(_adapter.Published);
        Assert.Equal("20", Say(Cell(0, 1)).Label); // still answers when asked
    }

    [Fact]
    public void AFrame_WithNothingListening_AllocatesNothing()
    {
        _adapter.Listening = false;
        foreach (bool asked in (bool[])[false, true])
        {
            if (asked) _ = _adapter.Spoken.Elements;
            for (int i = 0; i < 20; i++) _adapter.OnFrameRendered();
            long least = long.MaxValue;
            for (int attempt = 0; attempt < 5 && least > 0; attempt++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 50; i++) _adapter.OnFrameRendered();
                least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            Assert.Equal(0, least);
        }
    }

    [Fact]
    public void TheReader_FollowsTheKeyboard()
    {
        _ = _adapter.Spoken;
        Draw();

        Move(new CellPosition(0, 0), KumikoKey.Down);

        Assert.Equal(Cell(1, 0), Assert.Single(_adapter.MovedTo));
        Assert.True(_adapter.SpeaksCurrentCell);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Code_MovesTheReader_OnlyWhenItIsInTheGrid(bool inside)
    {
        _ = _adapter.Spoken;
        Draw();
        _adapter.Inside = inside;

        _grid.Selection.CurrentCell = new CellPosition(3, 1);
        Draw();

        Assert.Equal(inside ? 1 : 0, _adapter.MovedTo.Count);
        Assert.Equal(inside, _adapter.SpeaksCurrentCell);
    }

    [Fact]
    public void TheReadersOwnMove_IsNotSentBack()
    {
        _ = _adapter.Spoken;
        Draw();

        Assert.True(_adapter.Spoken.Perform(Cell(2, 1), KumikoSemanticActions.Focus));
        Draw();

        Assert.Empty(_adapter.MovedTo);
        Assert.True(_adapter.SpeaksCurrentCell);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheCurrentCell_IsAnnounced_UnlessTheReaderSaysIt(bool moves)
    {
        _ = _adapter.Spoken;
        Draw();
        _adapter.Moves = moves;
        Move(new CellPosition(0, 0), KumikoKey.Down);
        _grid.AnnounceChanges = true;

        // The test host has no screen reader to announce with, so an announcement throws
        var error = Record.Exception(_grid.AnnounceCurrentCell);
        Assert.Equal(moves, error is null);
    }

    [Fact]
    public void WithoutAnAssistiveTechnology_TheCurrentCellIsAnnounced_AsBefore()
    {
        _grid.Selection.CurrentCell = new CellPosition(1, 1);
        Draw();
        _grid.AnnounceChanges = true;

        Assert.NotNull(Record.Exception(_grid.AnnounceCurrentCell));
        Assert.Null(_grid.GetSemanticTree());
    }

    [Fact]
    public void TheDescriptionAndHint_ReachTheTree()
    {
        _ = _adapter.Spoken;
        _grid.GridDescription = "People";
        _grid.GridHint = "All of them";

        Assert.True(Tree.TryGetNode(Tree.Root, out var root));
        Assert.Equal(("People", "All of them"), (root.Name, root.Description));
    }
}
