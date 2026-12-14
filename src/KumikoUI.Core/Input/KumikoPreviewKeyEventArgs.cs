using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>
/// A key about to reach the grid, raised by <see cref="KumikoInputController.PreviewKeyDown"/> before the grid acts on
/// it. Set <see cref="Handled"/> to take the key from the grid.
/// </summary>
/// <remarks>
/// The same instance is reused for every key press so that typing allocates nothing: read it during the event and do
/// not keep it. Key-up events and keys that an open popup (a filter popup, a menu, the column chooser) takes are not
/// previewed.
/// </remarks>
public sealed class KumikoPreviewKeyEventArgs : EventArgs
{
    /// <summary>The key.</summary>
    public KumikoKey Key { get; internal set; }

    /// <summary>The character the key types, when it types one.</summary>
    public char? Character { get; internal set; }

    /// <summary>The modifier keys held.</summary>
    public InputModifiers Modifiers { get; internal set; }

    /// <summary>Whether a cell editor is open: the key would go to the editor first.</summary>
    public bool IsEditing { get; internal set; }

    /// <summary>The current cell.</summary>
    public CellPosition CurrentCell { get; internal set; }

    /// <summary>
    /// What the grid would do with the key: the command its <see cref="KumikoInputController.KeyBindings"/> bind it to.
    /// <see cref="KumikoKeyCommand.None"/> when the key is not bound and while a cell is being edited (the editor's
    /// keys are not commands).
    /// </summary>
    public KumikoKeyCommand Command { get; internal set; }

    /// <summary>
    /// Set to true to take the key: the grid does nothing with it, the editor does not see it, and the host reports it
    /// handled so the page does not act on it either.
    /// </summary>
    public bool Handled { get; set; }
}
