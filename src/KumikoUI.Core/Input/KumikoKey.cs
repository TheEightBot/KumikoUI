namespace KumikoUI.Core.Input;

/// <summary>
/// Common keyboard keys for grid navigation and editing.
/// </summary>
public enum KumikoKey
{
    /// <summary>No key.</summary>
    None,
    // Navigation
    /// <summary>Up arrow key.</summary>
    Up,
    /// <summary>Down arrow key.</summary>
    Down,
    /// <summary>Left arrow key.</summary>
    Left,
    /// <summary>Right arrow key.</summary>
    Right,
    /// <summary>Home key.</summary>
    Home,
    /// <summary>End key.</summary>
    End,
    /// <summary>Page Up key.</summary>
    PageUp,
    /// <summary>Page Down key.</summary>
    PageDown,
    /// <summary>Tab key.</summary>
    Tab,
    // Actions
    /// <summary>Enter/Return key.</summary>
    Enter,
    /// <summary>Escape key.</summary>
    Escape,
    /// <summary>Space bar.</summary>
    Space,
    /// <summary>Delete key.</summary>
    Delete,
    /// <summary>Backspace key.</summary>
    Backspace,
    /// <summary>F2 function key (commonly starts editing).</summary>
    F2,
    // Letters/digits (for type-to-search, text entry)
    /// <summary>A key (select-all shortcut).</summary>
    A,
    /// <summary>C key (copy shortcut).</summary>
    C,
    /// <summary>V key (paste shortcut).</summary>
    V,
    /// <summary>X key (cut shortcut).</summary>
    X,
    /// <summary>Z key (undo shortcut; with Shift, redo).</summary>
    Z,
    /// <summary>Y key (redo shortcut).</summary>
    Y,
    // Generic character input
    /// <summary>Generic character input for text entry.</summary>
    Character,

    // ── Column menu (#319) ──
    /// <summary>
    /// The context-menu key: the Menu (Application) key, or Shift+F10. Opens the column menu of the current column
    /// when it is enabled; a second press closes it.
    /// </summary>
    ContextMenu,

    // ── Grid-wide search (#317) ──
    /// <summary>F key (Ctrl/Cmd+F opens the grid's search panel when it is allowed).</summary>
    F,

    // ── Remappable key bindings (#342) ──
    // Hosts report these keys only as shortcuts (with Control or Command held), except the function keys: a plain letter
    // or digit is typed text and arrives as a character, not as a key.
    /// <summary>B key (a shortcut with Control or Command).</summary>
    B,
    /// <summary>D key (a shortcut with Control or Command).</summary>
    D,
    /// <summary>E key (a shortcut with Control or Command).</summary>
    E,
    /// <summary>G key (a shortcut with Control or Command).</summary>
    G,
    /// <summary>H key (a shortcut with Control or Command).</summary>
    H,
    /// <summary>I key (a shortcut with Control or Command).</summary>
    I,
    /// <summary>J key (a shortcut with Control or Command).</summary>
    J,
    /// <summary>K key (a shortcut with Control or Command).</summary>
    K,
    /// <summary>L key (a shortcut with Control or Command).</summary>
    L,
    /// <summary>M key (a shortcut with Control or Command).</summary>
    M,
    /// <summary>N key (a shortcut with Control or Command).</summary>
    N,
    /// <summary>O key (a shortcut with Control or Command).</summary>
    O,
    /// <summary>P key (a shortcut with Control or Command).</summary>
    P,
    /// <summary>Q key (a shortcut with Control or Command).</summary>
    Q,
    /// <summary>R key (a shortcut with Control or Command).</summary>
    R,
    /// <summary>S key (a shortcut with Control or Command).</summary>
    S,
    /// <summary>T key (a shortcut with Control or Command).</summary>
    T,
    /// <summary>U key (a shortcut with Control or Command).</summary>
    U,
    /// <summary>W key (a shortcut with Control or Command).</summary>
    W,
    /// <summary>Digit 0 key on the main row (a shortcut with Control or Command).</summary>
    Digit0,
    /// <summary>Digit 1 key on the main row (a shortcut with Control or Command).</summary>
    Digit1,
    /// <summary>Digit 2 key on the main row (a shortcut with Control or Command).</summary>
    Digit2,
    /// <summary>Digit 3 key on the main row (a shortcut with Control or Command).</summary>
    Digit3,
    /// <summary>Digit 4 key on the main row (a shortcut with Control or Command).</summary>
    Digit4,
    /// <summary>Digit 5 key on the main row (a shortcut with Control or Command).</summary>
    Digit5,
    /// <summary>Digit 6 key on the main row (a shortcut with Control or Command).</summary>
    Digit6,
    /// <summary>Digit 7 key on the main row (a shortcut with Control or Command).</summary>
    Digit7,
    /// <summary>Digit 8 key on the main row (a shortcut with Control or Command).</summary>
    Digit8,
    /// <summary>Digit 9 key on the main row (a shortcut with Control or Command).</summary>
    Digit9,
    /// <summary>F1 function key.</summary>
    F1,
    /// <summary>F3 function key.</summary>
    F3,
    /// <summary>F4 function key.</summary>
    F4,
    /// <summary>F5 function key.</summary>
    F5,
    /// <summary>F6 function key.</summary>
    F6,
    /// <summary>F7 function key.</summary>
    F7,
    /// <summary>F8 function key.</summary>
    F8,
    /// <summary>F9 function key.</summary>
    F9,
    /// <summary>F10 function key.</summary>
    F10,
    /// <summary>F11 function key.</summary>
    F11,
    /// <summary>F12 function key.</summary>
    F12,
}
