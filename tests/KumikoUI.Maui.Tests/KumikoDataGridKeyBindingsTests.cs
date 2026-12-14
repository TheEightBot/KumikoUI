using System.Collections.ObjectModel;
using System.Windows.Input;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's key surface (#342): <c>KeyBindings</c>, <c>PreviewKeyDown</c> and <c>PreviewKeyDownCommand</c>.</summary>
public class KumikoDataGridKeyBindingsTests
{
    private sealed record Person(string Name, int Age);

    private sealed class RecordingCommand(Action<object?> execute, bool canExecute = true) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => canExecute;
        public void Execute(object? parameter) => execute(parameter);
    }

    private static KumikoDataGrid Grid()
    {
        var people = new ObservableCollection<Person>(Enumerable.Range(0, 6).Select(i => new Person($"P{i}", 20 + i)));
        var grid = new KumikoDataGrid { ItemsSource = people, AnnounceChanges = false };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 120 });
        grid.Columns.Add(new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 80 });
        return grid;
    }

    private static KumikoKeyEventArgs Press(KumikoDataGrid grid, KumikoKey key, InputModifiers modifiers = InputModifiers.None)
    {
        var scroll = new ScrollState { ViewportWidth = 600, ViewportHeight = 600 };
        var e = new KumikoKeyEventArgs { Key = key, Modifiers = modifiers };
        grid.InputController.HandleKey(e, scroll, grid.Selection, grid.GridStyle, grid.DataSource);
        return e;
    }

    [Fact]
    public void KeyBindings_AreTheControllersTable_AndTheDefaultOnes()
    {
        var grid = Grid();

        Assert.Same(grid.InputController.KeyBindings, grid.KeyBindings);
        Assert.Equal(KumikoKeyCommand.Activate, grid.KeyBindings[new KumikoShortcut(KumikoKey.Enter, InputModifiers.None)]);

        var table = new KumikoKeyBindings();
        grid.KeyBindings = table;
        Assert.Same(table, grid.InputController.KeyBindings);
    }

    [Fact]
    public void ARemap_ChangesWhatTheKeyDoes()
    {
        var grid = Grid();
        grid.Selection.CurrentCell = new CellPosition(1, 0);
        grid.KeyBindings[new KumikoShortcut(KumikoKey.Enter, InputModifiers.None)] = KumikoKeyCommand.MoveRight;

        Assert.True(Press(grid, KumikoKey.Enter).Handled);

        Assert.Equal(new CellPosition(1, 1), grid.Selection.CurrentCell);
    }

    [Fact]
    public void PreviewKeyDown_ReSurfacesTheControllerEvent_AndCanTakeTheKey()
    {
        var grid = Grid();
        grid.Selection.CurrentCell = new CellPosition(1, 0);
        KumikoKey seen = KumikoKey.None;
        EventHandler<KumikoPreviewKeyEventArgs> handler = (_, e) => { seen = e.Key; e.Handled = true; };
        grid.PreviewKeyDown += handler;

        Assert.True(Press(grid, KumikoKey.Down).Handled);
        Assert.Equal(KumikoKey.Down, seen);
        Assert.Equal(new CellPosition(1, 0), grid.Selection.CurrentCell);

        grid.PreviewKeyDown -= handler;
        Press(grid, KumikoKey.Down);
        Assert.Equal(new CellPosition(2, 0), grid.Selection.CurrentCell);
    }

    [Fact]
    public void PreviewKeyDownCommand_RunsWithTheArguments_AndCanTakeTheKey()
    {
        var grid = Grid();
        grid.Selection.CurrentCell = new CellPosition(1, 0);
        KumikoPreviewKeyEventArgs? args = null;
        grid.PreviewKeyDownCommand = new RecordingCommand(p => { args = (KumikoPreviewKeyEventArgs)p!; args.Handled = true; });

        Press(grid, KumikoKey.Down);

        Assert.NotNull(args);
        Assert.Equal(KumikoKey.Down, args!.Key);
        Assert.Equal(new CellPosition(1, 0), grid.Selection.CurrentCell);
    }

    [Fact]
    public void PreviewKeyDownCommand_IsSkippedWhenItCannotExecute_AndWhenCleared()
    {
        var grid = Grid();
        grid.Selection.CurrentCell = new CellPosition(1, 0);
        int runs = 0;
        grid.PreviewKeyDownCommand = new RecordingCommand(_ => runs++, canExecute: false);
        Press(grid, KumikoKey.Down);
        Assert.Equal(0, runs);

        grid.PreviewKeyDownCommand = new RecordingCommand(_ => runs++);
        Press(grid, KumikoKey.Down);
        Assert.Equal(1, runs);

        grid.PreviewKeyDownCommand = null;
        Press(grid, KumikoKey.Down);
        Assert.Equal(1, runs);
    }
}
