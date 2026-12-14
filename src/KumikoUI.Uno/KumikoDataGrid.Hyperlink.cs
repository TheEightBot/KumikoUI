using System.Windows.Input;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Hyperlink columns (#375): <c>ColumnType="Hyperlink"</c> cells open their URI when the text is tapped, or on Enter
/// or Space. Core does the work (see <see cref="KumikoInputController.HyperlinkTapped"/>); this host supplies the
/// platform launcher and the command.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="HyperlinkTappedCommand"/> dependency property.</summary>
    public static readonly DependencyProperty HyperlinkTappedCommandProperty =
        DependencyProperty.Register(
            nameof(HyperlinkTappedCommand), typeof(ICommand), typeof(KumikoDataGrid), new PropertyMetadata(null));

    /// <summary>
    /// Executed when a hyperlink cell is activated, with the <see cref="KumikoHyperlinkTappedEventArgs"/> as its
    /// parameter, before the link is opened. Set <see cref="KumikoHyperlinkTappedEventArgs.Handled"/> from
    /// <see cref="HyperlinkTapped"/> to stop the grid opening it.
    /// </summary>
    public ICommand? HyperlinkTappedCommand
    {
        get => (ICommand?)GetValue(HyperlinkTappedCommandProperty);
        set => SetValue(HyperlinkTappedCommandProperty, value);
    }

    /// <summary>
    /// Raised when a <see cref="KumikoColumnType.Hyperlink"/> cell is tapped on its text, or activated with Enter or
    /// Space. The grid then opens the cell's URI through <see cref="UriLauncher"/>, unless a handler sets
    /// <see cref="KumikoHyperlinkTappedEventArgs.Handled"/> or the scheme is not <c>http</c>, <c>https</c>,
    /// <c>mailto</c> or <c>tel</c>.
    /// </summary>
    public event EventHandler<KumikoHyperlinkTappedEventArgs>? HyperlinkTapped
    {
        add => _inputController.HyperlinkTapped += value;
        remove => _inputController.HyperlinkTapped -= value;
    }

    /// <summary>
    /// Opens a hyperlink cell's URI. Defaults to the platform launcher (<c>Windows.System.Launcher</c>); assign
    /// another to open links in the app, or <c>null</c> to open nothing (<see cref="HyperlinkTapped"/> still fires).
    /// </summary>
    public IKumikoUriLauncher? UriLauncher
    {
        get => _inputController.UriLauncher;
        set => _inputController.UriLauncher = value;
    }

    private void InitializeHyperlinks()
    {
        _inputController.UriLauncher = new KumikoControlHost.UnoKumikoUriLauncher();
        _inputController.HyperlinkTapped += OnHyperlinkTappedForCommand;
    }

    private void OnHyperlinkTappedForCommand(object? sender, KumikoHyperlinkTappedEventArgs e)
        => KumikoCommands.TryExecute(HyperlinkTappedCommand, e);
}
