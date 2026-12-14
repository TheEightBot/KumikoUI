using System.Collections.ObjectModel;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's row edit surface (#351): the bindable properties, events, command and the focus-loss commit.</summary>
public class KumikoDataGridRowEditTests
{
    private sealed class Person
    {
        public bool Active { get; set; }
        public string Name { get; set; } = "";
    }

    private static (KumikoDataGrid Grid, ObservableCollection<Person> People) Create()
    {
        var people = new ObservableCollection<Person> { new() { Name = "Ann" }, new() { Name = "Bob" } };
        var grid = new KumikoDataGrid { ItemsSource = people, AnnounceChanges = false, EditCommitUnit = KumikoEditCommitUnit.Row };
        grid.Columns.Add(new KumikoColumn { Header = "Active", PropertyName = "Active", ColumnType = KumikoColumnType.Boolean });
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name" });
        return (grid, people);
    }

    private static void Toggle(KumikoDataGrid grid, int row) =>
        grid.EditSession.ToggleBooleanCell(row, 0, grid.Columns[0], grid.DataSource);

    [Fact]
    public void TheDefaults()
    {
        var grid = new KumikoDataGrid();
        Assert.Equal(KumikoEditCommitUnit.Cell, grid.EditCommitUnit);
        Assert.True(grid.CommitRowEditOnFocusLoss);
        Assert.Null(grid.RowEditEndedCommand);
        Assert.True(grid.CommitRowEdit());
        grid.CancelRowEdit();
    }

    [Fact]
    public void RowEdits_ReachTheEventsAndTheCommand()
    {
        var (grid, people) = Create();
        var ended = new List<bool>();
        object? parameter = null;
        grid.RowEditEnded += (_, e) => ended.Add(e.Committed);
        grid.RowEditEndedCommand = new Command<object>(e => parameter = e);
        bool refuse = true;
        grid.RowValidating += (_, e) => { if (refuse) e.Result = CellValidationResult.Error("no"); };

        Toggle(grid, 0);
        Assert.False(grid.CommitRowEdit());
        grid.Selection.CurrentCell = new CellPosition(1, 0);
        Assert.Equal(0, grid.Selection.CurrentCell.Row);

        refuse = false;
        Assert.True(grid.CommitRowEdit());
        Toggle(grid, 1);
        grid.CancelRowEdit();

        Assert.Equal(new[] { true, false }, ended);
        Assert.IsType<KumikoRowEditEndedEventArgs>(parameter);
        Assert.True(people[0].Active);
        Assert.False(people[1].Active);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LosingTheFocus_CommitsTheRow_WhenAsked(bool commit)
    {
        var (grid, _) = Create();
        grid.CommitRowEditOnFocusLoss = commit;
        Toggle(grid, 0);
        grid.OnKeyboardFocusLeft();
        Assert.Equal(!commit, grid.EditSession.IsRowEditing);
    }

    [Fact]
    public void ANewItemsSource_CommitsTheRow()
    {
        var (grid, people) = Create();
        bool? committed = null;
        grid.RowEditEnded += (_, e) => committed = e.Committed;
        Toggle(grid, 0);
        grid.ItemsSource = new List<Person>();
        Assert.True(committed);
        Assert.True(people[0].Active);
    }

    [Fact]
    public void ARefusedRow_KeepsTheFormClosed()
    {
        var (grid, people) = Create();
        grid.RowValidating += (_, e) => e.Result = CellValidationResult.Error("no");
        grid.EditFormOpening += (_, e) => e.Handled = true;
        Toggle(grid, 0);
        Assert.False(grid.ShowEditForm(people[1]));
        grid.CancelRowEdit();
        Assert.True(grid.ShowEditForm(people[1]));
    }
}
