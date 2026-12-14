using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Input;

namespace KumikoUI.Core.Tests.Editing;

/// <summary>
/// The new-item row (#348): <see cref="KumikoSource.NewRowPosition"/> shows a row that adds an item in place, and the item
/// is in the collection only once its row committed.
/// </summary>
public class NewItemRowTests
{
    private class Person
    {
        [Required]
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public bool Active { get; set; }
        public string City { get; set; } = "";
    }

    private sealed class EditablePerson : Person, IEditableObject
    {
        public List<string> Calls { get; } = new();
        public void BeginEdit() => Calls.Add("Begin");
        public void CancelEdit() => Calls.Add("Cancel");
        public void EndEdit() => Calls.Add("End");
    }

    private sealed class NoDefault(string name) : Person
    {
        public string Given { get; } = name;
    }

    private sealed class Fixture
    {
        public InputGrid Grid { get; }
        public IEnumerable Items { get; }
        public ObservableCollection<Person> People => (ObservableCollection<Person>)Items;
        public KumikoColumn Name { get; } = new() { Header = "Name", PropertyName = "Name", Width = 60 };
        public KumikoColumn Age { get; } = new() { Header = "Age", PropertyName = "Age", Width = 60, ColumnType = KumikoColumnType.Numeric };
        public KumikoColumn Active { get; } = new() { Header = "Active", PropertyName = "Active", Width = 60, ColumnType = KumikoColumnType.Boolean };
        public KumikoColumn City { get; } = new() { Header = "City", PropertyName = "City", Width = 60 };
        public List<KumikoNewItemCommittedEventArgs> Added { get; } = new();
        public List<KumikoRowEditEndedEventArgs> Ended { get; } = new();
        public List<CellValidationEventArgs> Refused { get; } = new();
        public List<string> Announced { get; } = new();

        public Fixture(KumikoNewRowPosition position = KumikoNewRowPosition.Bottom, int rows = 3, IEnumerable? items = null,
            Action<Fixture>? configure = null)
        {
            Items = items ?? new ObservableCollection<Person>(Enumerable.Range(0, rows).Select(i => Person(i)));
            Grid = new InputGrid(0);
            Grid.Source.SetColumns(new[] { Name, Age, Active, City });
            Grid.Source.SetItems(Items);
            Grid.Source.NewRowPosition = position;
            Grid.Selection.FollowRowEdits(Grid.Edit); // what KumikoGridEngine does
            Grid.Edit.NewItemCommitted += (_, e) => Added.Add(e);
            Grid.Edit.RowEditEnded += (_, e) => Ended.Add(e);
            Grid.Edit.ValidationFailed += (_, e) => Refused.Add(e);
            Grid.Edit.EditorAnnouncementRequested += Announced.Add;
            Grid.Input.AnnouncementRequested += Announced.Add;
            configure?.Invoke(this);
            Grid.Render();
        }

        public static Person Person(int i) => new() { Name = $"P{i}", Age = 30 + i, City = i % 2 == 0 ? "Oslo" : "Rome" };
        public EditSession Edit => Grid.Edit;

        /// <summary>The middle of the new-item row in the last frame.</summary>
        public float RowY => NewRowLayout.GetCellBounds(Grid.Source, Grid.Style, Grid.Scroll, 0).Y + 18;

        public List<string?> Texts() => Grid.RenderRecorded().Texts.Select(t => t.Text).ToList();
        public void Type(string text) { foreach (char c in text) Grid.Type(c); }
        public KumikoColumn? Editing => Edit.EditColumn;
    }

    // ── The default ───────────────────────────────────────────────

    [Fact]
    public void None_IsTheDefault_AndNothingIsShown()
    {
        Assert.Equal(KumikoNewRowPosition.None, new KumikoSource().NewRowPosition);
        var f = new Fixture(KumikoNewRowPosition.None);
        Assert.DoesNotContain(f.Texts(), t => t == f.Grid.Source.Strings.NewRowPlaceholder);
        f.Grid.Select(2, 0);
        f.Grid.Key(KumikoKey.Down);
        Assert.Equal(2, f.Grid.Selection.CurrentCell.Row);
        Assert.False(f.Edit.BeginAddNew(f.Grid.Source));
        Assert.False(f.Edit.IsNewItemPending);
    }

    // ── Where it is ───────────────────────────────────────────────

    [Fact]
    public void Bottom_FollowsTheLastRow_AndIsNotCounted()
    {
        var none = new Fixture(KumikoNewRowPosition.None);
        var f = new Fixture();

        Assert.Contains(f.Grid.Source.Strings.NewRowPlaceholder, f.Texts());
        Assert.Equal(none.Grid.Scroll.ContentHeight + 36, f.Grid.Scroll.ContentHeight);
        Assert.Equal(3, f.Grid.Source.RowCount);
        Assert.Equal(HitRegion.NewItemRow, f.Grid.Hit(10, f.Grid.RowY(3)).Region);
        Assert.Equal(-1, f.Grid.Hit(10, f.Grid.RowY(3)).RowIndex);
        Assert.Equal(HitRegion.Cell, f.Grid.Hit(10, f.Grid.RowY(2)).Region);
    }

    [Fact]
    public void Top_IsFixedBetweenTheHeaderAndTheRows()
    {
        var f = new Fixture(KumikoNewRowPosition.Top, rows: 30);

        Assert.Equal(HitRegion.NewItemRow, f.Grid.Hit(10, f.Grid.RowY(0)).Region);
        Assert.Equal(0, f.Grid.Hit(10, f.Grid.RowY(1)).RowIndex);
        f.Grid.Scroll.ScrollTo(0, 72);
        f.Grid.Render();
        Assert.Equal(HitRegion.NewItemRow, f.Grid.Hit(10, f.Grid.RowY(0)).Region);
        Assert.Equal(2, f.Grid.Hit(10, f.Grid.RowY(1)).RowIndex);

        f.Grid.Select(0, 0); // scrolling a row into view counts the fixed row
        f.Grid.Key(KumikoKey.End, InputModifiers.Control);
        f.Grid.Render();
        Assert.Equal(29, f.Grid.Hit(10, 250).RowIndex);
    }

    [Theory]
    [InlineData(KumikoNewRowPosition.Top)]
    [InlineData(KumikoNewRowPosition.Bottom)]
    public void WithGroupingSummariesAndFrozenRows_TheRowStaysWhereItIsHit(KumikoNewRowPosition position)
    {
        var f = new Fixture(position, configure: x =>
        {
            x.Grid.Scroll.ViewportHeight = 600;
            x.Grid.Source.AddTableSummaryRow(Summary("top", SummaryPosition.Top));
            x.Grid.Source.AddTableSummaryRow(Summary("bottom", SummaryPosition.Bottom));
            x.Grid.Source.FrozenRowCount = 1;
        });
        Assert.Equal(HitRegion.NewItemRow, f.Grid.Hit(10, f.RowY).Region);
        Assert.Equal(HitRegion.TableSummaryRow, f.Grid.Hit(10, 58).Region);

        f.Grid.Source.AddGroupDescription(new GroupDescription("City"));
        f.Grid.Render();
        Assert.Equal(HitRegion.NewItemRow, f.Grid.Hit(10, f.RowY).Region);
        f.Grid.Tap(10, f.RowY);
        f.Grid.Render();
        Assert.True(f.Edit.IsNewItemPending);
        Assert.Equal(f.RowY - 18, f.Edit.ActiveEditor!.Bounds.Y);
    }

    private static TableSummaryRow Summary(string name, SummaryPosition position) => new(name)
    {
        Position = position, Columns = { new SummaryColumnDescription("Age", SummaryType.Sum) },
    };

    [Fact]
    public void AnEmptyGrid_ShowsTheRowAboveTheEmptyView_AndStartsFromTheKeyboard()
    {
        var f = new Fixture(rows: 0);
        var texts = f.Texts();
        Assert.Contains(f.Grid.Source.Strings.NewRowPlaceholder, texts);

        f.Grid.Key(KumikoKey.Down);
        f.Grid.Key(KumikoKey.Enter);
        f.Type("Ann");
        Assert.True(f.Edit.CommitRowEdit(f.Grid.Source));
        Assert.Equal("Ann", Assert.Single(f.People).Name);
    }

    // ── When it is hidden ─────────────────────────────────────────

    public static TheoryData<string, IEnumerable> ListsThatCannotGrow => new()
    {
        { "array", new[] { Fixture.Person(0) } },
        { "read-only", new ReadOnlyObservableCollection<Person>(new ObservableCollection<Person> { Fixture.Person(0) }) },
        { "enumerable", Enumerable.Range(0, 2).Select(Fixture.Person) },
        { "fixed size", ArrayList.FixedSize(new ArrayList { Fixture.Person(0) }) },
    };

    [Theory]
    [MemberData(nameof(ListsThatCannotGrow))]
    public void AListThatCannotGrow_HidesTheRow(string kind, IEnumerable items)
    {
        var f = new Fixture(items: items);
        Assert.False(f.Grid.Source.IsNewRowShown, kind);
        Assert.DoesNotContain(f.Grid.Source.Strings.NewRowPlaceholder, f.Texts());
        Assert.False(f.Edit.BeginAddNew(f.Grid.Source));
    }

    [Fact]
    public void ADataView_HidesTheRow_SinceOnlyTheViewCanCreateItsRows()
    {
        var table = new System.Data.DataTable { Columns = { "Name" } };
        table.Rows.Add("a");
        Assert.False(new Fixture(items: table.DefaultView).Grid.Source.IsNewRowShown);
    }

    [Fact]
    public void AReadOnlyGrid_HidesTheRow_AndDropsTheItemBeingAdded()
    {
        var f = new Fixture();
        _ = new KumikoGridEngine(f.Grid.Renderer, f.Grid.Input, f.Grid.Source, f.Grid.Scroll, f.Grid.Selection, f.Edit, f.Grid.Style);
        Assert.True(f.Grid.Source.IsNewRowShown);
        f.Grid.Tap(10, f.RowY);
        f.Type("x");
        f.Edit.IsReadOnly = true;

        Assert.False(f.Grid.Source.IsNewRowShown);
        Assert.False(f.Edit.IsNewItemPending);
        Assert.Equal(3, f.People.Count);
        Assert.DoesNotContain(f.Grid.Source.Strings.NewRowPlaceholder, f.Texts());
        f.Edit.IsReadOnly = false;
        Assert.True(f.Grid.Source.IsNewRowShown);
    }

    [Fact]
    public void HidingTheRow_EndsTheItemBeingAdded()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Type("x");
        f.Grid.Source.NewRowPosition = KumikoNewRowPosition.None;
        Assert.Equal("x", f.People[^1].Name); // as leaving the row does
        Assert.False(f.Edit.IsNewItemPending);
    }

    // ── Adding an item ────────────────────────────────────────────

    [Fact]
    public void ATap_StartsAnItemInItsFirstEditableCell_OutsideTheCollection()
    {
        var f = new Fixture(configure: x => x.Name.IsReadOnly = true);
        f.Grid.Tap(10, f.RowY);

        Assert.True(f.Edit.IsNewItemPending);
        Assert.True(f.Edit.IsRowEditing);
        Assert.Same(f.Edit.RowEditItem, f.Edit.PendingNewItem);
        Assert.Same(f.Age, f.Editing);
        Assert.Equal(3, f.People.Count);
        Assert.Equal(3, f.Grid.Source.RowCount);
        Assert.False(f.Grid.Selection.CurrentCell.IsValid);
        Assert.Contains("New row", f.Announced);
    }

    [Fact]
    public void EnterWalksTheCells_AndAddsTheItemOnceAfterTheLast()
    {
        var f = new Fixture();
        var order = new List<string>();
        f.People.CollectionChanged += (_, _) => order.Add("inserted");
        f.Edit.RowValidating += (_, e) =>
        {
            Assert.Equal(-1, e.RowIndex);
            order.Add("validating");
        };
        f.Edit.RowEditEnded += (_, _) => order.Add("ended");
        f.Edit.NewItemCommitted += (_, _) => order.Add("committed");

        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        f.Grid.Key(KumikoKey.Enter);
        Assert.Same(f.Age, f.Editing);
        f.Type("7");
        f.Grid.Key(KumikoKey.Enter);
        Assert.False(f.Edit.IsEditing); // a check box has no editor
        Assert.Equal(2, f.Grid.Selection.NewRowColumn);
        f.Grid.Key(KumikoKey.Space);
        f.Grid.Key(KumikoKey.Enter);
        Assert.Same(f.City, f.Editing);
        f.Type("Bonn");
        Assert.Equal(3, f.People.Count);
        f.Grid.Key(KumikoKey.Enter);

        var person = f.People[^1];
        Assert.Equal(("Ann", 7, true, "Bonn"), (person.Name, person.Age, person.Active, person.City));
        Assert.Equal(new[] { "validating", "inserted", "ended", "committed" }, order);
        var added = Assert.Single(f.Added);
        Assert.Same(person, added.DataItem);
        Assert.Equal(3, added.SourceIndex);
        Assert.True(Assert.Single(f.Ended).Committed);
        Assert.Equal(4, f.Ended[0].Changes.Count);
        Assert.Contains("Row added", f.Announced);
        Assert.True(f.Grid.Selection.IsNewRowCurrent); // ready for the next one
        Assert.False(f.Edit.IsRowEditing);
    }

    [Fact]
    public void Tab_WalksAndCommits_ThenLeavesTheGrid()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        Assert.True(f.Grid.Input.WouldHandleTab(f.Grid.Selection, f.Grid.Source, backwards: false));
        for (int i = 0; i < 4; i++) Assert.True(f.Grid.Key(KumikoKey.Tab).Handled);
        Assert.Equal(4, f.People.Count);
        Assert.False(f.Grid.Input.WouldHandleTab(f.Grid.Selection, f.Grid.Source, backwards: false));
        Assert.False(f.Grid.Key(KumikoKey.Tab).Handled);
    }

    [Fact]
    public void ShiftTab_GoesBack_AndBeforeTheFirstCellLeavesTheGrid()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Grid.Key(KumikoKey.Tab);
        Assert.Same(f.Age, f.Editing);
        f.Grid.Key(KumikoKey.Tab, InputModifiers.Shift);
        Assert.Same(f.Name, f.Editing);
        Assert.False(f.Grid.Key(KumikoKey.Tab, InputModifiers.Shift).Handled);
        Assert.False(f.Edit.IsNewItemPending); // nothing was entered
        Assert.Equal(3, f.People.Count);
    }

    [Fact]
    public void CtrlEnter_AddsTheItemFromAnyCell()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        f.Grid.Key(KumikoKey.Enter, InputModifiers.Control);
        Assert.Equal("Ann", f.People[^1].Name);
        Assert.True(f.Grid.Selection.IsNewRowCurrent);
    }

    [Fact]
    public void Typing_OnTheRow_StartsTheItemWithTheCharacter()
    {
        var f = new Fixture();
        f.Grid.Select(2, 0);
        f.Grid.Key(KumikoKey.Down);
        Assert.True(f.Grid.Selection.IsNewRowCurrent);
        f.Grid.Type('Z');
        Assert.Equal("Z", ((DrawnTextBox)f.Edit.ActiveEditor!).Text);
    }

    [Fact]
    public void TheEditorIsPlacedOnTheRow_AndDrawnEveryFrame()
    {
        var f = new Fixture(rows: 20);
        f.Grid.Key(KumikoKey.End, InputModifiers.Control);
        f.Grid.Select(19, 0);
        f.Grid.Key(KumikoKey.Down);
        f.Grid.Key(KumikoKey.Enter);
        f.Grid.Render();
        var bounds = f.Edit.ActiveEditor!.Bounds;
        Assert.True(f.Edit.ActiveEditor.IsVisible);
        Assert.Equal(256f, bounds.Bottom); // scrolled to the end of the content
        Assert.Equal(HitRegion.NewItemRow, f.Grid.Hit(70, bounds.Y + 5).Region);

        f.Grid.Scroll.ScrollTo(0, 0);
        f.Grid.Render();
        Assert.False(f.Edit.ActiveEditor.IsVisible);
    }

    [Fact]
    public void ATapOnAnotherCell_OfTheItem_MovesThere_AndACheckBoxToggles()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        f.Grid.Tap(200, f.RowY);
        Assert.Same(f.City, f.Editing);
        Assert.Equal("Ann", ((Person)f.Edit.PendingNewItem!).Name);
        f.Grid.Tap(150, f.RowY); // the check box of Active
        Assert.True(((Person)f.Edit.PendingNewItem!).Active);
        Assert.False(f.Edit.IsEditing);
        Assert.Equal(3, f.People.Count);
    }

    [Fact]
    public void ThePendingCells_ShowTheValues()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        f.Grid.Key(KumikoKey.Tab);
        var texts = f.Texts();
        Assert.Contains("Ann", texts);
        Assert.DoesNotContain(f.Grid.Source.Strings.NewRowPlaceholder, texts);

        f.Edit.CellValueChanged += (_, _) => ((Person)f.Edit.PendingNewItem!).City = "Derived";
        f.Type("5");
        f.Grid.Key(KumikoKey.Tab);
        Assert.Contains("Derived", f.Texts());
    }

    // ── Leaving the row ───────────────────────────────────────────

    [Fact]
    public void Escape_ClosesTheEditor_ThenDropsTheItem_ThenLeavesTheRow()
    {
        var item = new EditablePerson();
        var f = new Fixture(configure: x => x.Edit.AddingNewItem += (_, e) => e.NewItem = item);
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        f.Grid.Key(KumikoKey.Tab);
        Assert.True(f.Grid.Key(KumikoKey.Escape).Handled);
        Assert.True(f.Edit.IsNewItemPending);
        Assert.True(f.Grid.Key(KumikoKey.Escape).Handled);

        Assert.False(f.Edit.IsNewItemPending);
        Assert.Equal(3, f.People.Count);
        Assert.Empty(f.Added);
        Assert.False(Assert.Single(f.Ended).Committed);
        Assert.Equal(new[] { "Begin", "Cancel" }, item.Calls);
        Assert.True(f.Grid.Selection.IsNewRowCurrent);
        f.Grid.Key(KumikoKey.Escape);
        Assert.False(f.Grid.Selection.IsNewRowCurrent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MovingToAnotherRow_AddsTheItem_OrDropsAnUntouchedOne(bool entered)
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        if (entered) f.Type("Ann");
        f.Grid.Tap(10, f.Grid.RowY(1));

        Assert.Equal(entered ? 4 : 3, f.People.Count);
        Assert.Equal(1, f.Grid.Selection.CurrentCell.Row);
        Assert.False(f.Edit.IsNewItemPending);
        Assert.Equal(entered ? 1 : 0, f.Added.Count);
        Assert.DoesNotContain("Row changes discarded", f.Announced);
    }

    [Fact]
    public void TheArrowKeys_LeaveTheRow_AndComeBack()
    {
        var f = new Fixture();
        f.Grid.Select(1, 1);
        f.Grid.Key(KumikoKey.End, InputModifiers.Control);
        Assert.True(f.Grid.Selection.IsNewRowCurrent);
        f.Grid.Key(KumikoKey.Enter);
        f.Type("Ann");
        f.Grid.Key(KumikoKey.Enter);
        f.Grid.Key(KumikoKey.Escape);
        f.Grid.Key(KumikoKey.Up);
        Assert.Equal(4, f.People.Count);
        Assert.Equal(3, f.Grid.Selection.CurrentCell.Row);
        f.Grid.Key(KumikoKey.Down);
        Assert.True(f.Grid.Selection.IsNewRowCurrent);
        Assert.False(f.Grid.Selection.CurrentCell.IsValid);
        f.Grid.Key(KumikoKey.Home, InputModifiers.Control);
        Assert.Equal(0, f.Grid.Selection.CurrentCell.Row);
    }

    [Fact]
    public void Top_IsReachedWithUpAndCtrlHome()
    {
        var f = new Fixture(KumikoNewRowPosition.Top);
        f.Grid.Select(0, 0);
        f.Grid.Key(KumikoKey.Up);
        Assert.True(f.Grid.Selection.IsNewRowCurrent);
        f.Grid.Key(KumikoKey.Down);
        Assert.Equal(0, f.Grid.Selection.CurrentCell.Row);
        f.Grid.Select(2, 0);
        f.Grid.Key(KumikoKey.Home, InputModifiers.Control);
        Assert.True(f.Grid.Selection.IsNewRowCurrent);
        f.Grid.Key(KumikoKey.End, InputModifiers.Control);
        Assert.Equal(2, f.Grid.Selection.CurrentCell.Row);
    }

    [Fact]
    public void Delete_OnTheRow_DeletesNoSelectedRows()
    {
        var f = new Fixture(configure: x =>
        {
            x.Grid.Input.AllowDeleting = true;
            x.Grid.Selection.Mode = KumikoSelectionMode.Multiple;
        });
        f.Grid.Selection.Select(f.People[0]);
        f.Grid.Select(2, 0);
        f.Grid.Key(KumikoKey.Down);
        Assert.Single(f.Grid.Selection.SelectedItems); // checked rows stay checked
        f.Grid.Key(KumikoKey.Delete);
        Assert.Equal(3, f.People.Count);
    }

    // ── Refused items ─────────────────────────────────────────────

    [Fact]
    public void ARefusedRow_StaysPending_OnTheCellInError()
    {
        var f = new Fixture();
        f.Edit.RowValidating += (_, e) =>
        {
            if (((Person)e.DataItem).Age > 0) return;
            e.Result = CellValidationResult.Error("Age?");
            e.ErrorColumn = f.Age;
        };
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        f.Grid.Tap(10, f.Grid.RowY(0));

        Assert.True(f.Edit.IsNewItemPending);
        Assert.Equal(1, f.Grid.Selection.NewRowColumn);
        Assert.False(f.Grid.Selection.CurrentCell.IsValid);
        Assert.Contains("Age?", f.Texts());
        Assert.Equal(3, f.People.Count);

        f.Grid.Key(KumikoKey.Enter);
        Assert.Same(f.Age, f.Editing);
        f.Type("8");
        f.Grid.Key(KumikoKey.Enter, InputModifiers.Control);
        Assert.Equal(8, f.People[^1].Age);
    }

    [Fact]
    public void ARefusedCell_KeepsTheEditor_WithAnnotationsAndMasks()
    {
        var f = new Fixture(configure: x =>
        {
            x.Edit.AnnotationValidation = KumikoAnnotationValidation.On;
            x.City.EditorMask = "##-##";
            x.Edit.AddingNewItem += (_, e) => e.NewItem = new Person { Name = "given" };
        });
        f.Grid.Tap(10, f.RowY);
        f.Grid.Key(KumikoKey.Backspace); // everything is selected
        f.Grid.Key(KumikoKey.Tab);
        Assert.Same(f.Name, f.Editing);
        Assert.False(Assert.Single(f.Refused).Result.IsValid);
        Assert.Equal(-1, f.Refused[0].RowIndex);

        f.Type("Ann");
        f.Grid.Tap(200, f.RowY);
        f.Type("12");
        f.Grid.Key(KumikoKey.Enter);
        Assert.Same(f.City, f.Editing);
        f.Type("34");
        f.Grid.Key(KumikoKey.Enter);
        Assert.Equal("1234", f.People[^1].City);
    }

    private sealed class PickyList : ArrayList
    {
        public override int Add(object? value) => throw new ArgumentException("no");
    }

    [Fact]
    public void ACollectionThatRefusesTheItem_KeepsItPending_InOneTransaction()
    {
        var item = new EditablePerson();
        var f = new Fixture(items: new PickyList(), configure: x => x.Edit.AddingNewItem += (_, e) => e.NewItem = item);
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        Assert.False(f.Edit.CommitRowEdit(f.Grid.Source));
        Assert.True(f.Edit.IsNewItemPending);
        Assert.Equal(f.Grid.Source.Strings.EditFormCannotAdd, f.Refused[^1].Result.ErrorMessage);
        Assert.Empty(f.Added);
        f.Edit.CancelRowEdit(f.Grid.Source);
        Assert.Equal(new[] { "Begin", "End", "Begin", "Cancel" }, item.Calls);
    }

    [Fact]
    public void AMessageAtTheBottomOfTheGrid_IsDrawnAboveTheCell()
    {
        var f = new Fixture(rows: 20);
        f.Grid.Select(19, 0);
        f.Grid.Key(KumikoKey.Down);
        f.Grid.Key(KumikoKey.Enter);
        f.Grid.Key(KumikoKey.Tab);
        f.Type("x");
        f.Edit.CellValidator = (_, _, _) => CellValidationResult.Error("not that");
        f.Type("5");
        f.Edit.CommitEdit(f.Grid.Source);
        var drawn = f.Grid.RenderRecorded();
        Assert.True(drawn.SingleText("not that").Rect.Bottom <= f.Edit.ActiveEditor!.Bounds.Y);
    }

    // ── The item ──────────────────────────────────────────────────

    [Fact]
    public void AddingNewItem_SuppliesTheItem_OrCancels()
    {
        var mine = new NoDefault("mine");
        bool cancel = true;
        var f = new Fixture();
        f.Edit.AddingNewItem += (_, e) => (e.NewItem, e.Cancel) = (mine, cancel);
        f.Grid.Tap(10, f.RowY);
        Assert.False(f.Edit.IsNewItemPending);
        Assert.True(f.Grid.Selection.IsNewRowCurrent);

        cancel = false;
        f.Grid.Tap(10, f.RowY);
        Assert.Same(mine, f.Edit.PendingNewItem);
        Assert.Equal(new[] { "Begin" }, Begin(new EditablePerson()));
        static List<string> Begin(EditablePerson p) { p.BeginEdit(); return p.Calls; }
    }

    [Fact]
    public void WithoutAHandler_TheItemTypeOfTheListIsCreated_AndNothingWithoutAConstructor()
    {
        var typed = new Fixture(items: new ObservableCollection<EditablePerson>());
        Assert.True(typed.Edit.BeginAddNew(typed.Grid.Source));
        Assert.IsType<EditablePerson>(typed.Edit.PendingNewItem);

        var untyped = new Fixture(items: new ArrayList { new Person() });
        Assert.True(untyped.Edit.BeginAddNew(untyped.Grid.Source));
        Assert.IsType<Person>(untyped.Edit.PendingNewItem);

        var none = new Fixture(items: new ObservableCollection<NoDefault>());
        Assert.False(none.Edit.BeginAddNew(none.Grid.Source));
        Assert.False(none.Edit.IsNewItemPending);
    }

    [Fact]
    public void AnItemAHandlerAddedItself_IsNotAddedTwice()
    {
        var f = new Fixture();
        f.Edit.RowValidating += (_, e) => f.People.Add((Person)e.DataItem);
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        Assert.True(f.Edit.CommitRowEdit(f.Grid.Source));
        Assert.Equal(4, f.People.Count);
    }

    // ── With the rest of the grid ─────────────────────────────────

    [Fact]
    public void InCellMode_OtherRowsStillCommitCellByCell()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        f.Edit.CommitRowEdit(f.Grid.Source);
        f.Grid.Select(0, 1);
        f.Grid.Key(KumikoKey.F2);
        f.Type("99");
        f.Edit.CommitEdit(f.Grid.Source);
        Assert.False(f.Edit.IsRowEditing);
        Assert.Equal(99, f.People[0].Age);
    }

    [Fact]
    public void StartingAnItem_CommitsTheOpenRowEdit_OrIsSkippedWhenItIsRefused()
    {
        var f = new Fixture(configure: x => x.Edit.EditCommitUnit = KumikoEditCommitUnit.Row);
        bool refuse = true;
        f.Edit.RowValidating += (_, e) => { if (refuse) e.Result = CellValidationResult.Error("no"); };
        f.Grid.Select(0, 1);
        f.Grid.Key(KumikoKey.F2);
        f.Type("99");
        f.Grid.Tap(10, f.RowY);
        Assert.False(f.Edit.IsNewItemPending);
        Assert.Equal(0, f.Grid.Selection.CurrentCell.Row);

        refuse = false;
        f.Grid.Tap(10, f.RowY);
        Assert.True(f.Edit.IsNewItemPending);
        Assert.Equal(99, f.People[0].Age);
    }

    [Fact]
    public void EditingAnotherCellFromCode_AddsTheItemFirst()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        Assert.True(f.Edit.BeginEdit(0, 1, f.Age, f.Grid.Source, new(0, 0, 60, 36)));
        Assert.Equal(4, f.People.Count);
        Assert.Equal(0, f.Edit.EditCell.Row);
    }

    [Fact]
    public void ViewChanges_KeepTheItem_AndTheAddedOneGoesToItsPlace()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Type("A");
        f.Grid.Source.SetSort(f.Name, KumikoSortDirection.Ascending); // from code
        f.People.Insert(0, new Person { Name = "Zed" });
        f.People.RemoveAt(2);
        Assert.True(f.Edit.IsEditing);
        Assert.Equal("A", ((DrawnTextBox)f.Edit.ActiveEditor!).Text);
        f.Edit.CommitRowEdit(f.Grid.Source);
        Assert.Equal("A", f.Grid.Source.GetCellValue(0, f.Name));
        Assert.Equal("A", f.People[^1].Name);
    }

    [Fact]
    public void SortingByAHeader_AddsTheItemFirst()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Type("A");
        f.Grid.Tap(10, InputGrid.HeaderY);
        Assert.Equal(4, f.People.Count);
        Assert.Equal(KumikoSortDirection.Ascending, f.Name.SortDirection);
    }

    [Fact]
    public void AFilteredOutItem_IsAddedAndReported()
    {
        var f = new Fixture();
        f.Grid.Source.SetFilter(o => ((Person)o).Name.StartsWith('P'));
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        Assert.True(f.Edit.CommitRowEdit(f.Grid.Source));
        Assert.Equal(3, f.Grid.Source.RowCount);
        Assert.Equal(3, Assert.Single(f.Added).SourceIndex);
    }

    [Fact]
    public void ReplacingTheItems_AddsTheItemToTheOldOnes()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        f.Grid.Source.SetItems(new ObservableCollection<Person>());
        Assert.Equal(4, f.People.Count);
        Assert.False(f.Edit.IsNewItemPending);
        Assert.Equal(0, f.Grid.Source.RowCount);
    }

    [Fact]
    public void APlainList_IsRebuiltOnce()
    {
        var list = new List<Person> { Fixture.Person(0) };
        var f = new Fixture(items: list);
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        f.Edit.CommitRowEdit(f.Grid.Source);
        Assert.Equal(2, list.Count);
        Assert.Equal(2, f.Grid.Source.RowCount);
    }

    [Fact]
    public void FormMode_RequestsAFormForTheNewItem_WhichReportsItWhenSaved()
    {
        var f = new Fixture(configure: x => x.Edit.EditMode = KumikoEditMode.Form);
        KumikoEditFormRequestedEventArgs? asked = null;
        f.Edit.EditFormRequested += (_, e) => asked = e;
        f.Grid.Tap(10, f.RowY);

        Assert.NotNull(asked);
        Assert.True(asked.IsNewItem);
        Assert.Equal(-1, asked.RowIndex);
        Assert.False(f.Edit.IsNewItemPending);
        var form = f.Edit.CreateEditForm(asked.DataSource, asked.DataItem, asked.IsNewItem);
        Assert.True(form.TryCommit());
        Assert.Same(asked.DataItem, Assert.Single(f.Added).DataItem);
        Assert.Equal(4, f.People.Count);
    }

    [Fact]
    public void ReadOnlyAndLockedCells_AreSkipped()
    {
        var f = new Fixture(configure: x => x.Edit.CellReadOnlyResolver = (_, c) => c == x.Name || c == x.Age);
        f.Grid.Tap(10, f.RowY);
        Assert.False(f.Edit.IsEditing);
        Assert.Equal(2, f.Grid.Selection.NewRowColumn);
        f.Grid.Tap(10, f.RowY); // a locked cell
        Assert.False(f.Edit.IsEditing);
        f.Grid.Key(KumikoKey.Right);
        f.Grid.Key(KumikoKey.F2);
        Assert.Same(f.City, f.Editing);
    }

    [Fact]
    public void RemovingTheEditedColumn_ClosesTheEditorOnly()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Grid.Source.SetColumns(new[] { f.Age, f.City });
        Assert.False(f.Edit.IsEditing);
        Assert.True(f.Edit.IsNewItemPending);
        f.Grid.Render();
        f.Grid.Key(KumikoKey.Enter);
    }

    [Fact]
    public void ExportSearchAndSelectAll_DoNotSeeTheRow()
    {
        var f = new Fixture();
        f.Grid.Tap(10, f.RowY);
        f.Type("Ann");
        f.Grid.Key(KumikoKey.Tab);
        f.Grid.Selection.SelectAll();
        Assert.Equal(3, f.Grid.Selection.SelectedItems.Count);
        Assert.Equal(3, f.Grid.Source.RowCount);
    }

    [Fact]
    public void TheKeyboard_ScrollsABottomRowsEditorIntoView()
    {
        var f = new Fixture(rows: 20);
        f.Grid.Select(19, 0);
        f.Grid.Key(KumikoKey.Down);
        f.Grid.Key(KumikoKey.Enter);
        f.Grid.Render();
        float moved = KumikoKeyboardAvoidance.ScrollEditorIntoView(f.Grid.Scroll, f.Grid.Source, f.Grid.Style, f.Edit, 100, applyInset: true);
        Assert.True(moved > 0);
        f.Grid.Render();
        Assert.True(f.Edit.ActiveEditor!.Bounds.Bottom <= 156);
    }
}
