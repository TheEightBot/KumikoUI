namespace KumikoUI.Core.Input;

/// <summary>
/// Which key does what in the grid outside an edit: a table from <see cref="KumikoShortcut"/> to
/// <see cref="KumikoKeyCommand"/>, set on <see cref="KumikoInputController.KeyBindings"/> or the grid's
/// <c>KeyBindings</c> property.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="CreateDefault"/> is the grid's built-in table: every key the grid has always handled, with the modifier
/// combinations it has always handled it with (Alt, and for most keys Control and Meta, make no difference, so each
/// combination is listed). A lookup is exact: <c>(Enter, None)</c> is a different shortcut from <c>(Enter, Shift)</c>,
/// and a remap or <see cref="Remove"/> changes only the combination it names.
/// </para>
/// <para>
/// A shortcut that is not in the table is not a grid command: the grid leaves the key to its other uses (typing starts
/// an edit when <see cref="Editing.EditTrigger.Typing"/> allows) and to the page. A shortcut bound to
/// <see cref="KumikoKeyCommand.None"/> does nothing at all and is left unhandled.
/// </para>
/// <para>
/// Bindings apply while no cell is being edited. The editor's own keys (caret movement, Enter, Escape and Tab
/// during an edit) are not remappable; use <see cref="KumikoInputController.PreviewKeyDown"/> to intercept them.
/// Removing the navigation keys can make the grid unusable without a pointer, and screen-reader announcements do
/// not change with a remap. Control stands for the platform's command key as
/// <see cref="KumikoShortcut"/> does, but a lookup is by the modifiers the host reports, so on Apple keyboards bind
/// <see cref="InputModifiers.Meta"/> where the default table does (Command+C).
/// </para>
/// <para>The table is read on the UI thread when a key arrives: change it there too.</para>
/// </remarks>
public sealed class KumikoKeyBindings
{
    private readonly Dictionary<KumikoShortcut, KumikoKeyCommand> _map = new();

    /// <summary>Creates an empty table: no key is a grid command.</summary>
    public KumikoKeyBindings()
    {
    }

    /// <summary>
    /// The grid's built-in table. Every call returns a new, independent table that behaves exactly as the grid did
    /// before keys could be remapped.
    /// </summary>
    /// <returns>A new table holding the default bindings.</returns>
    public static KumikoKeyBindings CreateDefault()
    {
        var table = new KumikoKeyBindings();
        const int combinations = 16; // every combination of Shift, Control, Alt and Meta
        for (int bits = 0; bits < combinations; bits++)
        {
            var mods = (InputModifiers)bits;
            bool shift = (mods & InputModifiers.Shift) != 0;
            bool control = (mods & InputModifiers.Control) != 0;
            bool command = (mods & (InputModifiers.Control | InputModifiers.Meta)) != 0;

            table.Add(KumikoKey.Up, mods, shift ? KumikoKeyCommand.ExtendUp : KumikoKeyCommand.MoveUp);
            table.Add(KumikoKey.Down, mods, shift ? KumikoKeyCommand.ExtendDown : KumikoKeyCommand.MoveDown);
            table.Add(KumikoKey.Left, mods, shift ? KumikoKeyCommand.ExtendLeft : KumikoKeyCommand.MoveLeft);
            table.Add(KumikoKey.Right, mods, shift ? KumikoKeyCommand.ExtendRight : KumikoKeyCommand.MoveRight);
            table.Add(KumikoKey.PageUp, mods, shift ? KumikoKeyCommand.ExtendPageUp : KumikoKeyCommand.MovePageUp);
            table.Add(KumikoKey.PageDown, mods, shift ? KumikoKeyCommand.ExtendPageDown : KumikoKeyCommand.MovePageDown);
            table.Add(KumikoKey.Home, mods, control
                ? (shift ? KumikoKeyCommand.ExtendFirstCell : KumikoKeyCommand.MoveFirstCell)
                : (shift ? KumikoKeyCommand.ExtendRowStart : KumikoKeyCommand.MoveRowStart));
            table.Add(KumikoKey.End, mods, control
                ? (shift ? KumikoKeyCommand.ExtendLastCell : KumikoKeyCommand.MoveLastCell)
                : (shift ? KumikoKeyCommand.ExtendRowEnd : KumikoKeyCommand.MoveRowEnd));
            table.Add(KumikoKey.Enter, mods, KumikoKeyCommand.Activate);
            table.Add(KumikoKey.F2, mods, KumikoKeyCommand.BeginEdit);
            table.Add(KumikoKey.Escape, mods, KumikoKeyCommand.ClearSelection);
            table.Add(KumikoKey.Tab, mods, shift ? KumikoKeyCommand.PreviousTabStop : KumikoKeyCommand.NextTabStop);
            table.Add(KumikoKey.Space, mods, KumikoKeyCommand.ToggleSelection);
            table.Add(KumikoKey.ContextMenu, mods, KumikoKeyCommand.OpenContextMenu);
            if (control) table.Add(KumikoKey.A, mods, KumikoKeyCommand.SelectAll);
            if (command) table.Add(KumikoKey.C, mods, KumikoKeyCommand.Copy);
            if (command && (mods & InputModifiers.Alt) == 0)
            {
                table.Add(KumikoKey.X, mods, KumikoKeyCommand.Cut);
                table.Add(KumikoKey.V, mods, KumikoKeyCommand.Paste);
            }
        }

        // Delete deletes rows alone, Backspace with Command (and not with Shift or Alt); every other combination is a
        // key the grid knows and leaves to the page, so it never starts an edit by typing.
        for (int bits = 0; bits < combinations; bits++)
        {
            var mods = (InputModifiers)bits;
            table.Add(KumikoKey.Delete, mods, mods == InputModifiers.None ? KumikoKeyCommand.DeleteRows : KumikoKeyCommand.None);
            bool commandBackspace = (mods & InputModifiers.Meta) != 0 && (mods & (InputModifiers.Shift | InputModifiers.Alt)) == 0;
            table.Add(KumikoKey.Backspace, mods, commandBackspace ? KumikoKeyCommand.DeleteRows : KumikoKeyCommand.None);
        }
        return table;
    }

    private void Add(KumikoKey key, InputModifiers modifiers, KumikoKeyCommand command) =>
        _map[new KumikoShortcut(key, modifiers)] = command;

    /// <summary>
    /// The command bound to <paramref name="shortcut"/>; <see cref="KumikoKeyCommand.None"/> when it is not bound. Setting
    /// binds it (or rebinds it); setting <see cref="KumikoKeyCommand.None"/> binds it to nothing, which is different
    /// from <see cref="Remove"/>: the key is then never used for typing either.
    /// </summary>
    /// <param name="shortcut">The key and the modifiers held with it.</param>
    public KumikoKeyCommand this[KumikoShortcut shortcut]
    {
        get => _map.TryGetValue(shortcut, out var command) ? command : KumikoKeyCommand.None;
        set => _map[shortcut] = value;
    }

    /// <summary>Removes the binding of <paramref name="shortcut"/>, so the key is left to the page and to typing.</summary>
    /// <param name="shortcut">The shortcut to remove.</param>
    /// <returns>Whether it was bound.</returns>
    public bool Remove(KumikoShortcut shortcut) => _map.Remove(shortcut);

    /// <summary>Removes every binding. Only keys bound afterward are grid commands.</summary>
    public void Clear() => _map.Clear();

    /// <summary>Gets the command bound to <paramref name="shortcut"/>.</summary>
    /// <param name="shortcut">The shortcut to look up.</param>
    /// <param name="command">The command, or <see cref="KumikoKeyCommand.None"/> when it is not bound.</param>
    /// <returns>Whether the shortcut is bound (to any command, <see cref="KumikoKeyCommand.None"/> included).</returns>
    public bool TryGetCommand(KumikoShortcut shortcut, out KumikoKeyCommand command) =>
        _map.TryGetValue(shortcut, out command);

    /// <summary>The number of bound shortcuts.</summary>
    public int Count => _map.Count;

    /// <summary>Every binding, in no particular order. Do not change the table while enumerating it.</summary>
    public IEnumerable<KeyValuePair<KumikoShortcut, KumikoKeyCommand>> Bindings => _map;

    /// <summary>Looks up the command for a key event without allocating.</summary>
    internal bool TryGetCommandFor(KumikoKeyEventArgs e, out KumikoKeyCommand command) =>
        _map.TryGetValue(new KumikoShortcut(e.Key, e.Modifiers), out command);
}
