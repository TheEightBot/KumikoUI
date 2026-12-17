using System.Windows.Input;
using Microsoft.UI.Xaml;
using KumikoUI.Core.Input;

namespace KumikoUI.Uno;

/// <summary>
/// Remappable keys (#342): <see cref="KeyBindings"/> says which key runs which grid command, and
/// <see cref="GridKeyDown"/> (or <see cref="GridKeyDownCommand"/>) sees every key first and can take it. The
/// table and the events live in Core (<see cref="KumikoInputController.KeyBindings"/>); this file is the host surface.
/// </summary>
public partial class KumikoDataGrid
{
    private bool _gridKeyCommandHooked;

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
    /// <see cref="KumikoGridKeyEventArgs.Handled"/> to take the key. The arguments are reused: read them during the
    /// event. It re-surfaces <see cref="KumikoInputController.GridKeyDown"/>.
    /// </summary>
    public event EventHandler<KumikoGridKeyEventArgs>? GridKeyDown
    {
        add => _inputController.GridKeyDown += value;
        remove => _inputController.GridKeyDown -= value;
    }

    /// <summary>Identifies the <see cref="GridKeyDownCommand"/> dependency property.</summary>
    public static readonly DependencyProperty GridKeyDownCommandProperty =
        DependencyProperty.Register(
            nameof(GridKeyDownCommand), typeof(ICommand), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) => ((KumikoDataGrid)d).HookGridKeyCommand(e.NewValue != null)));

    /// <summary>
    /// Executed, with the <see cref="KumikoGridKeyEventArgs"/> as its parameter, for every key press before the grid
    /// acts on it, as a <see cref="GridKeyDown"/> handler does (the command can set
    /// <see cref="KumikoGridKeyEventArgs.Handled"/>; it is synchronous). Skipped when its <c>CanExecute</c> says no.
    /// </summary>
    public ICommand? GridKeyDownCommand
    {
        get => (ICommand?)GetValue(GridKeyDownCommandProperty);
        set => SetValue(GridKeyDownCommandProperty, value);
    }

    private void HookGridKeyCommand(bool hasCommand)
    {
        if (!hasCommand || _gridKeyCommandHooked) return;
        _gridKeyCommandHooked = true;
        _inputController.GridKeyDown += OnGridKeyDownForCommand;
    }

    private void OnGridKeyDownForCommand(object? sender, KumikoGridKeyEventArgs e)
    {
        var command = GridKeyDownCommand;
        if (command != null && command.CanExecute(e)) command.Execute(e);
    }
}
