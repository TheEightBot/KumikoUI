using System.Collections.ObjectModel;
using System.Windows.Input;
using KumikoUI.Core.Models;
using KumikoUI.Uno.Tests.Accessibility;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// The Uno grid's selection rules (#357): <c>CanSelectItem</c>, <c>SelectionChanging</c> and its command reach the
/// selection model, and a canceled change leaves the bound properties alone.
/// </summary>
[Collection(UnoControlCollection.Name)]
public class KumikoDataGridSelectionRulesTests
{
    private sealed record Row(string Name, bool Locked = false);

    private static KumikoDataGrid Grid(out ObservableCollection<Row> rows)
    {
        rows = new ObservableCollection<Row>(Enumerable.Range(0, 5).Select(i => new Row($"R{i}", i == 2)));
        var grid = new KumikoDataGrid { ItemsSource = rows, AnnounceChanges = false };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name" });
        return grid;
    }

    private sealed class RelayCommand(Action<object?> execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute(parameter);
    }

    [Fact]
    public void CanSelectItem_KeepsARowOutOfTheSelection_AndOfTheBoundProperties()
    {
        var grid = Grid(out var rows);
        grid.CanSelectItem = item => !((Row)item).Locked;

        grid.Selection.SelectAll();
        Assert.Equal(4, grid.SelectedItems!.Count);

        grid.SelectedItem = rows[2];
        Assert.Null(grid.SelectedItem);
        Assert.Empty(grid.SelectedItems);

        grid.CanSelectItem = null;
        grid.SelectedItem = rows[2];
        Assert.Same(rows[2], grid.SelectedItem);
    }

    [Fact]
    public void RefreshSelectability_DropsItems_AndUpdatesTheBoundList()
    {
        var grid = Grid(out var rows);
        bool frozen = false;
        grid.CanSelectItem = item => !frozen || item != rows[1];
        grid.Selection.SelectAll();

        frozen = true;
        grid.RefreshSelectability();

        Assert.Equal(4, grid.SelectedItems!.Count);
        Assert.DoesNotContain(rows[1], grid.SelectedItems.Cast<object>());
    }

    [Fact]
    public void SelectionChanging_Cancel_LeavesEveryBoundPropertyAlone()
    {
        var grid = Grid(out var rows);
        grid.SelectedItem = rows[1];
        int changed = 0;
        grid.SelectionChanged += (_, _) => changed++;
        grid.SelectionChanging += (_, e) => e.Cancel = true;

        grid.Selection.SelectAll();
        grid.SelectedItem = rows[3];
        grid.SelectedIndex = 4;

        Assert.Equal(0, changed);
        Assert.Same(rows[1], grid.SelectedItem);
        Assert.Equal(1, grid.SelectedIndex);
        Assert.Same(rows[1], Assert.Single(grid.SelectedItems!.Cast<object>()));
    }

    [Fact]
    public void SelectionChangingCommand_RunsBeforeTheHandlers_AndCanCancel()
    {
        var grid = Grid(out var rows);
        var order = new List<string>();
        grid.SelectionChanging += (_, e) => order.Add($"event {e.Cancel}");
        grid.SelectionChangingCommand = new RelayCommand(p =>
        {
            order.Add("command");
            ((KumikoSelectionChangingEventArgs)p!).Cancel = true;
        });

        grid.Selection.Select(rows[0]);

        Assert.Equal(new[] { "command", "event True" }, order);
        Assert.Null(grid.SelectedItem);

        grid.SelectionChangingCommand = null;
        grid.Selection.Select(rows[0]);
        Assert.Same(rows[0], grid.SelectedItem);
    }

    [Fact]
    public void SelectionChanging_StopsAfterTheLastHandlerLeaves()
    {
        var grid = Grid(out var rows);
        int asked = 0;
        void Handler(object? sender, KumikoSelectionChangingEventArgs e) => asked++;
        grid.SelectionChanging += Handler;
        grid.Selection.Select(rows[0]);
        grid.SelectionChanging -= Handler;
        grid.Selection.Select(rows[1]);

        Assert.Equal(1, asked);
    }
}
