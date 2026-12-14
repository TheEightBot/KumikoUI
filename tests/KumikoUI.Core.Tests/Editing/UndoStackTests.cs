using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Input;

namespace KumikoUI.Core.Tests.Editing;

/// <summary>Undo and redo of committed cell edits (#363): <see cref="KumikoUndoStack"/>, its keys and what it skips.</summary>
public class UndoStackTests
{
    private class Person : INotifyPropertyChanged
    {
        private string _name = "";
        private int _age;
        private bool _active;
        private decimal _rate;

        [Required]
        public string Name { get => _name; set => Set(ref _name, value); }
        public int Age { get => _age; set => Set(ref _age, value); }
        public bool Active { get => _active; set => Set(ref _active, value); }
        public decimal Rate { get => _rate; set => Set(ref _rate, Math.Round(value, 1)); }
        public string City { get; set; } = "";

        public event PropertyChangedEventHandler? PropertyChanged;
        private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    private sealed class RuledPerson : Person, IDataErrorInfo
    {
        public static int MaxAge { get; set; } = 200;
        public string Error => "";
        public string this[string column] => column == "Age" && Age > MaxAge ? "too old" : "";
    }

    private sealed class Fixture
    {
        public InputGrid Grid { get; } = new(0);
        public ObservableCollection<Person> People { get; }
        public KumikoColumn Name { get; } = new() { Header = "Name", PropertyName = "Name", Width = 60 };
        public KumikoColumn Age { get; } = new() { Header = "Age", PropertyName = "Age", Width = 60, ColumnType = KumikoColumnType.Numeric };
        public KumikoColumn Active { get; } = new() { Header = "Active", PropertyName = "Active", Width = 60, ColumnType = KumikoColumnType.Boolean };
        public KumikoColumn Rate { get; } = new() { Header = "Rate", PropertyName = "Rate", Width = 60 };
        public List<CellValueChangedEventArgs> Changed { get; } = new();
        public List<KumikoUndoAppliedEventArgs> Applied { get; } = new();
        public List<string> Announced { get; } = new();
        public int Structural { get; set; }
        public int States { get; private set; }

        public Fixture(bool enabled = true, int rows = 4, Func<int, Person>? create = null)
        {
            People = new(Enumerable.Range(0, rows).Select(create ?? (i =>
                new Person { Name = $"P{i}", Age = 20 + i, City = i % 2 == 0 ? "Oslo" : "Rome" })));
            Grid.Source.SetColumns(new[] { Name, Age, Active, Rate });
            Grid.Source.SetItems(People);
            _ = new KumikoGridEngine(Grid.Renderer, Grid.Input, Grid.Source, Grid.Scroll, Grid.Selection, Grid.Edit, Grid.Style);
            Stack.IsEnabled = enabled;
            Edit.CellValueChanged += (_, e) => Changed.Add(e);
            Edit.EditorAnnouncementRequested += Announced.Add;
            Stack.Applied += (_, e) => Applied.Add(e);
            Stack.StateChanged += (_, _) => States++;
            Grid.Source.ViewChanged += (_, e) => { if (e.IsStructural) Structural++; };
            Grid.Render();
        }

        public EditSession Edit => Grid.Edit;
        public KumikoUndoStack Stack => Edit.UndoStack;

        /// <summary>Edits a cell as a user does, and commits it.</summary>
        public void Set(Person person, KumikoColumn column, string text)
        {
            Open(person, column, text);
            Assert.True(Edit.CommitEdit(Grid.Source));
        }

        public void Open(Person person, KumikoColumn column, string text)
        {
            int row = Grid.Source.IndexOfItem(person);
            Assert.True(Edit.BeginEdit(row, Grid.Source.Columns.ToList().IndexOf(column), column, Grid.Source, new(0, 0, 60, 36)));
            Grid.Key(KumikoKey.A, InputModifiers.Control);
            foreach (char c in text) Grid.Type(c);
        }

        public KumikoUndoSkipReason OnlySkip() => Assert.Single(Applied[^1].Skipped).Reason;
    }

    [Fact]
    public void Disabled_TheDefault_RecordsNothing_AndLeavesTheKeys()
    {
        var f = new Fixture(enabled: false);
        Assert.False(new EditSession().UndoStack.IsEnabled);
        Assert.Equal(100, f.Stack.MaxDepth);
        f.Set(f.People[0], f.Age, "5");
        Assert.False(f.Stack.CanUndo);
        Assert.False(f.Grid.Key(KumikoKey.Z, InputModifiers.Control).Handled);
        Assert.False(f.Stack.Undo());
        Assert.Equal(5, f.People[0].Age);
    }

    [Fact]
    public void AnEditAndAToggle_AreUndoneAndRedone_OneByOne()
    {
        var f = new Fixture();
        f.Set(f.People[0], f.Age, "5");
        f.Edit.ToggleBooleanCell(1, 2, f.Active, f.Grid.Source);
        Assert.True(f.Stack.CanUndo);
        Assert.False(f.Stack.CanRedo);
        f.Changed.Clear();

        Assert.True(f.Stack.Undo());
        Assert.False(f.People[1].Active);
        Assert.Equal(5, f.People[0].Age);
        Assert.True(f.Stack.Undo());
        Assert.Equal(20, f.People[0].Age);
        Assert.False(f.Stack.CanUndo);
        Assert.False(f.Stack.Undo());

        Assert.Equal(2, f.Changed.Count);
        Assert.Same(f.People[0], f.Changed[1].DataItem);
        Assert.Equal((0, 1, 5, 20), (f.Changed[1].RowIndex, f.Changed[1].ColumnIndex, f.Changed[1].OldValue, f.Changed[1].NewValue));

        Assert.True(f.Stack.Redo());
        Assert.True(f.Stack.Redo());
        Assert.False(f.Stack.CanRedo);
        Assert.Equal(5, f.People[0].Age);
        Assert.True(f.People[1].Active);
        Assert.True(f.Stack.Undo());
        Assert.False(f.People[1].Active);
    }

    [Fact]
    public void CellEvents_CarryTheItem()
    {
        var f = new Fixture(enabled: false);
        f.Set(f.People[2], f.Age, "5");
        f.Edit.ToggleBooleanCell(1, 2, f.Active, f.Grid.Source);
        Assert.Equal(new object[] { f.People[2], f.People[1] }, f.Changed.Select(e => e.DataItem!));
    }

    [Fact]
    public void Undo_FollowsTheItem_AfterSortFilterAndGrouping()
    {
        var f = new Fixture();
        var person = f.People[1];
        f.Set(person, f.Age, "5");
        f.Grid.Source.SetSort(f.Name, KumikoSortDirection.Descending);
        f.Grid.Source.AddGroupDescription(new GroupDescription("City"));
        f.Grid.Source.CollapseAllGroups();
        Assert.True(f.Stack.Undo());
        Assert.Equal(21, person.Age);
        int row = f.Grid.Source.IndexOfItem(person); // its group was expanded
        Assert.True(row >= 0);
        Assert.Equal(new CellPosition(row, 1), f.Grid.Selection.CurrentCell);

        f.Grid.Source.SetFilter(o => !ReferenceEquals(o, person));
        Assert.True(f.Stack.Redo()); // hidden by the filter: still written
        Assert.Equal(5, person.Age);
        Assert.Equal(-1, f.Changed[^1].RowIndex);
    }

    [Fact]
    public void AGroup_IsOneStep_OneRebuild_WithEachCellOnce()
    {
        var f = new Fixture();
        f.Grid.Source.SetSort(f.Age, KumikoSortDirection.Ascending);
        using (f.Stack.BeginGroup("import"))
        {
            using (f.Stack.BeginGroup("inner")) f.Set(f.People[0], f.Age, "50");
            f.Set(f.People[1], f.Age, "60");
            f.Set(f.People[0], f.Age, "70");
            f.Set(f.People[2], f.Age, "80");
            f.Set(f.People[2], f.Age, "22"); // changed back
            Assert.False(f.Stack.CanUndo);
            Assert.False(f.Stack.Undo());
        }
        f.Structural = 0;
        f.Changed.Clear();
        Assert.True(f.Stack.Undo());
        Assert.Equal(1, f.Structural);
        Assert.Equal(new[] { 20, 21, 22, 23 }, f.People.Select(p => p.Age));
        Assert.Equal(2, f.Changed.Count);
        Assert.Equal("import", Assert.Single(f.Applied).Name);
        Assert.Equal(new[] { (object?)20, 21 }, f.Applied[0].Changes.Select(c => c.NewValue));
        Assert.Equal("Undo: 2 cells restored", f.Announced[^1]);
        f.Stack.Redo();
        Assert.Equal(70, f.People[0].Age);
        Assert.Equal("import", f.Applied[^1].Name);
        Assert.True(f.Applied[^1].IsRedo);
        Assert.Equal("Redo: 2 cells changed", f.Announced[^1]);
    }

    [Fact]
    public void AnEmptyGroup_AndOneDisposedTwice_MakeNoStep()
    {
        var f = new Fixture();
        var group = f.Stack.BeginGroup();
        group.Dispose();
        group.Dispose();
        Assert.False(f.Stack.CanUndo);
        f.Set(f.People[0], f.Age, "5");
        Assert.True(f.Stack.CanUndo);
    }

    [Fact]
    public void Record_AddsChangesTheAppMade()
    {
        var f = new Fixture();
        f.People[0].Age = 90;
        f.People[1].Age = 91;
        f.Stack.Record(new KumikoCellChange[] { new(f.People[0], f.Age) { OldValue = 20, NewValue = 90 }, new(f.People[1], f.Age) { OldValue = 21, NewValue = 91 } });
        Assert.True(f.Stack.Undo());
        Assert.Equal(20, f.People[0].Age);
        Assert.Equal(21, f.People[1].Age);
        Assert.Throws<ArgumentNullException>(() => f.Stack.Record(null!));
        Assert.Throws<ArgumentException>(() => f.Stack.Record(new KumikoCellChange[1]));
    }

    [Fact]
    public void ANewEdit_DropsTheRedoSteps()
    {
        var f = new Fixture();
        f.Set(f.People[0], f.Age, "5");
        f.Stack.Undo();
        Assert.True(f.Stack.CanRedo);
        f.Set(f.People[0], f.Age, "6");
        Assert.False(f.Stack.CanRedo);
    }

    [Fact]
    public void MaxDepth_DropsTheOldestSteps()
    {
        var f = new Fixture();
        f.Stack.MaxDepth = 2;
        for (int i = 1; i <= 3; i++) f.Set(f.People[0], f.Age, i.ToString());
        Assert.True(f.Stack.Undo());
        Assert.True(f.Stack.Undo());
        Assert.False(f.Stack.Undo());
        Assert.Equal(1, f.People[0].Age);
        f.Stack.MaxDepth = 1;
        Assert.True(f.Stack.Redo());
        Assert.False(f.Stack.CanRedo);
        Assert.Throws<ArgumentOutOfRangeException>(() => f.Stack.MaxDepth = 0);
    }

    // ── Rows and forms ────────────────────────────────────────────

    [Fact]
    public void ARowEdit_IsOneStep_AndACanceledOneIsNone()
    {
        var f = new Fixture();
        f.Edit.EditCommitUnit = KumikoEditCommitUnit.Row;
        f.Set(f.People[0], f.Name, "Ann");
        f.Edit.CancelRowEdit(f.Grid.Source);
        Assert.False(f.Stack.CanUndo);

        f.Set(f.People[0], f.Name, "Ann");
        f.Set(f.People[0], f.Age, "5");
        Assert.False(f.Stack.CanUndo);
        Assert.True(f.Edit.CommitRowEdit(f.Grid.Source));
        Assert.True(f.Stack.Undo());
        Assert.Equal(("P0", 20), (f.People[0].Name, f.People[0].Age));
        Assert.False(f.Stack.CanUndo);
    }

    [Fact]
    public void Undo_CommitsTheOpenEditAndRowFirst()
    {
        var f = new Fixture();
        f.Open(f.People[0], f.Age, "5");
        Assert.True(f.Stack.Undo());
        Assert.False(f.Edit.IsEditing);
        Assert.Equal(20, f.People[0].Age);

        f.Edit.EditCommitUnit = KumikoEditCommitUnit.Row;
        f.Set(f.People[0], f.Age, "5");
        Assert.True(f.Grid.Key(KumikoKey.Z, InputModifiers.Control).Handled);
        Assert.False(f.Edit.IsRowEditing);
        Assert.Equal(20, f.People[0].Age);

        f.Set(f.People[0], f.Age, "5");
        f.Edit.RowValidating += (_, e) => e.Result = CellValidationResult.Error("no");
        Assert.False(f.Stack.Undo()); // refused: the row stays in edit
        Assert.True(f.Edit.IsRowEditing);
        Assert.Equal(5, f.People[0].Age);
    }

    [Fact]
    public void AForm_IsOneStep_ButNotForANewRecord()
    {
        var f = new Fixture();
        var form = f.Edit.CreateEditForm(f.Grid.Source, f.People[0]);
        form.Fields.Single(x => x.Column == f.Name).Value = "Ann";
        form.Fields.Single(x => x.Column == f.Age).Value = 5;
        Assert.True(form.TryCommit());
        Assert.True(f.Stack.Undo());
        Assert.Equal(("P0", 20), (f.People[0].Name, f.People[0].Age));
        f.Stack.Clear();

        var added = f.Edit.CreateEditForm(f.Grid.Source, new Person(), isNewItem: true);
        added.Fields.Single(x => x.Column == f.Name).Value = "New";
        Assert.True(added.TryCommit());
        Assert.False(f.Stack.CanUndo);
    }

    [Fact]
    public void AnItemBeingAdded_IsNotUndone()
    {
        var f = new Fixture();
        f.Set(f.People[0], f.Age, "5");
        f.Grid.Source.NewRowPosition = KumikoNewRowPosition.Bottom;
        Assert.True(f.Edit.BeginAddNew(f.Grid.Source));
        Assert.True(f.Edit.BeginEdit(-1, 0, f.Name, f.Grid.Source, new(0, 0, 60, 36)));
        f.Grid.Type('A');
        Assert.True(f.Edit.CommitEdit(f.Grid.Source));
        Assert.False(f.Stack.Undo());
        Assert.True(f.Edit.IsNewItemPending);
        Assert.True(f.Edit.CommitRowEdit(f.Grid.Source));
        Assert.True(f.Stack.Undo()); // the edit before it
        Assert.Equal(20, f.People[0].Age);
        Assert.Equal(5, f.People.Count);
        Assert.False(f.Stack.CanUndo);
    }

    // ── What is skipped ───────────────────────────────────────────

    [Fact]
    public void ConflictingCells_AreSkippedAndReported_TheOthersAreRestored()
    {
        var f = new Fixture();
        using (f.Stack.BeginGroup())
        {
            f.Set(f.People[0], f.Age, "50");
            f.Set(f.People[1], f.Age, "51");
            f.Set(f.People[2], f.Age, "52");
            f.Set(f.People[3], f.Age, "53");
            f.Set(f.People[3], f.Name, "x");
        }
        var removed = f.People[0];
        var locked = f.People[1];
        f.People[2].Age = 99; // elsewhere
        f.People.RemoveAt(0);
        f.Edit.CellReadOnlyResolver = (item, _) => ReferenceEquals(item, locked);
        f.Grid.Source.SetColumns(new[] { f.Age, f.Active });

        Assert.True(f.Stack.Undo());
        var applied = Assert.Single(f.Applied);
        Assert.Same(f.People[2], Assert.Single(applied.Changes).DataItem);
        Assert.Equal(new[] { KumikoUndoSkipReason.ItemRemoved, KumikoUndoSkipReason.ReadOnly, KumikoUndoSkipReason.ValueChanged,
            KumikoUndoSkipReason.ColumnRemoved }, applied.Skipped.Select(s => s.Reason));
        Assert.Equal((50, 51, 99, 23, "x"), (removed.Age, locked.Age, f.People[1].Age, f.People[2].Age, f.People[2].Name));
        Assert.Equal("Undo: Age changed back to 23. Cells left unchanged: 4", f.Announced[^1]);

        f.Stack.Redo(); // only what was undone
        Assert.Single(f.Applied[^1].Changes);
        Assert.Empty(f.Applied[^1].Skipped);
    }

    [Fact]
    public void AStepThatCannotBeUndoneAtAll_IsDropped()
    {
        var f = new Fixture();
        f.Set(f.People[0], f.Age, "5");
        f.Set(f.People[1], f.Age, "6");
        f.People[1].Age = 7;
        Assert.True(f.Grid.Key(KumikoKey.Z, InputModifiers.Control).Handled);
        Assert.Equal(KumikoUndoSkipReason.ValueChanged, f.OnlySkip());
        Assert.Equal("Cells left unchanged: 1", f.Announced[^1]);
        Assert.False(f.Stack.CanRedo);
        Assert.True(f.Stack.Undo());
        Assert.Equal(20, f.People[0].Age);
    }

    [Fact]
    public void AReadOnlyOrDisabledGrid_UndoesNothing_AndKeepsTheSteps()
    {
        var f = new Fixture();
        f.Set(f.People[0], f.Age, "5");
        f.Edit.IsReadOnly = true;
        Assert.False(f.Stack.Undo());
        f.Edit.IsReadOnly = false;
        f.Grid.Input.IsEnabled = false;
        Assert.False(f.Grid.Input.Undo(f.Grid.Scroll, f.Grid.Selection, f.Grid.Style, f.Grid.Source));
        f.Grid.Input.IsEnabled = true;
        Assert.True(f.Stack.CanUndo);
        Assert.True(f.Stack.Undo());
    }

    [Fact]
    public void Redo_Validates_AndUndoDoesNot()
    {
        var f = new Fixture(create: i => new RuledPerson { Name = $"P{i}", Age = 20 + i });
        f.Edit.AnnotationValidation = KumikoAnnotationValidation.On;
        f.Set(f.People[0], f.Age, "50");
        f.Set(f.People[0], f.Name, "Ann");
        f.Edit.CellValidator = (_, _, _) => CellValidationResult.Error("never");
        Assert.True(f.Stack.Undo());
        Assert.True(f.Stack.Undo());
        Assert.False(f.Stack.Redo());
        Assert.Equal(KumikoUndoSkipReason.Refused, f.OnlySkip());
        Assert.Equal(20, f.People[0].Age);
        f.Edit.CellValidator = null;
        Assert.True(f.Stack.Redo());

        f.Set(f.People[1], f.Age, "60");
        f.Stack.Undo();
        RuledPerson.MaxAge = 55;
        try
        {
            Assert.False(f.Stack.Redo()); // the item's own error: written back
            Assert.Equal(21, f.People[1].Age);
            Assert.Equal(KumikoUndoSkipReason.Refused, f.OnlySkip());
        }
        finally
        {
            RuledPerson.MaxAge = 200;
        }
    }

    [Fact]
    public void AValidatorThatThrows_LeavesTheItemsAndTheStep()
    {
        var f = new Fixture();
        f.Set(f.People[0], f.Age, "5");
        f.Stack.Undo();
        f.Edit.CellValidator = (_, _, _) => throw new InvalidOperationException("bug");
        Assert.Throws<InvalidOperationException>(() => f.Stack.Redo());
        Assert.Equal(20, f.People[0].Age);
        f.Edit.CellValidator = null;
        Assert.True(f.Stack.Redo());
    }

    [Fact]
    public void ASetterThatRounds_DoesNotLookLikeAnotherChange()
    {
        var f = new Fixture();
        f.Set(f.People[0], f.Rate, "1.26");
        Assert.Equal(1.3m, f.People[0].Rate);
        Assert.True(f.Stack.Undo());
        Assert.True(f.Stack.Redo());
        Assert.Equal(1.3m, f.People[0].Rate);
    }

    // ── Lifetime ──────────────────────────────────────────────────

    [Fact]
    public void TheHistory_EndsWithItsItems()
    {
        foreach (var end in new Action<Fixture>[]
        {
            f => f.Grid.Source.SetItems(new List<Person>()), f => f.People.Clear(), f => f.Grid.Source.Detach(),
            f => f.Grid.Source.Dispose(), f => f.Stack.IsEnabled = false, f => f.Stack.Clear(),
        })
        {
            var f = new Fixture();
            f.Set(f.People[0], f.Age, "5");
            f.Set(f.People[0], f.Age, "6");
            f.Stack.Undo();
            end(f);
            Assert.False(f.Stack.CanUndo);
            Assert.False(f.Stack.CanRedo);
        }
    }

    [Fact]
    public void AddingRemovingAndMovingItems_KeepsTheHistory()
    {
        var f = new Fixture();
        var person = f.People[0];
        f.Set(person, f.Age, "5");
        f.People.Move(0, 3);
        f.People.RemoveAt(0);
        f.People.Insert(0, new Person());
        Assert.True(f.Stack.Undo());
        Assert.Equal(20, person.Age);
    }

    [Fact]
    public void ABindingList_KeepsTheHistoryOnDeletes_AndEndsItOnReset()
    {
        var f = new Fixture();
        var list = new BindingList<Person> { new() { Age = 1 }, new() { Age = 2 } };
        f.Grid.Source.SetItems(list);
        f.Set(list[1], f.Age, "5");
        list.RemoveAt(0);
        Assert.True(f.Stack.CanUndo);
        list.ResetBindings();
        Assert.False(f.Stack.CanUndo);
    }

    [Fact]
    public void AHandlerThatReplacesTheItems_DuringAnUndo_IsSafe()
    {
        var f = new Fixture();
        f.Set(f.People[0], f.Age, "5");
        f.Set(f.People[0], f.Age, "6");
        f.People[0].PropertyChanged += (_, _) => f.People.Clear();
        f.Stack.Undo();
        Assert.False(f.Stack.CanUndo);
        Assert.False(f.Stack.CanRedo);
    }

    [Fact]
    public void AHandler_CannotUndoOrRecord_FromTheUndosOwnEvents()
    {
        var f = new Fixture();
        f.Set(f.People[0], f.Age, "5");
        f.Set(f.People[1], f.Age, "6");
        bool nested = true;
        f.Edit.CellValueChanged += (_, e) =>
        {
            nested = f.Stack.Undo();
            f.Stack.Record(new[] { new KumikoCellChange(e.DataItem!, e.Column) { OldValue = 1, NewValue = 2 } });
        };
        Assert.True(f.Stack.Undo());
        Assert.False(nested);
        Assert.True(f.Stack.CanRedo);
        Assert.Equal(5, f.People[0].Age);
    }

    // ── Keys, scrolling, state ────────────────────────────────────

    [Theory]
    [InlineData(KumikoKey.Y, InputModifiers.Control)]
    [InlineData(KumikoKey.Y, InputModifiers.Meta)]
    [InlineData(KumikoKey.Z, InputModifiers.Control | InputModifiers.Shift)]
    [InlineData(KumikoKey.Z, InputModifiers.Meta | InputModifiers.Shift)]
    public void TheKeys_UndoAndRedo_AndScrollToTheCell(KumikoKey redo, InputModifiers modifiers)
    {
        var f = new Fixture(rows: 40);
        Assert.False(f.Grid.Key(KumikoKey.Z, InputModifiers.Control).Handled); // nothing to undo: the host's
        f.Set(f.People[35], f.Age, "5");
        f.Grid.Scroll.ScrollTo(0, 0);
        Assert.True(f.Grid.Key(KumikoKey.Z, modifiers & ~InputModifiers.Shift).Handled);
        Assert.Equal(55, f.People[35].Age);
        Assert.Equal(new CellPosition(35, 1), f.Grid.Selection.CurrentCell);
        Assert.True(f.Grid.Scroll.OffsetY > 0);
        Assert.True(f.Grid.Key(redo, modifiers).Handled);
        Assert.Equal(5, f.People[35].Age);
        Assert.False(f.Grid.Key(redo, modifiers).Handled);
        Assert.False(f.Edit.IsEditing); // Z typed nothing
    }

    [Fact]
    public void InAnEditor_TheKeysBelongToItsText()
    {
        var f = new Fixture();
        f.Set(f.People[0], f.Age, "5");
        f.Open(f.People[1], f.Name, "Ann");
        f.Grid.Key(KumikoKey.Z, InputModifiers.Control);
        Assert.True(f.Edit.IsEditing);
        Assert.Equal(5, f.People[0].Age);
    }

    [Fact]
    public void StateChanged_IsRaisedOnlyWhenItChanged()
    {
        var f = new Fixture();
        f.Set(f.People[0], f.Age, "5");
        f.Set(f.People[0], f.Age, "6");
        Assert.Equal(1, f.States);
        f.Stack.Undo(); // redo became possible
        Assert.Equal(2, f.States);
        f.Stack.Undo();
        Assert.Equal(3, f.States);
        f.Stack.Clear();
        Assert.Equal(4, f.States);
        f.Stack.Clear();
        Assert.Equal(4, f.States);
    }
}
