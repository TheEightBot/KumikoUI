using System.Collections.ObjectModel;
using System.Windows.Input;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// The tap and context-menu surface of the MAUI <see cref="KumikoDataGrid"/> (#100): <c>CellTapped</c>,
/// <c>HeaderTapped</c> and <c>ContextMenuRequested</c> re-surface the input controller's events, and their commands
/// run with the event arguments.
/// </summary>
public class KumikoDataGridInputEventsTests
{
    private sealed record Person(string Name, int Age);

    private sealed class RecordingCommand : ICommand
    {
        public List<object?> Parameters { get; } = new();
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => Parameters.Add(parameter);
    }

    // Header 0-40 (default height), rows of the default height below it; Name is x 0-120, Age x 120-200.
    private static KumikoDataGrid Grid()
    {
        var grid = new KumikoDataGrid
        {
            ItemsSource = new ObservableCollection<Person>(Enumerable.Range(0, 5).Select(i => new Person($"P{i}", 20 + i))),
            AnnounceChanges = false, // the announcement timer needs a real dispatcher
        };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 120 });
        grid.Columns.Add(new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 80 });
        return grid;
    }

    private static float RowY(KumikoDataGrid grid, int row) =>
        grid.GridStyle.HeaderHeight + row * grid.GridStyle.RowHeight + grid.GridStyle.RowHeight / 2;

    /// <summary>The grid raises the event for a drag on a row's bottom edge, and measures the row for a double-click (#403).</summary>
    [Fact]
    public void RowResized_IsRaised_ForADragAndADoubleClick()
    {
        var grid = Grid();
        grid.AllowRowResize = true;
        grid.Columns[0].TextWrap = KumikoTextWrap.Word;
        var heights = new List<float>();
        grid.RowResized += (_, e) => heights.Add(e.NewHeight);
        var scroll = new ScrollState { ViewportWidth = 400, ViewportHeight = 400 };
        float edge = RowY(grid, 1) + grid.GridStyle.RowHeight / 2;
        void Send(InputAction action, float y, int clicks = 1) => grid.InputController.HandlePointer(
            new KumikoPointerEventArgs { X = 50, Y = y, Action = action, Button = PointerButton.Primary, ClickCount = clicks },
            scroll, grid.Selection, grid.GridStyle, grid.DataSource);

        Send(InputAction.Pressed, edge);
        Send(InputAction.Moved, edge + 30);
        Send(InputAction.Released, edge + 30);
        Send(InputAction.Pressed, edge + 30, clicks: 2);
        Send(InputAction.Released, edge + 30, clicks: 2);

        Assert.Equal(new[] { grid.GridStyle.RowHeight + 30, grid.GridStyle.RowHeight }, heights); // one line of text
    }

    private static void Click(KumikoDataGrid grid, float x, float y, PointerButton button)
    {
        var scroll = new ScrollState { ViewportWidth = 400, ViewportHeight = 400 };
        foreach (var action in new[] { InputAction.Pressed, InputAction.Released })
        {
            grid.InputController.HandlePointer(new KumikoPointerEventArgs { X = x, Y = y, Action = action, Button = button },
                scroll, grid.Selection, grid.GridStyle, grid.DataSource);
        }
    }

    [Fact]
    public void RightClick_RaisesContextMenuRequested_AndRunsItsCommand_WithoutSorting()
    {
        var grid = Grid();
        var command = new RecordingCommand();
        grid.ContextMenuRequestedCommand = command;
        var raised = new List<KumikoContextRequestedEventArgs>();
        grid.ContextMenuRequested += (_, e) => raised.Add(e);

        Click(grid, 150, 20, PointerButton.Secondary);

        var e = Assert.Single(raised);
        Assert.Same(e, Assert.Single(command.Parameters));
        Assert.Equal(KumikoContextTrigger.SecondaryButton, e.Trigger);
        Assert.Equal("Age", e.Column?.PropertyName);
        Assert.Equal(KumikoSortDirection.None, grid.Columns[1].SortDirection);
    }

    [Fact]
    public void RightClick_OnARow_ReportsItsItem()
    {
        var grid = Grid();
        var command = new RecordingCommand();
        grid.ContextMenuRequestedCommand = command;

        Click(grid, 60, RowY(grid, 2), PointerButton.Secondary);

        var e = Assert.IsType<KumikoContextRequestedEventArgs>(Assert.Single(command.Parameters));
        Assert.Equal(new Person("P2", 22), e.DataItem);
        Assert.Equal(2, e.RowIndex);
    }

    [Fact]
    public void PrimaryTaps_RaiseCellTappedAndHeaderTapped_AndRunTheirCommands()
    {
        var grid = Grid();
        var cellCommand = new RecordingCommand();
        var headerCommand = new RecordingCommand();
        grid.CellTappedCommand = cellCommand;
        grid.HeaderTappedCommand = headerCommand;
        int cellEvents = 0, headerEvents = 0;
        grid.CellTapped += (_, _) => cellEvents++;
        grid.HeaderTapped += (_, _) => headerEvents++;

        Click(grid, 60, RowY(grid, 1), PointerButton.Primary);
        Click(grid, 60, 20, PointerButton.Primary);

        var cell = Assert.IsType<KumikoCellTappedEventArgs>(Assert.Single(cellCommand.Parameters));
        Assert.Equal(1, cell.RowIndex);
        var header = Assert.IsType<KumikoHeaderTappedEventArgs>(Assert.Single(headerCommand.Parameters));
        Assert.Equal("Name", header.Column.PropertyName);
        Assert.Equal((1, 1), (cellEvents, headerEvents));
        Assert.Equal(KumikoSortDirection.Ascending, grid.Columns[0].SortDirection);
    }

    [Fact]
    public void HoveringTheGrid_RaisesCellPointerEnteredAndExited_AndReportsHoveredHit()
    {
        var grid = Grid();
        var log = new List<string>();
        grid.CellPointerEntered += (_, e) => log.Add($"in {e.RowIndex},{e.ColumnIndex}");
        grid.CellPointerExited += (_, e) => log.Add($"out {e.RowIndex},{e.ColumnIndex}");
        var scroll = new ScrollState { ViewportWidth = 400, ViewportHeight = 400 };

        void Hover(float x, float y, InputAction action = InputAction.Hover) =>
            grid.InputController.HandlePointer(new KumikoPointerEventArgs { X = x, Y = y, Action = action, Button = PointerButton.None },
                scroll, grid.Selection, grid.GridStyle, grid.DataSource);

        Hover(60, RowY(grid, 1));
        Assert.Equal(1, grid.HoveredHit.RowIndex);
        Hover(150, RowY(grid, 1));
        Hover(150, RowY(grid, 1) + 2); // inside the cell
        Hover(0, 0, InputAction.Exited);

        Assert.Equal(new[] { "in 1,0", "out 1,0", "in 1,1", "out 1,1" }, log);
        Assert.Equal(HitRegion.None, grid.HoveredHit.Region);
    }
}
