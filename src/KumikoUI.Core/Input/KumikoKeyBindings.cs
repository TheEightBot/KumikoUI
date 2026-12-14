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
/// Bindings apply while no cell is being edited, except <see cref="KumikoKeyCommand.CommitRow"/>,
/// <see cref="KumikoKeyCommand.ClearFilters"/>, <see cref="KumikoKeyCommand.FocusFilterRow"/> and the paging commands, which
/// also work during an edit when bound with Control, Alt or Meta. The editor's own keys (caret movement, Enter, Escape and
/// Tab during an edit) are not remappable; use <see cref="KumikoInputController.PreviewKeyDown"/> to intercept them.
/// Removing the navigation keys can make the grid unusable without a pointer, and screen-reader announcements do
/// not change with a remap. Control stands for the platform's command key as
/// <see cref="KumikoShortcut"/> does, but a lookup is by the modifiers the host reports, so on Apple keyboards bind
/// <see cref="InputModifiers.Meta"/> where the default table does (Command+C).
/// </para>
/// <para>
/// The new-item row, the filter row, the column headers and the grouping panel's chips have keys of their own while they
/// have the focus. They go by the same table: a key bound to <see cref="KumikoKeyCommand.MoveDown"/> is Down there too.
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
    /// The grid's built-in table. Every call returns a new, independent table. It behaves exactly as the grid did before
    /// keys could be remapped, and holds the shortcuts of the features that are off by default (undo, row edits, cell
    /// selection, paging, …), which do what the key did before while their feature is off.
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
        AddFeatureKeys(table);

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

    /// <summary>
    /// The shortcuts of the features that are off by default. Where one of them is off its command does what the key did
    /// before (<see cref="KumikoKeyCommand.MoveFirstRow"/> is then <see cref="KumikoKeyCommand.MoveUp"/>), so these
    /// bindings change nothing for a grid that uses none of them.
    /// </summary>
    private static void AddFeatureKeys(KumikoKeyBindings table)
    {
        const InputModifiers none = InputModifiers.None, shift = InputModifiers.Shift, alt = InputModifiers.Alt;
        foreach (var command in new[] { InputModifiers.Control, InputModifiers.Meta, InputModifiers.Control | InputModifiers.Meta })
        {
            foreach (var withAlt in new[] { none, alt })
            {
                table.Add(KumikoKey.Z, command | withAlt, KumikoKeyCommand.Undo);
                table.Add(KumikoKey.Z, command | withAlt | shift, KumikoKeyCommand.Redo);
                table.Add(KumikoKey.Y, command | withAlt, KumikoKeyCommand.Redo);
                table.Add(KumikoKey.Y, command | withAlt | shift, KumikoKeyCommand.Redo);
                table.Add(KumikoKey.Enter, command | withAlt, KumikoKeyCommand.CommitRow);
                table.Add(KumikoKey.Enter, command | withAlt | shift, KumikoKeyCommand.CommitRow);
            }
            table.Add(KumikoKey.L, command | shift, KumikoKeyCommand.ClearFilters);
            table.Add(KumikoKey.F, command | shift, KumikoKeyCommand.FocusFilterRow);

            table.Add(KumikoKey.Up, command, KumikoKeyCommand.MoveFirstRow);
            table.Add(KumikoKey.Down, command, KumikoKeyCommand.MoveLastRow);
            table.Add(KumikoKey.Left, command, KumikoKeyCommand.MoveFirstColumn);
            table.Add(KumikoKey.Right, command, KumikoKeyCommand.MoveLastColumn);
            table.Add(KumikoKey.Up, command | shift, KumikoKeyCommand.ExtendFirstRow);
            table.Add(KumikoKey.Down, command | shift, KumikoKeyCommand.ExtendLastRow);
            table.Add(KumikoKey.Left, command | shift, KumikoKeyCommand.ExtendFirstColumn);
            table.Add(KumikoKey.Right, command | shift, KumikoKeyCommand.ExtendLastColumn);

            table.Add(KumikoKey.Down, command | alt, KumikoKeyCommand.ExpandAllRowDetails);
            table.Add(KumikoKey.Up, command | alt, KumikoKeyCommand.CollapseAllRowDetails);
            table.Add(KumikoKey.PageDown, command, KumikoKeyCommand.NextPage);
            table.Add(KumikoKey.PageUp, command, KumikoKeyCommand.PreviousPage);
            if ((command & InputModifiers.Control) == 0) continue;
            table.Add(KumikoKey.Space, command, KumikoKeyCommand.SelectColumns);
            table.Add(KumikoKey.Space, command | shift, KumikoKeyCommand.SelectColumns);
        }
        table.Add(KumikoKey.A, InputModifiers.Meta, KumikoKeyCommand.SelectAllCells);
        table.Add(KumikoKey.A, InputModifiers.Meta | shift, KumikoKeyCommand.SelectAllCells);
        table.Add(KumikoKey.Space, shift, KumikoKeyCommand.SelectRows);
        table.Add(KumikoKey.Space, InputModifiers.Meta | shift, KumikoKeyCommand.SelectRows);
        table.Add(KumikoKey.Down, alt, KumikoKeyCommand.ExpandRowDetails);
        table.Add(KumikoKey.Up, alt, KumikoKeyCommand.CollapseRowDetails);
        table.Add(KumikoKey.Home, alt, KumikoKeyCommand.FirstPage);
        table.Add(KumikoKey.End, alt, KumikoKeyCommand.LastPage);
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

    /// <summary>
    /// What a command is where its feature is off or does not apply; itself for a command that always applies. The ones that
    /// are then no command at all (undo, the filters) are returned as they are.
    /// </summary>
    internal static KumikoKeyCommand WithoutFeature(KumikoKeyCommand command) => command switch
    {
        KumikoKeyCommand.CommitRow => KumikoKeyCommand.Activate,
        KumikoKeyCommand.MoveFirstRow or KumikoKeyCommand.CollapseRowDetails or KumikoKeyCommand.CollapseAllRowDetails => KumikoKeyCommand.MoveUp,
        KumikoKeyCommand.MoveLastRow or KumikoKeyCommand.ExpandRowDetails or KumikoKeyCommand.ExpandAllRowDetails => KumikoKeyCommand.MoveDown,
        KumikoKeyCommand.MoveFirstColumn => KumikoKeyCommand.MoveLeft,
        KumikoKeyCommand.MoveLastColumn => KumikoKeyCommand.MoveRight,
        KumikoKeyCommand.ExtendFirstRow => KumikoKeyCommand.ExtendUp,
        KumikoKeyCommand.ExtendLastRow => KumikoKeyCommand.ExtendDown,
        KumikoKeyCommand.ExtendFirstColumn => KumikoKeyCommand.ExtendLeft,
        KumikoKeyCommand.ExtendLastColumn => KumikoKeyCommand.ExtendRight,
        KumikoKeyCommand.SelectColumns or KumikoKeyCommand.SelectRows => KumikoKeyCommand.ToggleSelection,
        KumikoKeyCommand.NextPage => KumikoKeyCommand.MovePageDown,
        KumikoKeyCommand.PreviousPage => KumikoKeyCommand.MovePageUp,
        KumikoKeyCommand.FirstPage => KumikoKeyCommand.MoveRowStart,
        KumikoKeyCommand.LastPage => KumikoKeyCommand.MoveRowEnd,
        _ => command,
    };

    /// <summary>
    /// The key that <paramref name="e"/> stands for in the parts of the grid with keys of their own (the new-item row, the
    /// filter row, the column headers): the arrow, Enter, Escape … whose command it is bound to, so a remapped key works
    /// there too, and <see cref="KumikoKey.None"/> for such a key that was unbound.
    /// </summary>
    internal KumikoKey KeyFor(KumikoKeyEventArgs e)
    {
        bool isNavigation = e.Key is >= KumikoKey.Up and <= KumikoKey.Space or KumikoKey.F2 or KumikoKey.ContextMenu;
        if (!TryGetCommandFor(e, out var command)) return isNavigation ? KumikoKey.None : e.Key;
        return command switch
        {
            KumikoKeyCommand.MoveUp or KumikoKeyCommand.ExtendUp => KumikoKey.Up,
            KumikoKeyCommand.MoveDown or KumikoKeyCommand.ExtendDown => KumikoKey.Down,
            KumikoKeyCommand.MoveLeft or KumikoKeyCommand.ExtendLeft => KumikoKey.Left,
            KumikoKeyCommand.MoveRight or KumikoKeyCommand.ExtendRight => KumikoKey.Right,
            KumikoKeyCommand.MovePageUp or KumikoKeyCommand.ExtendPageUp => KumikoKey.PageUp,
            KumikoKeyCommand.MovePageDown or KumikoKeyCommand.ExtendPageDown => KumikoKey.PageDown,
            KumikoKeyCommand.MoveRowStart or KumikoKeyCommand.ExtendRowStart or
                KumikoKeyCommand.MoveFirstCell or KumikoKeyCommand.ExtendFirstCell => KumikoKey.Home,
            KumikoKeyCommand.MoveRowEnd or KumikoKeyCommand.ExtendRowEnd or
                KumikoKeyCommand.MoveLastCell or KumikoKeyCommand.ExtendLastCell => KumikoKey.End,
            KumikoKeyCommand.Activate => KumikoKey.Enter,
            KumikoKeyCommand.BeginEdit => KumikoKey.F2,
            KumikoKeyCommand.ClearSelection => KumikoKey.Escape,
            KumikoKeyCommand.NextTabStop or KumikoKeyCommand.PreviousTabStop => KumikoKey.Tab,
            KumikoKeyCommand.ToggleSelection => KumikoKey.Space,
            KumikoKeyCommand.OpenContextMenu => KumikoKey.ContextMenu,
            _ => e.Key,
        };
    }

    /// <summary>Looks up the command for a key event without allocating.</summary>
    internal bool TryGetCommandFor(KumikoKeyEventArgs e, out KumikoKeyCommand command) =>
        _map.TryGetValue(new KumikoShortcut(e.Key, e.Modifiers), out command);
}
