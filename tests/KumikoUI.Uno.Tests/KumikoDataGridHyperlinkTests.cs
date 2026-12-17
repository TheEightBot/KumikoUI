using System.Collections.ObjectModel;
using System.Windows.Input;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Uno.Tests.Accessibility;

namespace KumikoUI.Uno.Tests;

/// <summary>The Uno host side of hyperlink columns (#375): the event, the command and the launcher.</summary>
[Collection(UnoControlCollection.Name)]
public class KumikoDataGridHyperlinkTests
{
    private sealed record Company(string Name, string Url);

    private sealed class RecordingCommand : ICommand
    {
        public List<object?> Parameters { get; } = new();
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => Parameters.Add(parameter);
    }

    private sealed class Launcher : IKumikoUriLauncher
    {
        public List<Uri> Launched { get; } = new();
        public Task<bool> LaunchAsync(Uri uri)
        {
            Launched.Add(uri);
            return Task.FromResult(true);
        }
    }

    private static KumikoDataGrid Grid()
    {
        var grid = new KumikoDataGrid
        {
            ItemsSource = new ObservableCollection<Company>(new[] { new Company("Acme", "https://example.com/acme") }),
            AnnounceChanges = false,
        };
        grid.Columns.Add(new KumikoColumn
        {
            Header = "Site", PropertyName = "Name", Width = 120,
            ColumnType = KumikoColumnType.Hyperlink, HyperlinkUriPath = "Url",
        });
        return grid;
    }

    private static void Tap(KumikoDataGrid grid)
    {
        var scroll = new ScrollState { ViewportWidth = 400, ViewportHeight = 400 };
        float y = grid.GridStyle.HeaderHeight + grid.GridStyle.RowHeight / 2;
        foreach (var action in new[] { InputAction.Pressed, InputAction.Released })
        {
            grid.InputController.HandlePointer(new KumikoPointerEventArgs { X = 10, Y = y, Action = action, Button = PointerButton.Primary },
                scroll, grid.Selection, grid.GridStyle, grid.DataSource);
        }
    }

    [Fact]
    public void TheDefaultLauncher_IsThePlatformOne()
    {
        Assert.IsType<KumikoControlHost.UnoKumikoUriLauncher>(Grid().UriLauncher);
    }

    [Fact]
    public void ATap_RaisesTheEvent_RunsTheCommand_AndLaunchesTheUri()
    {
        var grid = Grid();
        var launcher = new Launcher();
        var command = new RecordingCommand();
        grid.UriLauncher = launcher;
        grid.HyperlinkTappedCommand = command;
        var raised = new List<KumikoHyperlinkTappedEventArgs>();
        grid.HyperlinkTapped += (_, e) => raised.Add(e);

        Tap(grid);

        var e = Assert.Single(raised);
        Assert.Same(e, Assert.Single(command.Parameters));
        Assert.Equal(new Uri("https://example.com/acme"), e.Uri);
        Assert.Equal(new Uri("https://example.com/acme"), Assert.Single(launcher.Launched));
    }

    [Fact]
    public void Handled_StopsTheLaunch()
    {
        var grid = Grid();
        var launcher = new Launcher();
        grid.UriLauncher = launcher;
        grid.HyperlinkTapped += (_, e) => e.Handled = true;

        Tap(grid);

        Assert.Empty(launcher.Launched);
    }

    [Fact]
    public void ANullLauncher_StillRaisesTheEvent()
    {
        var grid = Grid();
        grid.UriLauncher = null;
        int raised = 0;
        grid.HyperlinkTapped += (_, _) => raised++;

        Tap(grid);

        Assert.Equal(1, raised);
    }
}
