using System.Collections.ObjectModel;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's undo surface (#363): the bindable properties, methods and commands.</summary>
public class KumikoDataGridUndoTests
{
    private sealed class Person
    {
        public bool Active { get; set; }
    }

    private static (KumikoDataGrid Grid, ObservableCollection<Person> People) Create()
    {
        var people = new ObservableCollection<Person> { new(), new() };
        var grid = new KumikoDataGrid { ItemsSource = people, AnnounceChanges = false };
        grid.Columns.Add(new KumikoColumn { Header = "Active", PropertyName = "Active", ColumnType = KumikoColumnType.Boolean });
        return (grid, people);
    }

    private static void Toggle(KumikoDataGrid grid, int row) =>
        grid.EditSession.ToggleBooleanCell(row, 0, grid.Columns[0], grid.DataSource);

    [Fact]
    public void TheDefault_RecordsNothing()
    {
        var (grid, people) = Create();
        Assert.False(grid.IsUndoEnabled);
        Assert.Equal(100, grid.MaxUndoDepth);
        Toggle(grid, 0);
        Assert.False(grid.CanUndo);
        Assert.False(grid.UndoCommand.CanExecute(null));
        Assert.False(grid.Undo());
        Assert.True(people[0].Active);
    }

    [Fact]
    public void TheMethodsAndCommands_UndoAndRedo_AndFollowTheState()
    {
        var (grid, people) = Create();
        grid.IsUndoEnabled = true;
        int undoChanges = 0;
        grid.UndoCommand.CanExecuteChanged += (_, _) => undoChanges++;
        var properties = new List<string?>();
        grid.PropertyChanged += (_, e) => properties.Add(e.PropertyName);

        Toggle(grid, 0);
        Assert.True(grid.CanUndo);
        Assert.Contains(nameof(KumikoDataGrid.CanUndo), properties);
        Assert.Equal(1, undoChanges);

        grid.UndoCommand.Execute(null);
        Assert.False(people[0].Active);
        Assert.False(grid.CanUndo);
        Assert.True(grid.CanRedo);
        Assert.True(grid.RedoCommand.CanExecute(null));
        grid.RedoCommand.Execute(null);
        Assert.True(people[0].Active);
        Assert.True(grid.Undo());
        Assert.True(grid.Redo());

        grid.IsUndoEnabled = false;
        Assert.False(grid.CanUndo);
    }

    [Fact]
    public void MaxUndoDepth_LimitsTheSteps()
    {
        var (grid, _) = Create();
        grid.IsUndoEnabled = true;
        grid.MaxUndoDepth = 1;
        Toggle(grid, 0);
        Toggle(grid, 1);
        Assert.True(grid.Undo());
        Assert.False(grid.CanUndo);
    }
}
