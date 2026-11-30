using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Editing;

/// <summary>
/// The edges of the form edit mode (#364): fields over accessors, setters, nested paths and offset dates, choice lists
/// with selectors and member paths, writes that fail part way, new records a source cannot take, the form's commands
/// and notifications, and edit triggers that land on no data row.
/// </summary>
public class EditFormEdgeCaseTests
{
    public sealed class Address
    {
        public string City { get; set; } = "";
    }

    public sealed class Meeting
    {
        public string Title { get; set; } = "";
        public DateTimeOffset Starts { get; set; }
        public DateTimeOffset Ends { get; set; }
        public DateTimeOffset Reminder { get; set; }
        public DateTime Opens { get; set; }
        public DateOnly Day { get; set; }
        public TimeSpan Duration { get; set; }
        public Address? Place { get; set; }
        public int Fragile
        {
            get => _fragile;
            set => _fragile = value < 0 ? throw new ArgumentOutOfRangeException(nameof(value), "No negatives.") : value;
        }
        private int _fragile;
        public string Broken => throw new InvalidOperationException("Cannot read.");
        public object? Tag { get; set; }
    }

    public sealed record Option(int Id, string Name);

    private sealed class Opaque
    {
        public override string ToString() => "opaque";
    }

    private static KumikoSource SourceOf<T>(IEnumerable<T> items, params KumikoColumn[] columns)
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(columns);
        source.SetItems(items);
        return source;
    }

    private static readonly DateTimeOffset Noon = new(2024, 3, 4, 12, 0, 0, TimeSpan.FromHours(2));

    // ── Fields ────────────────────────────────────────────────────

    [Fact]
    public void SelectionAndActionButtonColumns_GetNoField_ButAnActionColumnWithAnEditorDoes()
    {
        var title = new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) };
        var select = new KumikoColumn { Header = "Pick", ColumnType = KumikoColumnType.Selection };
        var actions = new KumikoColumn { Header = "Actions", PropertyName = nameof(Meeting.Title), CustomCellRenderer = new ActionButtonsCellRenderer() };
        var edited = new KumikoColumn
        {
            Header = "Edited", PropertyName = nameof(Meeting.Title), CustomCellRenderer = new ActionButtonsCellRenderer(),
            EditorDescriptor = new TextEditorDescriptor(),
        };
        var nothing = new KumikoColumn { Header = "Nothing" };
        var item = new Meeting();

        var form = new EditSession().CreateEditForm(SourceOf(new[] { item }, title, select, actions, edited, nothing), item);

        Assert.Equal(new[] { "Title", "Edited" }, form.Fields.Select(f => f.Label));
        Assert.False(KumikoEditForm.IsFormColumn(nothing));
    }

    [Fact]
    public void AnAccessorColumn_IsReadOnly_AndASetterColumnIsWritten()
    {
        var item = new Meeting { Title = "Plan" };
        var shown = new KumikoColumn { Header = "Shown", ValueAccessor = o => ((Meeting)o).Title.ToUpperInvariant() };
        var written = new KumikoColumn
        {
            Header = "Written", ValueAccessor = o => ((Meeting)o).Title, ValueSetter = (o, v) => ((Meeting)o).Title = (string)v!,
        };
        var form = new EditSession().CreateEditForm(SourceOf(new[] { item }, shown, written), item);

        Assert.Equal("PLAN", form.Fields[0].Value);
        Assert.True(form.Fields[0].IsReadOnly);
        Assert.False(form.Fields[1].IsReadOnly);

        form.Fields[1].Text = "Review";
        Assert.True(form.TryCommit());
        Assert.Equal("Review", item.Title);
    }

    [Fact]
    public void ANestedPath_IsWritableOnlyWhenItsParentIsSet()
    {
        var city = new KumikoColumn { Header = "City", PropertyName = "Place.City" };
        var missing = new KumikoColumn { Header = "Missing", PropertyName = "Place.Nowhere" };
        var withPlace = new Meeting { Place = new Address { City = "Oslo" } };
        var withoutPlace = new Meeting();
        var source = SourceOf(new[] { withPlace, withoutPlace }, city, missing);
        var session = new EditSession();

        var form = session.CreateEditForm(source, withPlace);
        Assert.False(form["Place.City"]!.IsReadOnly);
        Assert.True(form["Place.Nowhere"]!.IsReadOnly);
        Assert.True(session.CreateEditForm(source, withoutPlace)["Place.City"]!.IsReadOnly);

        form["Place.City"]!.Text = "Bergen";
        Assert.True(form.TryCommit());
        Assert.Equal("Bergen", withPlace.Place!.City);
    }

    [Fact]
    public void AGetterThatThrows_ShowsAnEmptyField()
    {
        var item = new Meeting();
        var broken = new KumikoColumn { Header = "Broken", PropertyName = nameof(Meeting.Broken) };

        var field = new EditSession().CreateEditForm(SourceOf(new[] { item }, broken), item).Fields.Single();

        Assert.Equal(string.Empty, field.Text);
        Assert.True(field.IsReadOnly);
    }

    [Fact]
    public void ATimeColumnHoldingADuration_IsReadOnly_UnlessItFitsInADay()
    {
        var duration = new KumikoColumn { Header = "Duration", PropertyName = nameof(Meeting.Duration), ColumnType = KumikoColumnType.Time };
        var longOne = new Meeting { Duration = TimeSpan.FromHours(30) };
        var negative = new Meeting { Duration = TimeSpan.FromHours(-1) };
        var shortOne = new Meeting { Duration = TimeSpan.FromHours(2) };
        var source = SourceOf(new[] { longOne, negative, shortOne }, duration);
        var session = new EditSession();

        Assert.True(session.CreateEditForm(source, longOne).Fields[0].IsReadOnly);
        Assert.True(session.CreateEditForm(source, negative).Fields[0].IsReadOnly);
        Assert.False(session.CreateEditForm(source, shortOne).Fields[0].IsReadOnly);
    }

    [Fact]
    public void Choices_TakeTheirLabelsAndValuesFromSelectorsOrMemberPaths()
    {
        var options = new object?[] { new Option(1, "One"), new Option(2, "Two"), null };
        var bySelector = new KumikoColumn
        {
            Header = "Selector", PropertyName = nameof(Meeting.Tag), ColumnType = KumikoColumnType.ComboBox, EditorItems = options,
            EditorDisplaySelector = o => ((Option)o).Name, EditorValueSelector = o => ((Option)o).Id,
        };
        var byPath = new KumikoColumn
        {
            Header = "Path", PropertyName = nameof(Meeting.Tag), ColumnType = KumikoColumnType.Picker, EditorItems = options,
            EditorDisplayMemberPath = nameof(Option.Name), EditorValueMemberPath = nameof(Option.Id),
        };
        var byItem = new KumikoColumn
        {
            Header = "Item", PropertyName = nameof(Meeting.Tag), ColumnType = KumikoColumnType.ComboBox, EditorItems = options,
        };
        var noItems = new KumikoColumn { Header = "None", PropertyName = nameof(Meeting.Title), ColumnType = KumikoColumnType.Picker };
        var item = new Meeting { Tag = 2 };

        var form = new EditSession().CreateEditForm(SourceOf(new[] { item }, bySelector, byPath, byItem, noItems), item);

        foreach (var field in form.Fields.Take(2))
        {
            Assert.Equal(new[] { "One", "Two", "" }, field.Choices.Select(c => c.Label));
            Assert.Equal(new object?[] { 1, 2, null }, field.Choices.Select(c => c.Value));
            Assert.Equal(1, field.SelectedChoiceIndex);
        }
        Assert.Equal("Option { Id = 1, Name = One }", form.Fields[2].Choices[0].Label);
        Assert.Same(options[1], form.Fields[2].Choices[1].Value);
        Assert.Equal(KumikoEditFormFieldKind.Text, form.Fields[3].Kind);
        Assert.Empty(form.Fields[3].Choices);
    }

    [Fact]
    public void SelectedChoiceIndex_OutOfRange_ClearsTheValue_AndAChoiceShowsItsValueAsText()
    {
        var column = new KumikoColumn
        {
            Header = "Tag", PropertyName = nameof(Meeting.Tag), ColumnType = KumikoColumnType.ComboBox,
            EditorItems = new object[] { new Opaque(), 3.5 },
        };
        var item = new Meeting();
        var field = new EditSession().CreateEditForm(SourceOf(new[] { item }, column), item).Fields.Single();
        var changes = new List<string?>();
        field.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        field.SelectedChoiceIndex = 0;
        Assert.Equal("opaque", field.Text);
        Assert.Contains(nameof(KumikoEditFormField.SelectedChoiceIndex), changes);

        field.SelectedChoiceIndex = 1;
        Assert.Equal("3.5", field.Text);

        field.SelectedChoiceIndex = 7;
        Assert.Null(field.Value);
        Assert.Equal(-1, field.SelectedChoiceIndex);
        Assert.Equal(string.Empty, field.Text);

        field.SelectedChoiceIndex = 0;
        field.SelectedChoiceIndex = -1;
        Assert.Null(field.Value);
    }

    [Fact]
    public void SettingTextToNull_SetsAnEmptyString()
    {
        var item = new Meeting { Title = "x" };
        var field = new EditSession().CreateEditForm(
            SourceOf(new[] { item }, new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) }), item).Fields[0];

        field.Text = null!;

        Assert.Equal(string.Empty, field.Value);
        Assert.True(field.IsDirty);
    }

    public static TheoryData<KumikoEditFormFieldKind, object?, object?> EditorValues => new()
    {
        { KumikoEditFormFieldKind.Boolean, "yes", null },
        { KumikoEditFormFieldKind.Boolean, false, false },
        { KumikoEditFormFieldKind.Date, Noon, Noon.DateTime },
        { KumikoEditFormFieldKind.Date, new DateOnly(2024, 1, 2), new DateTime(2024, 1, 2) },
        { KumikoEditFormFieldKind.DateTime, "2024-01-02 03:04", new DateTime(2024, 1, 2, 3, 4, 0) },
        { KumikoEditFormFieldKind.Date, "not a date", null },
        { KumikoEditFormFieldKind.Date, 42, null },
        { KumikoEditFormFieldKind.Time, new TimeOnly(9, 30), new TimeSpan(9, 30, 0) },
        { KumikoEditFormFieldKind.Time, new DateTime(2024, 1, 2, 7, 5, 0), new TimeSpan(7, 5, 0) },
        { KumikoEditFormFieldKind.Time, Noon, new TimeSpan(12, 0, 0) },
        { KumikoEditFormFieldKind.Time, "18:45", new TimeSpan(18, 45, 0) },
        { KumikoEditFormFieldKind.Time, "late", null },
        { KumikoEditFormFieldKind.Choice, 5, 5 },
    };

    [Theory]
    [MemberData(nameof(EditorValues))]
    public void ToEditorValue_GivesTheShapeTheEditorHolds(KumikoEditFormFieldKind kind, object? value, object? expected)
    {
        Assert.Equal(expected, KumikoEditFormField.ToEditorValue(kind, value, CultureInfo.InvariantCulture));
    }

    // ── Dates and times ───────────────────────────────────────────

    [Fact]
    public void OffsetDatesAndTimes_KeepTheirOffset_AndTheUneditedPart()
    {
        var item = new Meeting
        {
            Starts = Noon, Ends = Noon, Reminder = Noon,
            Opens = new DateTime(2024, 3, 4, 8, 0, 0), Day = new DateOnly(2024, 3, 4),
        };
        var source = SourceOf(new[] { item },
            new KumikoColumn { Header = "Starts", PropertyName = nameof(Meeting.Starts), ColumnType = KumikoColumnType.Date },
            new KumikoColumn { Header = "Ends", PropertyName = nameof(Meeting.Ends), ColumnType = KumikoColumnType.DateTime },
            new KumikoColumn { Header = "Reminder", PropertyName = nameof(Meeting.Reminder), ColumnType = KumikoColumnType.Time },
            new KumikoColumn { Header = "Opens", PropertyName = nameof(Meeting.Opens), ColumnType = KumikoColumnType.Time },
            new KumikoColumn { Header = "Day", PropertyName = nameof(Meeting.Day), ColumnType = KumikoColumnType.Date });
        var form = new EditSession().CreateEditForm(source, item);

        form["Starts"]!.Value = new DateTime(2024, 3, 10);
        form["Ends"]!.Value = new DateTime(2024, 3, 4, 13, 30, 0);
        form["Reminder"]!.Value = new TimeSpan(11, 45, 0);
        form["Opens"]!.Value = new TimeSpan(9, 15, 0);
        form["Day"]!.Value = new DateTime(2024, 3, 5);
        Assert.True(form.TryCommit());

        var offset = TimeSpan.FromHours(2);
        Assert.Equal(new DateTimeOffset(2024, 3, 10, 12, 0, 0, offset), item.Starts);
        Assert.Equal(new DateTimeOffset(2024, 3, 4, 13, 30, 0, offset), item.Ends);
        Assert.Equal(new DateTimeOffset(2024, 3, 4, 11, 45, 0, offset), item.Reminder);
        Assert.Equal(new DateTime(2024, 3, 4, 9, 15, 0), item.Opens);
        Assert.Equal(new DateOnly(2024, 3, 5), item.Day);
    }

    // ── Commit ────────────────────────────────────────────────────

    [Fact]
    public void AValueThatConvertsBackToTheOriginal_IsNotAChange()
    {
        var item = new Meeting { Fragile = 30 };
        var column = new KumikoColumn { Header = "Fragile", PropertyName = nameof(Meeting.Fragile), ColumnType = KumikoColumnType.Numeric };
        var session = new EditSession();
        int changes = 0;
        session.CellValueChanged += (_, _) => changes++;
        var form = session.CreateEditForm(SourceOf(new[] { item }, column), item);

        form.Fields[0].Text = " 30 ";
        Assert.True(form.Fields[0].IsDirty);
        Assert.True(form.TryCommit());

        Assert.Equal(0, changes);
    }

    [Fact]
    public void ASetterThatThrows_RefusesTheField_AndWritesTheEarlierValuesBack()
    {
        var item = new Meeting { Title = "Plan", Fragile = 1 };
        var title = new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) };
        var fragile = new KumikoColumn { Header = "Fragile", PropertyName = nameof(Meeting.Fragile), ColumnType = KumikoColumnType.Numeric };
        var form = new EditSession().CreateEditForm(SourceOf(new[] { item }, title, fragile), item);

        form["Title"]!.Text = "Review";
        form["Fragile"]!.Text = "-5";

        Assert.False(form.TryCommit(out var invalid));

        Assert.Same(form["Fragile"], Assert.Single(invalid));
        Assert.Contains("No negatives.", form["Fragile"]!.Error);
        Assert.Equal(("Plan", 1), (item.Title, item.Fragile));
        Assert.Equal($"Fragile: {form["Fragile"]!.Error}", form.DescribeRefusal(invalid));
        Assert.True(form.IsOpen);
    }

    [Fact]
    public void AWarning_IsShownAgain_WhenTheValueChanges()
    {
        var item = new Meeting { Fragile = 1 };
        var column = new KumikoColumn { Header = "Fragile", PropertyName = nameof(Meeting.Fragile), ColumnType = KumikoColumnType.Numeric };
        var session = new EditSession
        {
            CellValidator = (_, _, v) => v is > 10 ? CellValidationResult.Warning("Large.") : CellValidationResult.Valid,
        };
        var form = session.CreateEditForm(SourceOf(new[] { item }, column), item);

        form.Fields[0].Text = "11";
        Assert.False(form.TryCommit());
        form.Fields[0].Text = "12";
        Assert.False(form.TryCommit());
        Assert.Equal("Large.", form.Fields[0].Error);
        Assert.True(form.TryCommit());
        Assert.Equal(12, item.Fragile);
    }

    [Fact]
    public void DescribeRefusal_IsTheFormError_ElseNothing()
    {
        var item = new Meeting();
        var form = new EditSession().CreateEditForm(
            SourceOf(new[] { item }, new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) }), item);

        Assert.Null(form.DescribeRefusal(Array.Empty<KumikoEditFormField>()));
    }

    [Fact]
    public void TheForm_RaisesErrorAndHasErrorsChanges_AndItsCommandsFollowIsOpen()
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) },
            new KumikoColumn { Header = "Fragile", PropertyName = nameof(Meeting.Fragile), ColumnType = KumikoColumnType.Numeric },
        });
        source.SetItems(new ReadOnlyCollection<Meeting>(new List<Meeting>()));
        var form = new EditSession().CreateEditForm(source, new Meeting(), isNewItem: true);
        var changes = new List<string?>();
        form.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        int canExecuteChanges = 0;
        form.SaveCommand.CanExecuteChanged += (_, _) => canExecuteChanges++;

        form["Fragile"]!.Text = "x";
        form.SaveCommand.Execute(null);
        Assert.Contains(nameof(KumikoEditForm.HasErrors), changes);

        changes.Clear();
        form["Fragile"]!.Text = "3";
        Assert.Contains(nameof(KumikoEditForm.HasErrors), changes);
        Assert.False(form.HasErrors);

        Assert.True(form.SaveCommand.CanExecute(null));
        form.SaveCommand.Execute(null);
        Assert.Equal(KumikoStrings.Default.EditFormCannotAdd, form.Error);
        Assert.True(form.HasErrors);
        Assert.Equal(form.Error, form.DescribeRefusal(Array.Empty<KumikoEditFormField>()));
        Assert.Contains(nameof(KumikoEditForm.Error), changes);

        form.Cancel();
        form.Cancel(); // already closed
        form.SaveCommand.Execute(null);
        form.CancelCommand.Execute(null);
        Assert.False(form.CancelCommand.CanExecute(null));
        Assert.Equal(1, canExecuteChanges);
    }

    [Fact]
    public void AReadOnlyForm_HasNoFirstEditableField()
    {
        var item = new Meeting();
        var form = new EditSession { IsReadOnly = true }.CreateEditForm(
            SourceOf(new[] { item }, new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) }), item);

        Assert.Null(form.FirstEditableField);
        Assert.Equal(KumikoStrings.Default.EditFormTitle, form.Title);
        Assert.True(form.TryCommit());
    }

    // ── New records ───────────────────────────────────────────────

    [Fact]
    public void ANewItem_ACopiedOrTypedSourceCannotTake_IsNotAdded()
    {
        var title = new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) };
        var copied = SourceOf(new[] { new Meeting() }.Select(m => m), title); // an IEnumerable: the grid keeps a copy
        var typed = SourceOf(new List<Address> { new() }, new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) });

        Assert.False(copied.TryAddItem(new Meeting()));
        Assert.False(typed.TryAddItem(new Meeting()));
        Assert.Equal(1, copied.RowCount);
        Assert.Equal(1, typed.RowCount);
    }

    [Fact]
    public void ANewItem_WithoutChangeNotification_IsAddedToAPlainList()
    {
        var list = new List<Meeting>();
        var source = SourceOf(list, new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) });
        var item = new Meeting();
        var form = new EditSession().CreateEditForm(source, item, isNewItem: true);

        Assert.True(form.TryCommit());

        Assert.Same(item, Assert.Single(list));
        Assert.Equal(1, source.RowCount);
    }

    // ── Form edit mode ────────────────────────────────────────────

    [Fact]
    public void FormMode_RequestsNothing_ForARowThatIsNotARecord()
    {
        var column = new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) };
        var source = SourceOf(new[] { new Meeting { Title = "A" }, new Meeting { Title = "B" } }, column);
        source.AddGroupDescription(new GroupDescription { PropertyName = nameof(Meeting.Title) });
        var session = new EditSession { EditMode = KumikoEditMode.Form };
        var requests = new List<KumikoEditFormRequestedEventArgs>();
        session.EditFormRequested += (_, e) => requests.Add(e);
        var bounds = new KumikoRect(0, 0, 100, 20);

        Assert.True(source.IsGroupHeaderRow(0));
        Assert.False(session.BeginEdit(0, 0, column, source, bounds));
        Assert.False(session.BeginEdit(-1, 0, column, source, bounds));
        Assert.False(session.BeginEdit(source.RowCount, 0, column, source, bounds));
        Assert.Empty(requests);

        Assert.False(session.BeginEdit(1, 0, column, source, bounds));
        var request = Assert.Single(requests);
        Assert.Equal((1, 0), (request.RowIndex, request.ColumnIndex));
        Assert.Same(column, request.Column);
        Assert.Same(source, request.DataSource);
    }

    [Fact]
    public void SwitchingToFormMode_CancelsAnOpenEditWhoseCommitIsRefused()
    {
        var column = new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) };
        var item = new Meeting { Title = "A" };
        var source = SourceOf(new[] { item }, column);
        var session = new EditSession { CellValidator = (_, _, _) => CellValidationResult.Error("Never.") };
        Assert.True(session.BeginEdit(0, 0, column, source, new KumikoRect(0, 0, 100, 20), 'Z'));

        session.EditMode = KumikoEditMode.InCell; // unchanged
        Assert.True(session.IsEditing);
        session.EditMode = KumikoEditMode.Form;

        Assert.False(session.IsEditing);
        Assert.Equal("A", item.Title);
        session.EditMode = KumikoEditMode.InCell;
        Assert.Equal(KumikoEditMode.InCell, session.EditMode);
    }

    // ── Event arguments ───────────────────────────────────────────

    [Fact]
    public void TheEventArguments_RefuseNull_AndAChoiceShowsItsLabel()
    {
        var item = new Meeting();
        var column = new KumikoColumn { Header = "Title", PropertyName = nameof(Meeting.Title) };
        var source = SourceOf(new[] { item }, column);
        var form = new EditSession().CreateEditForm(source, item);

        Assert.Throws<ArgumentNullException>(() => new KumikoEditFormClosedEventArgs(null!, true));
        Assert.Throws<ArgumentNullException>(() => new KumikoEditFormOpeningEventArgs(null!));
        Assert.Throws<ArgumentNullException>(() => new KumikoEditFormRequestedEventArgs(0, 0, null!, item, source));
        Assert.Throws<ArgumentNullException>(() => new KumikoEditFormRequestedEventArgs(0, 0, column, null!, source));
        Assert.Throws<ArgumentNullException>(() => new KumikoEditFormRequestedEventArgs(0, 0, column, item, null!));
        Assert.Throws<ArgumentNullException>(() => new EditSession().CreateEditForm(null!, item));
        Assert.Throws<ArgumentNullException>(() => new EditSession().CreateEditForm(source, null!));

        var opening = new KumikoEditFormOpeningEventArgs(form) { Handled = true, Cancel = true };
        Assert.Same(form, opening.Form);
        Assert.True(opening.Handled && opening.Cancel);
        Assert.Equal(string.Empty, new KumikoEditFormChoice(null!, 1).ToString());
        Assert.Equal("One", new KumikoEditFormChoice("One", 1).ToString());
    }
}
