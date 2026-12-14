using System.Collections.ObjectModel;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's new-item row surface (#348): the bindable properties, events, command and the focus-loss commit.</summary>
public class KumikoDataGridNewRowTests
{
    private sealed class Person
    {
        public bool Active { get; set; }
        public string Name { get; set; } = "";
    }

    private static (KumikoDataGrid Grid, ObservableCollection<Person> People) Create()
    {
        var people = new ObservableCollection<Person> { new() { Name = "Ann" } };
        var grid = new KumikoDataGrid { ItemsSource = people, AnnounceChanges = false, NewRowPosition = KumikoNewRowPosition.Bottom };
        grid.Columns.Add(new KumikoColumn { Header = "Active", PropertyName = "Active", ColumnType = KumikoColumnType.Boolean });
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name" });
        return (grid, people);
    }

    private static void Toggle(KumikoDataGrid grid) =>
        grid.EditSession.ToggleBooleanCell(-1, 0, grid.Columns[0], grid.DataSource);

    [Fact]
    public void TheDefaults()
    {
        var grid = new KumikoDataGrid();
        Assert.Equal(KumikoNewRowPosition.None, grid.NewRowPosition);
        Assert.Null(grid.NewItemCommittedCommand);
        Assert.False(grid.BeginAddNew());
    }

    [Fact]
    public void AddingAnItem_ReachesTheEventsAndTheCommand()
    {
        var (grid, people) = Create();
        var item = new Person { Name = "New" };
        object? parameter = null;
        var committed = new List<object>();
        grid.AddingNewItem += (_, e) => e.NewItem = item;
        grid.NewItemCommitted += (_, e) => committed.Add(e.DataItem);
        grid.NewItemCommittedCommand = new Command<object>(e => parameter = e);

        Assert.True(grid.BeginAddNew());
        Assert.Single(people);
        Assert.True(grid.CommitRowEdit());

        Assert.Same(item, people[1]);
        Assert.Same(item, Assert.Single(committed));
        Assert.Same(item, Assert.IsType<KumikoNewItemCommittedEventArgs>(parameter).DataItem);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FocusLoss_AddsTheItem_OrDropsAnUntouchedOne(bool entered)
    {
        var (grid, people) = Create();
        Assert.True(grid.BeginAddNew());
        if (entered) Toggle(grid);
        grid.OnKeyboardFocusLeft();
        Assert.Equal(entered ? 2 : 1, people.Count);
        Assert.False(grid.EditSession.IsNewItemPending);
    }

    [Fact]
    public void AReadOnlyGrid_AddsNothing()
    {
        var (grid, people) = Create();
        grid.IsReadOnly = true;
        Assert.False(grid.BeginAddNew());
        grid.IsReadOnly = false;
        Assert.True(grid.BeginAddNew());
        grid.CancelRowEdit();
        Assert.Single(people);
    }

    [Fact]
    public void InFormMode_AFormForANewRecordOpens()
    {
        var (grid, people) = Create();
        grid.EditMode = KumikoEditMode.Form;
        KumikoEditForm? form = null;
        grid.EditFormOpening += (_, e) => (form, e.Handled) = (e.Form, true);
        Assert.False(grid.BeginAddNew());
        Assert.True(form!.IsNewItem);
        Assert.True(form.TryCommit());
        Assert.Equal(2, people.Count);
    }

    [Fact]
    public void ShowingAForm_DropsAnUntouchedItem()
    {
        var (grid, people) = Create();
        grid.EditFormOpening += (_, e) => e.Handled = true;
        Assert.True(grid.BeginAddNew());
        Assert.True(grid.ShowEditForm(people[0]));
        Assert.Single(people);
    }
}
