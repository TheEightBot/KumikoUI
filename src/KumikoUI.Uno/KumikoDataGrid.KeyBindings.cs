using System.Windows.Input;
using Microsoft.UI.Xaml;
using KumikoUI.Core.Input;

namespace KumikoUI.Uno;

/// <summary>
/// Remappable keys (#342): <see cref="KeyBindings"/> says which key runs which grid command, and
/// <see cref="PreviewKeyDown"/> (or <see cref="PreviewKeyDownCommand"/>) sees every key first and can take it. The
/// table and the events live in Core (<see cref="KumikoInputController.KeyBindings"/>); this file is the host surface.
/// </summary>
public partial class KumikoDataGrid
{
    private bool _previewKeyCommandHooked;

    /// <summary>
    /// Which key runs which command while no cell is being edited. The default is
    /// <see cref="KumikoKeyBindings.CreateDefault"/>: the keys the grid has always handled. Change the table in place
    /// (<c>grid.KeyBindings[new KumikoShortcut(KumikoKey.Enter, InputModifiers.None)] = KumikoKeyCommand.MoveRight</c>) or
    /// assign another. Removing the navigation keys can make the grid unusable without a pointer. Plain property (not
    /// a dependency property); never null.
    /// </summary>
    public KumikoKeyBindings KeyBindings
    {
        get => _inputController.KeyBindings;
        set => _inputController.KeyBindings = value;
    }

    /// <summary>
    /// Raised for every key press before the grid acts on it (after an open popup, before the cell editor). Set
    /// <see cref="KumikoPreviewKeyEventArgs.Handled"/> to take the key. The arguments are reused: read them during the
    /// event. It re-surfaces <see cref="KumikoInputController.PreviewKeyDown"/>.
    /// </summary>
    public event EventHandler<KumikoPreviewKeyEventArgs>? PreviewKeyDown
    {
        add => _inputController.PreviewKeyDown += value;
        remove => _inputController.PreviewKeyDown -= value;
    }

    /// <summary>Identifies the <see cref="PreviewKeyDownCommand"/> dependency property.</summary>
    public static readonly DependencyProperty PreviewKeyDownCommandProperty =
        DependencyProperty.Register(
            nameof(PreviewKeyDownCommand), typeof(ICommand), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) => ((KumikoDataGrid)d).HookPreviewKeyCommand(e.NewValue != null)));

    /// <summary>
    /// Executed, with the <see cref="KumikoPreviewKeyEventArgs"/> as its parameter, for every key press before the grid
    /// acts on it, as a <see cref="PreviewKeyDown"/> handler does (the command can set
    /// <see cref="KumikoPreviewKeyEventArgs.Handled"/>; it is synchronous). Skipped when its <c>CanExecute</c> says no.
    /// </summary>
    public ICommand? PreviewKeyDownCommand
    {
        get => (ICommand?)GetValue(PreviewKeyDownCommandProperty);
        set => SetValue(PreviewKeyDownCommandProperty, value);
    }

    private void HookPreviewKeyCommand(bool hasCommand)
    {
        if (!hasCommand || _previewKeyCommandHooked) return;
        _previewKeyCommandHooked = true;
        _inputController.PreviewKeyDown += OnPreviewKeyDownForCommand;
    }

    private void OnPreviewKeyDownForCommand(object? sender, KumikoPreviewKeyEventArgs e)
    {
        var command = PreviewKeyDownCommand;
        if (command != null && command.CanExecute(e)) command.Execute(e);
    }
}
