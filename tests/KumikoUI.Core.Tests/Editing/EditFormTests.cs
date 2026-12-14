using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Editing;

/// <summary>
/// The form edit mode's model (#364): <see cref="KumikoEditForm"/> builds its fields from the columns, converts and
/// validates every changed field, writes them as one change (or nothing), adds new records on commit only, and
/// <see cref="KumikoEditMode.Form"/> turns the edit triggers into <see cref="EditSession.EditFormRequested"/>.
/// </summary>
public class EditFormTests
{
    public enum Rank { Junior, Senior }

    public sealed class Person : INotifyPropertyChanged, IDataErrorInfo
    {
        private string _name = "";

        public string Name
        {
            get => _name;
            set { _name = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name))); }
        }

        public int Age { get; set; }
        public decimal Salary { get; set; }
        public bool Active { get; set; }
        public bool? Verified { get; set; }
        public DateTime Hired { get; set; }
        public DateTime Meeting { get; set; }
        public TimeOnly Start { get; set; }
        public Rank Level { get; set; }
        public string Computed => Name + "!";
        public string Photo { get; set; } = "";
        public double Progress { get; set; }

        // The item's own validation: a name of "Nobody" is refused
        public string Error => "";
        public string this[string columnName] => columnName == nameof(Name) && Name == "Nobody" ? "Nobody is not a name." : "";

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class EditableThing : IEditableObject
    {
        public string Name { get; set; } = "";
        public int Count { get; set; }
        public List<string> Calls { get; } = new();
        public void BeginEdit() => Calls.Add("Begin");
        public void EndEdit() => Calls.Add("End");
        public void CancelEdit() => Calls.Add("Cancel");
    }

    private sealed class Fixture
    {
        public ObservableCollection<Person> People { get; } = new()
        {
            new Person { Name = "Alice", Age = 30, Salary = 1000.5m, Active = true, Hired = new DateTime(2020, 1, 2, 9, 30, 0),
                         Meeting = new DateTime(2024, 5, 6, 14, 0, 0), Start = new TimeOnly(8, 15), Level = Rank.Senior },
            new Person { Name = "Bob", Age = 25 },
        };

        public KumikoSource Source { get; } = new() { Culture = CultureInfo.InvariantCulture };
        public EditSession Session { get; } = new();
        public List<CellValueChangedEventArgs> Changed { get; } = new();
        public KumikoColumn Name { get; } = new() { Header = "Name", PropertyName = nameof(Person.Name) };
        public KumikoColumn Age { get; } = new() { Header = "Age", PropertyName = nameof(Person.Age), ColumnType = KumikoColumnType.Numeric };
        public KumikoColumn Salary { get; } = new() { Header = "Salary", PropertyName = nameof(Person.Salary), ColumnType = KumikoColumnType.Numeric, IsReadOnly = true };
        public KumikoColumn Active { get; } = new() { Header = "Active", PropertyName = nameof(Person.Active), ColumnType = KumikoColumnType.Boolean };
        public KumikoColumn Verified { get; } = new() { Header = "Verified", PropertyName = nameof(Person.Verified), ColumnType = KumikoColumnType.Boolean, IsThreeState = true };
        public KumikoColumn Hired { get; } = new() { Header = "Hired", PropertyName = nameof(Person.Hired), ColumnType = KumikoColumnType.Date };
        public KumikoColumn Meeting { get; } = new() { Header = "Meeting", PropertyName = nameof(Person.Meeting), ColumnType = KumikoColumnType.DateTime };
        public KumikoColumn Start { get; } = new() { Header = "Start", PropertyName = nameof(Person.Start), ColumnType = KumikoColumnType.Time };
        public KumikoColumn Level { get; } = new()
        {
            Header = "Level", PropertyName = nameof(Person.Level), ColumnType = KumikoColumnType.ComboBox,
            EditorItems = new[] { Rank.Junior, Rank.Senior },
        };
        public KumikoColumn Computed { get; } = new() { Header = "", PropertyName = nameof(Person.Computed) };
        public KumikoColumn Photo { get; } = new() { Header = "Photo", PropertyName = nameof(Person.Photo), ColumnType = KumikoColumnType.Image };
        public KumikoColumn Progress { get; } = new() { Header = "Progress", PropertyName = nameof(Person.Progress), ColumnType = KumikoColumnType.ProgressBar };
        public KumikoColumn Hidden { get; } = new() { Header = "Hidden", PropertyName = nameof(Person.Name), IsVisible = false };

        public Fixture()
        {
            Source.SetColumns(new[] { Name, Age, Salary, Active, Verified, Hired, Meeting, Start, Level, Computed, Photo, Progress, Hidden });
            Source.SetItems(People);
            Session.CellValueChanged += (_, e) => Changed.Add(e);
        }

        public KumikoEditForm Form(int index = 0) => Session.CreateEditForm(Source, People[index]);
    }

    // ── Fields ────────────────────────────────────────────────────

    [Fact]
    public void Fields_ComeFromTheVisibleColumns_SkippingImageAndProgressColumns()
    {
        var f = new Fixture();

        var form = f.Form();

        Assert.Equal(new[] { "Name", "Age", "Salary", "Active", "Verified", "Hired", "Meeting", "Start", "Level", "Computed" },
            form.Fields.Select(x => x.Label));
        Assert.Same(f.Name, form.Fields[0].Column);
        Assert.Same(form.Fields[1], form["Age"]);
        Assert.Null(form.GetField("Photo"));
    }

    [Fact]
    public void Fields_TakeTheirKindFromTheColumnType()
    {
        var form = new Fixture().Form();

        Assert.Equal(
            new[]
            {
                KumikoEditFormFieldKind.Text, KumikoEditFormFieldKind.Numeric, KumikoEditFormFieldKind.Numeric,
                KumikoEditFormFieldKind.Boolean, KumikoEditFormFieldKind.Boolean, KumikoEditFormFieldKind.Date,
                KumikoEditFormFieldKind.DateTime, KumikoEditFormFieldKind.Time, KumikoEditFormFieldKind.Choice,
                KumikoEditFormFieldKind.Text,
            },
            form.Fields.Select(x => x.Kind));
    }

    [Fact]
    public void Fields_HoldTheValuesInEditorShape()
    {
        var form = new Fixture().Form();

        Assert.Equal("Alice", form["Name"]!.Value);
        Assert.Equal("30", form["Age"]!.Text);
        Assert.Equal(true, form["Active"]!.Value);
        Assert.Null(form["Verified"]!.Value);
        Assert.True(form["Verified"]!.IsThreeState);
        Assert.Equal(new DateTime(2020, 1, 2, 9, 30, 0), form["Hired"]!.Value);
        Assert.Equal(new TimeSpan(8, 15, 0), form["Start"]!.Value);
        Assert.Equal(1, form["Level"]!.SelectedChoiceIndex);
        Assert.Equal(new[] { "Junior", "Senior" }, form["Level"]!.Choices.Select(c => c.Label));
        Assert.All(form.Fields, x => Assert.False(x.IsDirty));
    }

    [Fact]
    public void ReadOnly_ComesFromTheColumn_TheGrid_AndAPropertyWithoutASetter()
    {
        var f = new Fixture();

        var form = f.Form();
        Assert.True(form["Salary"]!.IsReadOnly);
        Assert.True(form["Computed"]!.IsReadOnly);
        Assert.False(form["Name"]!.IsReadOnly);
        Assert.Same(form["Name"], form.FirstEditableField);

        f.Session.IsReadOnly = true;
        Assert.All(f.Form().Fields, x => Assert.True(x.IsReadOnly));
    }

    [Fact]
    public void SettingAReadOnlyField_DoesNothing()
    {
        var field = new Fixture().Form()["Salary"]!;

        field.Text = "5";

        Assert.False(field.IsDirty);
        Assert.Equal("1000.5", field.Text);
    }

    // ── Commit ────────────────────────────────────────────────────

    [Fact]
    public void TryCommit_ConvertsAndWritesEveryChangedField_AndRaisesCellValueChangedPerField()
    {
        var f = new Fixture();
        var form = f.Form();
        int viewChanges = 0;
        f.Source.ViewChanged += (_, _) => viewChanges++;
        KumikoEditFormClosedEventArgs? closed = null;
        form.Closed += (_, e) => closed = e;

        form["Name"]!.Text = "Alicia";
        form["Age"]!.Text = "31";
        form["Level"]!.SelectedChoiceIndex = 0;
        form["Verified"]!.Value = true;

        Assert.True(form.TryCommit(out var invalid));

        Assert.Empty(invalid);
        var alice = f.People[0];
        Assert.Equal(("Alicia", 31, Rank.Junior, (bool?)true), (alice.Name, alice.Age, alice.Level, alice.Verified));
        Assert.Equal(1, viewChanges); // one batch
        Assert.Equal(new[] { f.Name, f.Age, f.Verified, f.Level }, f.Changed.Select(e => e.Column));
        Assert.Equal(31, f.Changed[1].NewValue);
        Assert.Equal(30, f.Changed[1].OldValue);
        Assert.Equal(0, f.Changed[0].RowIndex);
        Assert.Equal(1, f.Changed[1].ColumnIndex);
        Assert.False(form.IsOpen);
        Assert.True(closed!.Committed);
    }

    [Fact]
    public void TryCommit_WithNoChange_ClosesWithoutWriting()
    {
        var f = new Fixture();
        var form = f.Form();

        Assert.True(form.TryCommit());

        Assert.Empty(f.Changed);
        Assert.False(form.IsOpen);
    }

    [Fact]
    public void ADateEditedAlone_KeepsItsTimeOfDay_AndATimeOfADateTimeKeepsItsDate()
    {
        var f = new Fixture();
        var form = f.Form();

        form["Hired"]!.Value = new DateTime(2021, 7, 8);
        form["Start"]!.Value = new TimeSpan(10, 45, 0);
        form["Meeting"]!.Value = new DateTime(2024, 5, 7, 15, 30, 0);
        Assert.True(form.TryCommit());

        Assert.Equal(new DateTime(2021, 7, 8, 9, 30, 0), f.People[0].Hired);
        Assert.Equal(new TimeOnly(10, 45), f.People[0].Start);
        Assert.Equal(new DateTime(2024, 5, 7, 15, 30, 0), f.People[0].Meeting);
    }

    [Fact]
    public void AValueThatDoesNotConvert_IsAnError_AndNothingIsWritten()
    {
        var f = new Fixture();
        var form = f.Form();

        form["Name"]!.Text = "Alicia";
        form["Age"]!.Text = "old";

        Assert.False(form.TryCommit(out var invalid));

        Assert.Same(form["Age"], Assert.Single(invalid));
        Assert.True(form["Age"]!.HasError);
        Assert.True(form.HasErrors);
        Assert.Equal("Alice", f.People[0].Name);
        Assert.Empty(f.Changed);
        Assert.True(form.IsOpen);

        // A change clears the field's message
        form["Age"]!.Text = "32";
        Assert.Null(form["Age"]!.Error);
        Assert.True(form.TryCommit());
        Assert.Equal(32, f.People[0].Age);
    }

    [Fact]
    public void TheCellValidator_RunsWithTheRowColumnAndConvertedValue()
    {
        var f = new Fixture();
        var calls = new List<(int Row, int Column, object? Value)>();
        f.Session.CellValidator = (row, column, value) =>
        {
            calls.Add((row, column, value));
            return value is int age && age > 120 ? CellValidationResult.Error("Too old.") : CellValidationResult.Valid;
        };
        var form = f.Form(1);

        form["Age"]!.Text = "150";
        Assert.False(form.TryCommit());
        Assert.Equal("Too old.", form["Age"]!.Error);
        Assert.Equal((1, 1, (object?)150), calls.Single());
        Assert.Equal(25, f.People[1].Age);
    }

    [Fact]
    public void AWarning_IsShownOnce_ThenSavingTheSameValueAcceptsIt()
    {
        var f = new Fixture();
        f.Session.CellValidator = (_, _, value) =>
            value is int age && age > 60 ? CellValidationResult.Warning("Retirement age?") : CellValidationResult.Valid;
        var form = f.Form();

        form["Age"]!.Text = "65";
        Assert.False(form.TryCommit());
        Assert.Equal("Retirement age?", form["Age"]!.Error);

        Assert.True(form.TryCommit());
        Assert.Equal(65, f.People[0].Age);
    }

    [Fact]
    public void TheItemsOwnValidation_RefusesTheCommit_AndRestoresEveryValue()
    {
        var f = new Fixture();
        var form = f.Form();

        form["Age"]!.Text = "40";
        form["Name"]!.Text = "Nobody";

        Assert.False(form.TryCommit(out var invalid));

        Assert.Equal("Nobody is not a name.", Assert.Single(invalid).Error);
        Assert.Equal(("Alice", 30), (f.People[0].Name, f.People[0].Age));
        Assert.Empty(f.Changed);
    }

    [Fact]
    public void Cancel_WritesNothing_AndClosesTheForm()
    {
        var f = new Fixture();
        var form = f.Form();
        bool? committed = null;
        form.Closed += (_, e) => committed = e.Committed;

        form["Name"]!.Text = "Changed";
        form.CancelCommand.Execute(null);

        Assert.False(committed);
        Assert.False(form.IsOpen);
        Assert.Equal("Alice", f.People[0].Name);
        Assert.False(form.TryCommit());
        Assert.False(form.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void AnEditableObject_IsBracketed_EndEditOnSuccess_CancelEditOnFailure()
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        var name = new KumikoColumn { Header = "Name", PropertyName = nameof(EditableThing.Name) };
        var count = new KumikoColumn { Header = "Count", PropertyName = nameof(EditableThing.Count), ColumnType = KumikoColumnType.Numeric };
        source.SetColumns(new[] { name, count });
        var thing = new EditableThing();
        source.SetItems(new ObservableCollection<EditableThing> { thing });
        var session = new EditSession { CellValidator = (_, _, v) => v is "bad" ? CellValidationResult.Error("No.") : CellValidationResult.Valid };

        var form = session.CreateEditForm(source, thing);
        form["Name"]!.Text = "ok";
        Assert.True(form.TryCommit());
        Assert.Equal(new[] { "Begin", "End" }, thing.Calls);

        thing.Calls.Clear();
        var refused = session.CreateEditForm(source, thing);
        refused["Count"]!.Text = "3";
        refused["Name"]!.Text = "bad";
        Assert.False(refused.TryCommit());
        Assert.Empty(thing.Calls); // validation failed before anything was written
    }

    // ── New records ───────────────────────────────────────────────

    [Fact]
    public void ANewItem_IsAddedOnlyWhenTheFormCommits()
    {
        var f = new Fixture();
        var person = new Person();
        var form = f.Session.CreateEditForm(f.Source, person, isNewItem: true);

        Assert.True(form.IsNewItem);
        Assert.Equal(KumikoStrings.Default.EditFormNewTitle, form.Title);
        form["Name"]!.Text = "Dana";
        form["Age"]!.Text = "22";
        Assert.Equal(2, f.People.Count);

        Assert.True(form.TryCommit());

        Assert.Equal(3, f.People.Count);
        Assert.Same(person, f.People[2]);
        Assert.Equal(("Dana", 22), (person.Name, person.Age));
        Assert.Equal(2, f.Source.IndexOfItem(person));
        Assert.Equal(2, f.Changed[0].RowIndex);
    }

    [Fact]
    public void ANewItem_RefusedByValidation_OrCanceled_IsNotAdded()
    {
        var f = new Fixture();
        var form = f.Session.CreateEditForm(f.Source, new Person(), isNewItem: true);

        form["Age"]!.Text = "x";
        Assert.False(form.TryCommit());
        form.Cancel();

        Assert.Equal(2, f.People.Count);
    }

    [Fact]
    public void ANewItem_ForASourceThatCannotGrow_ReportsAFormError()
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(new[] { new KumikoColumn { Header = "Name", PropertyName = nameof(Person.Name) } });
        source.SetItems(new[] { new Person { Name = "A" } }); // an array
        var item = new Person();
        var form = new EditSession().CreateEditForm(source, item, isNewItem: true);
        form["Name"]!.Text = "B";

        Assert.False(form.TryCommit());

        Assert.Equal(KumikoStrings.Default.EditFormCannotAdd, form.Error);
        Assert.True(form.IsOpen);
        Assert.Equal(1, source.RowCount);
    }

    [Fact]
    public void ANewItem_InAPlainList_IsAddedAndShown()
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(new[] { new KumikoColumn { Header = "Name", PropertyName = nameof(Person.Name) } });
        var list = new List<Person> { new() { Name = "A" } };
        source.SetItems(list);
        var item = new Person();
        var form = new EditSession().CreateEditForm(source, item, isNewItem: true);
        form["Name"]!.Text = "B";

        Assert.True(form.TryCommit());

        Assert.Equal(2, list.Count);
        Assert.Equal(2, source.RowCount);
        Assert.Equal(1, source.IndexOfItem(item));
    }

    // ── Form edit mode ────────────────────────────────────────────

    private sealed class Grid
    {
        public ObservableCollection<Person> Rows { get; } = new() { new Person { Name = "Alice", Age = 30 }, new Person { Name = "Bob", Age = 25 } };
        public KumikoSource Source { get; } = new();
        public KumikoStyle Style { get; } = new();
        public ScrollState Scroll { get; } = new() { ViewportWidth = 400, ViewportHeight = 200 };
        public KumikoSelectionModel Selection { get; }
        public EditSession Edit { get; } = new() { EditMode = KumikoEditMode.Form };
        public KumikoInputController Input { get; } = new();
        public List<KumikoEditFormRequestedEventArgs> Requests { get; } = new();

        public Grid()
        {
            Selection = new KumikoSelectionModel(Source);
            Source.SetColumns(new[]
            {
                new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 150 },
                new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 100, ColumnType = KumikoColumnType.Numeric },
            });
            Source.SetItems(Rows);
            Input.EditSession = Edit;
            Edit.EditFormRequested += (_, e) => Requests.Add(e);
            new KumikoRenderer().Render(new RecordingDrawingContext(), Source, Scroll, Selection, Style, editSession: Edit);
        }

        public void Key(KumikoKey key, char? character = null) =>
            Input.HandleKey(new KumikoKeyEventArgs { Key = key, Character = character }, Scroll, Selection, Style, Source);

        public void DoubleTapRow(int row)
        {
            float y = Style.HeaderHeight + row * Style.RowHeight + Style.RowHeight / 2;
            foreach (var action in new[] { InputAction.Pressed, InputAction.Released })
                Input.HandlePointer(new KumikoPointerEventArgs { X = 75, Y = y, Action = action, ClickCount = 2 }, Scroll, Selection, Style, Source);
        }
    }

    [Fact]
    public void FormMode_TheEditTriggersRequestTheForm_InsteadOfOpeningACellEditor()
    {
        var g = new Grid();

        g.DoubleTapRow(1);
        Assert.False(g.Edit.IsEditing);
        Assert.Same(g.Rows[1], Assert.Single(g.Requests).DataItem);

        g.Selection.CurrentCell = new CellPosition(0, 1);
        g.Key(KumikoKey.F2);
        g.Key(KumikoKey.Character, '7');

        Assert.False(g.Edit.IsEditing);
        Assert.Equal(3, g.Requests.Count);
        Assert.Same(g.Rows[0], g.Requests[1].DataItem);
        Assert.Equal(1, g.Requests[1].ColumnIndex);
        Assert.Equal(30, g.Rows[0].Age);
    }

    [Fact]
    public void InCellMode_IsTheDefault_AndOpensTheCellEditor()
    {
        var g = new Grid();
        g.Edit.EditMode = KumikoEditMode.InCell;

        g.DoubleTapRow(0);

        Assert.True(g.Edit.IsEditing);
        Assert.Empty(g.Requests);
        Assert.Equal(KumikoEditMode.InCell, new EditSession().EditMode);
    }

    [Fact]
    public void FormMode_InAReadOnlyGrid_RequestsNothing()
    {
        var g = new Grid();
        g.Edit.IsReadOnly = true;

        g.DoubleTapRow(0);

        Assert.Empty(g.Requests);
    }

    [Fact]
    public void SwitchingToFormMode_CommitsAnOpenCellEdit()
    {
        var g = new Grid();
        g.Edit.EditMode = KumikoEditMode.InCell;
        g.DoubleTapRow(0);
        g.Key(KumikoKey.Character, 'Z');

        g.Edit.EditMode = KumikoEditMode.Form;

        Assert.False(g.Edit.IsEditing);
    }
}
