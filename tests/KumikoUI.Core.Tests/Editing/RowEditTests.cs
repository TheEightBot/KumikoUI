using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Input;

namespace KumikoUI.Core.Tests.Editing;

/// <summary>
/// Row edits (#351): in <see cref="KumikoEditCommitUnit.Row"/> the committed cells of a row are kept or discarded together,
/// wrapped in <see cref="IEditableObject"/> where the item has it, and a rule over several cells can refuse the row.
/// </summary>
public class RowEditTests
{
    private class Trip : INotifyPropertyChanged
    {
        private string _name = "";
        private int _start, _end;
        private bool _done;
        [Required]
        public string Name { get => _name; set => Set(ref _name, value); }
        public int Start { get => _start; set => Set(ref _start, value); }
        public int End { get => _end; set => Set(ref _end, value); }
        public bool Done { get => _done; set => Set(ref _done, value); }
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    /// <summary>Restores itself, without raising a property change, and logs the calls.</summary>
    private class EditableTrip : Trip, IEditableObject
    {
        private (string, int, int, bool)? _backup;
        public List<string> Calls { get; } = new();
        public Exception? EndEditThrows { get; set; }
        public void BeginEdit()
        {
            Calls.Add("Begin");
            _backup ??= (Name, Start, End, Done);
        }
        public virtual void CancelEdit()
        {
            Calls.Add("Cancel");
            if (_backup is { } b) (Name, Start, End, Done) = b;
            _backup = null;
        }
        public void EndEdit()
        {
            Calls.Add("End");
            if (EndEditThrows != null) throw EndEditThrows;
            _backup = null;
        }
    }

    /// <summary>Implements the interface without restoring anything.</summary>
    private sealed class LazyTrip : EditableTrip
    {
        public override void CancelEdit() => Calls.Add("Cancel");
    }

    private sealed class Fixture
    {
        public InputGrid Grid { get; }
        public ObservableCollection<Trip> Trips { get; }
        public KumikoColumn Name { get; } = new() { Header = "Name", PropertyName = "Name", Width = 60 };
        public KumikoColumn Start { get; } = new() { Header = "Start", PropertyName = "Start", Width = 60, ColumnType = KumikoColumnType.Numeric };
        public KumikoColumn End { get; } = new() { Header = "End", PropertyName = "End", Width = 60, ColumnType = KumikoColumnType.Numeric };
        public KumikoColumn Done { get; } = new() { Header = "Done", PropertyName = "Done", Width = 60, ColumnType = KumikoColumnType.Boolean };
        public List<KumikoRowEditEndedEventArgs> Ended { get; } = new();
        public List<CellValidationEventArgs> Refused { get; } = new();
        public List<string> Announced { get; } = new();

        public Fixture(Func<Trip>? create = null, KumikoEditCommitUnit mode = KumikoEditCommitUnit.Row)
        {
            create ??= () => new EditableTrip();
            Trips = new ObservableCollection<Trip>(Enumerable.Range(0, 5).Select(i =>
            {
                var trip = create();
                (trip.Name, trip.Start, trip.End) = ($"T{i}", 10 + i, 20 + i);
                return trip;
            }));
            Grid = new InputGrid(0);
            Grid.Source.SetColumns(new[] { Name, Start, End, Done });
            Grid.Source.SetItems(Trips);
            Grid.Edit.EditCommitUnit = mode;
            Grid.Selection.FollowRowEdits(Grid.Edit); // what KumikoGridEngine does
            Grid.Edit.RowEditEnded += (_, e) => Ended.Add(e);
            Grid.Edit.ValidationFailed += (_, e) => Refused.Add(e);
            Grid.Edit.EditorAnnouncementRequested += Announced.Add;
            Grid.Render();
        }

        public EditSession Edit => Grid.Edit;
        public EditableTrip Editable(int i) => (EditableTrip)Trips[i];

        /// <summary>The rule of the issue: the end must come after the start.</summary>
        public Fixture WithRule()
        {
            Edit.RowValidating += (_, e) =>
            {
                var trip = (Trip)e.DataItem;
                if (trip.End > trip.Start) return;
                e.Result = CellValidationResult.Error("End must be after Start");
                e.ErrorColumn = End;
            };
            return this;
        }

        /// <summary>Opens the cell's editor and types over its value, without committing.</summary>
        public void Open(int row, KumikoColumn column, string text)
        {
            Grid.Select(row, Grid.Source.Columns.ToList().IndexOf(column));
            Grid.Key(KumikoKey.F2);
            Assert.True(Edit.IsEditing);
            foreach (char c in text) Grid.Type(c);
        }

        /// <summary>Edits a cell and commits the cell alone, staying on it.</summary>
        public void Change(int row, KumikoColumn column, string text)
        {
            Open(row, column, text);
            Assert.True(Edit.CommitEdit(Grid.Source));
            Grid.Selection.IsEditing = false;
        }
    }

    // ── The default ───────────────────────────────────────────────

    [Fact]
    public void CellMode_IsTheDefault_AndOpensNoRowEdit()
    {
        Assert.Equal(KumikoEditCommitUnit.Cell, new EditSession().EditCommitUnit);
        var f = new Fixture(mode: KumikoEditCommitUnit.Cell).WithRule();

        f.Change(0, f.End, "1");
        f.Grid.Key(KumikoKey.Down);

        Assert.False(f.Edit.IsRowEditing);
        Assert.Equal(1, f.Grid.Selection.CurrentCell.Row);
        Assert.Equal(1, f.Trips[0].End);
        Assert.Empty(f.Editable(0).Calls);
        Assert.Empty(f.Ended);
        Assert.Empty(f.Refused);
        Assert.True(f.Edit.CommitRowEdit(f.Grid.Source));
        f.Edit.CancelRowEdit(f.Grid.Source);
        Assert.Equal(1, f.Trips[0].End);
    }

    // ── The transaction ───────────────────────────────────────────

    [Fact]
    public void TheFirstCommittedCell_OpensTheRowEdit_OnceForTheRow()
    {
        var f = new Fixture();
        int values = 0;
        f.Edit.CellValueChanged += (_, _) => values++;

        f.Open(0, f.Start, "5");
        Assert.False(f.Edit.IsRowEditing);
        Assert.True(f.Edit.CommitEdit(f.Grid.Source));
        Assert.True(f.Edit.IsRowEditing);
        Assert.Same(f.Trips[0], f.Edit.RowEditItem);
        f.Change(0, f.End, "6");

        Assert.Equal(new[] { "Begin" }, f.Editable(0).Calls);
        Assert.Equal(2, values); // each cell is still reported
        Assert.Empty(f.Ended);
    }

    [Fact]
    public void AnUnchangedOrRefusedCell_OpensNoRowEdit()
    {
        var f = new Fixture();
        f.Open(0, f.Start, "10"); // its value already
        Assert.True(f.Edit.CommitEdit(f.Grid.Source));
        Assert.False(f.Edit.IsRowEditing);

        f.Edit.CellValidator = (_, _, _) => CellValidationResult.Error("no");
        f.Open(0, f.Start, "5");
        Assert.False(f.Edit.CommitEdit(f.Grid.Source));
        Assert.False(f.Edit.IsRowEditing);
        Assert.Empty(f.Editable(0).Calls);
    }

    [Fact]
    public void AValueTheItemRefuses_LeavesNoRowEditBehind()
    {
        var f = new Fixture();
        f.Start.ValueSetter = (_, _) => throw new InvalidOperationException("locked");
        f.Open(0, f.Start, "5");

        Assert.False(f.Edit.CommitEdit(f.Grid.Source));

        Assert.False(f.Edit.IsRowEditing);
        Assert.Equal(new[] { "Begin", "Cancel" }, f.Editable(0).Calls);
        Assert.Empty(f.Ended);
        Assert.True(f.Edit.IsEditing);
    }

    [Fact]
    public void LeavingTheRow_CommitsIt_WithOneChangePerColumn()
    {
        var f = new Fixture();
        IReadOnlyList<KumikoCellChange>? pending = null;
        f.Edit.RowValidating += (_, e) => { pending = e.PendingChanges; Assert.Equal(0, e.RowIndex); };
        f.Change(0, f.Start, "5");
        f.Change(0, f.End, "30");
        f.Change(0, f.Start, "7");

        f.Grid.Key(KumikoKey.Down);

        var ended = Assert.Single(f.Ended);
        Assert.True(ended.Committed);
        Assert.Same(f.Trips[0], ended.DataItem);
        Assert.Equal(new[] { new KumikoCellChange(f.Trips[0], f.Start) { OldValue = 10, NewValue = 7 }, new(f.Trips[0], f.End) { OldValue = 20, NewValue = 30 } }, ended.Changes);
        Assert.Equal(new[] { "Begin", "End" }, f.Editable(0).Calls);
        Assert.Equal(1, f.Grid.Selection.CurrentCell.Row);
        Assert.Equal(2, pending!.Count);
        Assert.False(f.Edit.IsRowEditing);
        Assert.Equal("Row saved", f.Announced.Last());
    }

    [Fact]
    public void ACellChangedBack_IsNotAChange()
    {
        var f = new Fixture();
        f.Change(0, f.Start, "5");
        f.Change(0, f.Start, "10");
        Assert.True(f.Edit.CommitRowEdit(f.Grid.Source));
        Assert.Empty(Assert.Single(f.Ended).Changes);
    }

    public static TheoryData<string> ItemKinds => new() { "plain", "editable", "lazy" };

    private static Func<Trip> Kind(string kind) => kind switch
    {
        "plain" => () => new Trip(),
        "lazy" => () => new LazyTrip(),
        _ => () => new EditableTrip(),
    };

    [Theory, MemberData(nameof(ItemKinds))]
    public void Escape_TakesTheWholeRowBack_AndKeepsTheSelection(string kind)
    {
        var f = new Fixture(Kind(kind));
        f.Change(0, f.Start, "5");
        f.Change(0, f.End, "6");

        Assert.True(f.Grid.Key(KumikoKey.Escape).Handled);

        Assert.Equal((10, 20), (f.Trips[0].Start, f.Trips[0].End));
        Assert.Equal("20", f.Grid.Source.GetCellDisplayText(0, f.End));
        Assert.False(Assert.Single(f.Ended).Committed);
        Assert.Equal(2, f.Ended[0].Changes.Count);
        Assert.False(f.Edit.IsRowEditing);
        Assert.Equal(new CellPosition(0, 2), f.Grid.Selection.CurrentCell);
        Assert.Equal("Row changes discarded", f.Announced.Last());

        f.Grid.Key(KumikoKey.Escape); // now it clears the selection, as ever
        Assert.False(f.Grid.Selection.CurrentCell.IsValid);
    }

    [Fact]
    public void Escape_InAnOpenEditor_CancelsThatCellOnly()
    {
        var f = new Fixture();
        f.Change(0, f.Start, "5");
        f.Open(0, f.End, "6");

        f.Grid.Key(KumikoKey.Escape);

        Assert.True(f.Edit.IsRowEditing);
        Assert.Equal((5, 20), (f.Trips[0].Start, f.Trips[0].End));
    }

    [Fact]
    public void CancelRowEdit_RestoresInOneViewChange()
    {
        var f = new Fixture(() => new Trip());
        f.Change(0, f.Start, "5");
        f.Change(0, f.End, "6");
        int changes = 0;
        f.Grid.Source.ViewChanged += (_, _) => changes++;

        f.Edit.CancelRowEdit(f.Grid.Source);

        Assert.Equal(1, changes);
    }

    [Theory]
    [InlineData(InputModifiers.Control)]
    [InlineData(InputModifiers.Meta)]
    public void CommandEnter_CommitsTheCellAndTheRow_InPlace(InputModifiers modifier)
    {
        var f = new Fixture();
        f.Open(0, f.Start, "5");

        Assert.True(f.Grid.Key(KumikoKey.Enter, modifier).Handled);

        Assert.True(Assert.Single(f.Ended).Committed);
        Assert.Equal(new CellPosition(0, 1), f.Grid.Selection.CurrentCell);
        Assert.False(f.Edit.IsEditing);
        Assert.False(f.Grid.Selection.IsEditing);
    }

    // ── Validation ────────────────────────────────────────────────

    public static TheoryData<string> WaysOut => new() { "Down", "Enter", "Tab", "Tap", "SetCurrentCell", "Select", "Clear", "BeginEdit", "CommandEnter" };

    private static void Leave(Fixture f, string way)
    {
        var g = f.Grid;
        switch (way)
        {
            case "Down": g.Key(KumikoKey.Down); break;
            case "Enter": f.Open(0, f.Name, "x"); g.Key(KumikoKey.Enter); break;
            case "Tab": g.Select(0, 3); g.Key(KumikoKey.Tab); break;
            case "Tap": g.Tap(10, g.RowY(2)); break;
            case "SetCurrentCell": g.Selection.CurrentCell = new CellPosition(3, 0); break;
            case "Select": g.Selection.HandleRowSelection(3, false, false); break;
            case "Clear": g.Selection.Clear(); break;
            case "BeginEdit": f.Edit.BeginEdit(3, 0, f.Name, g.Source, new KumikoRect(0, 0, 60, 36)); break;
            case "CommandEnter": g.Key(KumikoKey.Enter, InputModifiers.Control); break;
        }
    }

    [Theory, MemberData(nameof(WaysOut))]
    public void ARefusedRow_KeepsTheCurrentCell_OnTheErrorColumn(string way)
    {
        var f = new Fixture().WithRule();
        f.Change(0, f.End, "1");
        f.Grid.Select(0, 0);

        Leave(f, way);

        Assert.True(f.Edit.IsRowEditing);
        Assert.Same(f.Trips[0], f.Edit.RowEditItem);
        Assert.Equal(new CellPosition(0, 2), f.Grid.Selection.CurrentCell);
        Assert.DoesNotContain(3, f.Grid.Selection.SelectedRows);
        var refused = Assert.Single(f.Refused);
        Assert.Equal("End must be after Start", refused.Result.ErrorMessage);
        Assert.Same(f.End, refused.Column);
        Assert.False(refused.Committed);
        Assert.Single(f.Grid.RenderRecorded().TextsEqual("End must be after Start"));
        Assert.Equal(new[] { "Begin" }, f.Editable(0).Calls);

        // Correcting the cell lets the row go
        if (f.Edit.IsEditing) f.Edit.CancelEdit();
        f.Change(0, f.End, "90");
        f.Grid.Key(KumikoKey.Down);
        Assert.True(Assert.Single(f.Ended).Committed);
        Assert.Equal(1, f.Grid.Selection.CurrentCell.Row);
    }

    [Theory, MemberData(nameof(WaysOut))]
    public void AGoodRow_IsLeftByEveryWayOut(string way)
    {
        var f = new Fixture().WithRule();
        f.Change(0, f.End, "90");
        f.Grid.Select(0, 0);

        Leave(f, way);

        Assert.True(Assert.Single(f.Ended).Committed);
        Assert.False(f.Edit.IsRowEditing);
    }

    [Fact]
    public void TabOntoTheNextRow_WhenRefused_OpensTheEditorOfTheErrorCell_WithTheMessage()
    {
        var f = new Fixture().WithRule();
        f.Change(0, f.End, "1");
        f.Grid.Select(0, 3);

        Assert.True(f.Grid.Key(KumikoKey.Tab).Handled);

        Assert.True(f.Edit.IsCellBeingEdited(0, 2));
        Assert.Equal("End must be after Start", f.Edit.CurrentValidation?.ErrorMessage);
        f.Grid.Type('9'); // a new attempt
        Assert.Null(f.Edit.CurrentValidation);
    }

    [Fact]
    public void Tab_CommitsTheRowOnlyWhenItLeavesIt()
    {
        var f = new Fixture();
        f.Open(0, f.Start, "5");
        f.Grid.Key(KumikoKey.Tab);
        Assert.True(f.Edit.IsCellBeingEdited(0, 2));
        Assert.True(f.Edit.IsRowEditing);
        Assert.Empty(f.Ended);

        f.Grid.Key(KumikoKey.Tab); // to Done
        f.Grid.Key(KumikoKey.Tab); // to the next row
        Assert.Equal(new CellPosition(1, 0), f.Grid.Selection.CurrentCell);
        Assert.Single(f.Ended);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TabOutOfTheGrid_CommitsTheRow_OrStaysWhenRefused(bool valid)
    {
        var f = new Fixture().WithRule();
        f.Change(4, f.End, valid ? "99" : "1");
        f.Grid.Select(4, 3);

        Assert.True(f.Grid.Input.WouldHandleTab(f.Grid.Selection, f.Grid.Source, backwards: false));
        var e = f.Grid.Key(KumikoKey.Tab);

        Assert.Equal(!valid, e.Handled); // left to the host, which moves the focus on
        Assert.Equal(!valid, f.Edit.IsRowEditing);
    }

    [Fact]
    public void AWarning_IsShownOnce_AndAcceptedByTheNextCommit()
    {
        var f = new Fixture();
        f.Edit.RowValidating += (_, e) => e.Result = CellValidationResult.Warning("sure?");
        f.Change(0, f.Start, "5");

        Assert.False(f.Edit.CommitRowEdit(f.Grid.Source));
        Assert.Same(f.Start, Assert.Single(f.Refused).Column); // no error column: the last changed cell
        f.Change(0, f.Start, "6");
        Assert.False(f.Edit.CommitRowEdit(f.Grid.Source)); // another value asks again
        Assert.True(f.Edit.CommitRowEdit(f.Grid.Source));
    }

    [Fact]
    public void EndEditThatThrows_RefusesTheRow()
    {
        var f = new Fixture();
        f.Editable(0).EndEditThrows = new InvalidOperationException("constraint");
        f.Change(0, f.Start, "5");

        f.Grid.Key(KumikoKey.Down);

        Assert.Equal(0, f.Grid.Selection.CurrentCell.Row);
        Assert.Equal("constraint", Assert.Single(f.Refused).Result.ErrorMessage);
        f.Grid.Key(KumikoKey.Escape);
        Assert.Equal(10, f.Trips[0].Start);
    }

    [Fact]
    public void AHandlerMayCancelTheRow_OrCallBack()
    {
        var f = new Fixture();
        f.Edit.RowValidating += (_, _) =>
        {
            Assert.False(f.Edit.CommitRowEdit(f.Grid.Source)); // already on it
            f.Edit.CancelRowEdit(f.Grid.Source);
        };
        f.Change(0, f.Start, "5");
        Assert.True(f.Edit.CommitRowEdit(f.Grid.Source));
        Assert.False(Assert.Single(f.Ended).Committed);
        Assert.Equal(10, f.Trips[0].Start);
    }

    [Fact]
    public void CellRules_StillRun_AnnotationsAndMask()
    {
        var f = new Fixture();
        f.Edit.AnnotationValidation = KumikoAnnotationValidation.On;
        f.Open(0, f.Name, "x");
        f.Grid.Key(KumikoKey.Backspace);
        Assert.False(f.Edit.CommitRowEdit(f.Grid.Source)); // the open cell is refused first: Name is required
        Assert.False(f.Edit.IsRowEditing);
        Assert.True(f.Edit.IsEditing);
        f.Edit.CancelEdit();

        f.Name.EditorMask = "##-##";
        f.Open(0, f.Name, "12");
        Assert.False(f.Edit.CommitRowEdit(f.Grid.Source));
        Assert.Equal("T0", f.Trips[0].Name);
    }

    // ── Boolean cells, deleting, read-only ────────────────────────

    [Fact]
    public void ABooleanToggle_IsPartOfTheRow()
    {
        var f = new Fixture();
        f.Grid.Select(0, 3);
        f.Grid.Key(KumikoKey.Space);
        Assert.True(f.Trips[0].Done);
        Assert.True(f.Edit.IsRowEditing);

        f.Grid.Key(KumikoKey.Escape);
        Assert.False(f.Trips[0].Done);
    }

    [Fact]
    public void TogglingAnotherRow_CommitsFirst_OrDoesNotHappen()
    {
        var f = new Fixture().WithRule();
        f.Change(0, f.End, "1");
        f.Edit.ToggleBooleanCell(1, 3, f.Done, f.Grid.Source);
        Assert.False(f.Trips[1].Done);

        f.Change(0, f.End, "90");
        f.Edit.ToggleBooleanCell(1, 3, f.Done, f.Grid.Source);
        Assert.True(f.Trips[1].Done);
        Assert.Same(f.Trips[1], f.Edit.RowEditItem);
    }

    [Fact]
    public void DeletingTheEditedRow_EndsItsEdit_EvenWhenItIsInvalid()
    {
        var f = new Fixture().WithRule();
        f.Grid.Input.AllowDeleting = true;
        var doomed = f.Editable(0);
        f.Grid.Selection.HandleRowSelection(0, false, false);
        f.Change(0, f.End, "1");

        f.Grid.Key(KumikoKey.Delete);

        Assert.DoesNotContain(doomed, f.Trips);
        Assert.False(Assert.Single(f.Ended).Committed);
        Assert.Equal(new[] { "Begin", "Cancel" }, doomed.Calls);
        Assert.False(f.Edit.IsRowEditing);
        Assert.Equal(20, doomed.End);
    }

    [Fact]
    public void ACanceledDelete_LeavesTheRowEditOpen()
    {
        var f = new Fixture();
        f.Grid.Input.RowsDeleting += (_, e) => e.Cancel = true;
        f.Grid.Selection.HandleRowSelection(0, false, false);
        f.Change(0, f.End, "1");
        f.Grid.Input.DeleteSelectedRows(f.Grid.Scroll, f.Grid.Selection, f.Grid.Style, f.Grid.Source);
        Assert.True(f.Edit.IsRowEditing);
        Assert.Equal(1, f.Trips[0].End);
    }

    [Fact]
    public void DeletingOtherRows_NeedsAGoodRow()
    {
        var f = new Fixture().WithRule();
        f.Change(0, f.End, "1");
        Assert.False(f.Grid.Input.DeleteRows(new object[] { f.Trips[2] }, f.Grid.Scroll, f.Grid.Selection, f.Grid.Style, f.Grid.Source));
        Assert.Equal(5, f.Trips.Count);
    }

    [Fact]
    public void ReadOnly_CancelsTheRowEdit_AndCellModeCommitsIt()
    {
        var f = new Fixture();
        f.Change(0, f.Start, "5");
        f.Edit.IsReadOnly = true;
        Assert.Equal(10, f.Trips[0].Start);
        Assert.False(f.Ended[0].Committed);

        f.Edit.IsReadOnly = false;
        f.Change(0, f.Start, "5");
        f.Edit.EditCommitUnit = KumikoEditCommitUnit.Cell;
        Assert.Equal(5, f.Trips[0].Start);
        Assert.True(f.Ended[1].Committed);
    }

    // ── View changes ──────────────────────────────────────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHeaderTap_CommitsTheRow_OrDoesNotSort(bool valid)
    {
        var f = new Fixture().WithRule();
        f.Change(0, f.End, valid ? "99" : "1");

        f.Grid.Tap(70, InputGrid.HeaderY);

        Assert.Equal(valid ? KumikoSortDirection.Ascending : KumikoSortDirection.None, f.Start.SortDirection);
        Assert.Equal(!valid, f.Edit.IsRowEditing);
    }

    [Fact]
    public void ASortFromCode_FollowsTheItem()
    {
        var f = new Fixture();
        f.Change(0, f.Start, "99");
        f.Grid.Source.SetSort(f.Start, KumikoSortDirection.Ascending);

        Assert.True(f.Edit.IsRowEditing);
        Assert.Equal(4, f.Grid.Source.IndexOfItem(f.Trips[0]));
        Assert.Equal(4, f.Edit.RowEditIndex);
        f.Grid.Select(4, 1);
        Assert.Empty(f.Ended); // still the same row
        f.Grid.Select(0, 1);
        Assert.Single(f.Ended);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFilterThatHidesTheRow_CommitsIt_OrTakesItBackWhenRefused(bool valid)
    {
        var f = new Fixture().WithRule();
        var trip = f.Trips[0];
        f.Change(0, f.End, valid ? "99" : "1");

        f.Grid.Source.SetFilter(item => !ReferenceEquals(item, trip));

        Assert.False(f.Edit.IsRowEditing);
        Assert.Equal(valid, Assert.Single(f.Ended).Committed);
        Assert.Equal(valid ? 99 : 20, trip.End);
    }

    [Fact]
    public void AWriteThatFiltersTheRowOut_EndsTheRowEdit_WithTheChangeRecorded()
    {
        var f = new Fixture();
        f.Grid.Source.SetFilter(item => ((Trip)item).End < 50);
        f.Change(0, f.End, "99");

        Assert.False(f.Edit.IsRowEditing);
        var change = Assert.Single(Assert.Single(f.Ended).Changes);
        Assert.Equal((20, 99), (change.OldValue, change.NewValue));
    }

    [Fact]
    public void CollapsingTheGroup_CommitsTheRow()
    {
        var f = new Fixture();
        f.Grid.Source.SetGroupDescriptions(new[] { new GroupDescription("Done") });
        f.Grid.Render();
        f.Change(1, f.Start, "5");
        f.Grid.Source.CollapseAllGroups();
        Assert.True(Assert.Single(f.Ended).Committed);
    }

    [Fact]
    public void AnItemRemovedFromOutside_IsRestored()
    {
        var f = new Fixture();
        var trip = f.Editable(0);
        f.Change(0, f.Start, "5");

        f.Trips.RemoveAt(0);

        Assert.False(Assert.Single(f.Ended).Committed);
        Assert.Equal(10, trip.Start);
        Assert.False(f.Edit.IsRowEditing);
    }

    [Fact]
    public void OtherChangesFromOutside_KeepTheRowEdit()
    {
        var f = new Fixture();
        f.Change(1, f.Start, "5");
        f.Trips.Insert(0, new EditableTrip { Name = "new" });
        f.Trips.RemoveAt(4);

        Assert.True(f.Edit.IsRowEditing);
        Assert.Equal(2, f.Edit.RowEditIndex);
        f.Grid.Key(KumikoKey.Escape);
        Assert.Equal(11, f.Trips[2].Start);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReplacingTheItems_CommitsFirst_OrTakesItBackWhenRefused(bool valid)
    {
        var f = new Fixture().WithRule();
        var trip = f.Trips[0];
        f.Change(0, f.Start, "5");
        f.Open(0, f.End, valid ? "99" : "1");

        f.Grid.Source.SetItems(new ObservableCollection<Trip>());

        Assert.False(f.Edit.IsRowEditing);
        Assert.False(f.Edit.IsEditing);
        Assert.Equal(valid, Assert.Single(f.Ended).Committed);
        Assert.Equal(valid ? (5, 99) : (10, 20), (trip.Start, trip.End));
    }

    [Fact]
    public void ARowEdit_WorksOnAReadOnlyList()
    {
        var f = new Fixture();
        f.Grid.Source.SetItems(f.Trips.ToArray()); // values can change, the list cannot
        f.Grid.Render();
        f.Change(0, f.Start, "5");
        f.Grid.Key(KumikoKey.Down);
        Assert.True(Assert.Single(f.Ended).Committed);
    }

    // ── The edit form ─────────────────────────────────────────────

    [Fact]
    public void FormMode_CommitsTheRowEditBeforeTheFormOpens()
    {
        var f = new Fixture();
        int forms = 0;
        f.Edit.EditFormRequested += (_, _) => forms++;
        f.Change(0, f.Start, "5");
        f.Edit.EditMode = KumikoEditMode.Form;
        Assert.Single(f.Ended);

        f.Grid.Select(0, 3);
        f.Grid.Key(KumikoKey.Space); // a Boolean cell still toggles in place
        Assert.True(f.Edit.IsRowEditing);
        f.Grid.Select(0, 1);
        f.Grid.Key(KumikoKey.F2);
        Assert.Equal(1, forms);
        Assert.Equal(2, f.Ended.Count);
    }

    [Fact]
    public void TheForm_AsksTheRowRule_AndReportsTheSave()
    {
        var f = new Fixture(mode: KumikoEditCommitUnit.Cell).WithRule();
        var form = f.Edit.CreateEditForm(f.Grid.Source, f.Trips[0]);
        var end = form.Fields.Single(field => field.Column == f.End);
        end.Value = 1;

        Assert.False(form.TryCommit(out var invalid));
        Assert.Same(end, Assert.Single(invalid));
        Assert.Equal("End must be after Start", end.Error);
        Assert.Equal(20, f.Trips[0].End);
        Assert.Equal(new[] { "Begin", "Cancel" }, f.Editable(0).Calls);
        Assert.Empty(f.Ended);

        end.Value = 99;
        Assert.True(form.TryCommit(out _));
        Assert.Equal(99, Assert.Single(Assert.Single(f.Ended).Changes).NewValue);
    }

    [Fact]
    public void TheForm_ShowsARowLevelError_AndAWarningOnce()
    {
        var f = new Fixture(mode: KumikoEditCommitUnit.Cell);
        var verdict = CellValidationResult.Error("no");
        f.Edit.RowValidating += (_, e) => e.Result = verdict;
        var added = new EditableTrip { Name = "x" };
        var form = f.Edit.CreateEditForm(f.Grid.Source, added, isNewItem: true);
        Assert.False(form.TryCommit(out _));
        Assert.Equal("no", form.Error);
        Assert.Equal(5, f.Trips.Count);

        verdict = CellValidationResult.Warning("sure?");
        Assert.False(form.TryCommit(out _));
        Assert.True(form.TryCommit(out _));
        Assert.Same(added, f.Trips[5]);
        Assert.Single(f.Ended);
    }

    // ── Drawing, wiring ───────────────────────────────────────────

    [Fact]
    public void TheRowsBar_IsDrawnWhileTheRowIsEdited()
    {
        var f = new Fixture();
        f.Grid.Style.EditingRowIndicatorColor = new KumikoColor(1, 2, 3);
        bool Drawn() => f.Grid.RenderRecorded().Fills.Any(r => r.Color.Equals(new KumikoColor(1, 2, 3)) && r.Rect.Equals(new KumikoRect(0, 40, 3, 36)));

        Assert.False(Drawn());
        f.Change(0, f.Start, "5");
        Assert.True(Drawn());
        f.Grid.Style.EditingRowIndicatorColor = KumikoColor.Transparent;
        Assert.False(Drawn());
        f.Grid.Style.EditingRowIndicatorColor = new KumikoColor(1, 2, 3);
        f.Grid.Key(KumikoKey.Escape);
        Assert.False(Drawn());
    }

    [Fact]
    public void TheEngine_ConnectsTheSelection()
    {
        var f = new Fixture();
        var engine = new KumikoGridEngine(f.Grid.Source);
        engine.EditSession.EditCommitUnit = KumikoEditCommitUnit.Row;
        engine.EditSession.RowValidating += (_, e) => e.Result = CellValidationResult.Error("no");
        engine.Selection.CurrentCell = new CellPosition(0, 1);
        engine.EditSession.ToggleBooleanCell(0, 3, f.Done, engine.Source);

        engine.Selection.CurrentCell = new CellPosition(2, 1);

        Assert.Equal(new CellPosition(0, 3), engine.Selection.CurrentCell);
    }

    [Fact]
    public void EventArgs_RejectNull()
    {
        var none = Array.Empty<KumikoCellChange>();
        Assert.Throws<ArgumentNullException>(() => new KumikoRowValidatingEventArgs(null!, 0, none));
        Assert.Throws<ArgumentNullException>(() => new KumikoRowValidatingEventArgs(this, 0, null!));
        Assert.Throws<ArgumentNullException>(() => new KumikoRowEditEndedEventArgs(null!, true, none));
        Assert.Throws<ArgumentNullException>(() => new KumikoRowEditEndedEventArgs(this, true, null!));
        Assert.Throws<ArgumentNullException>(() => new EditSession().CommitRowEdit(null!));
        Assert.Throws<ArgumentNullException>(() => new EditSession().CancelRowEdit(null!));
    }
}
