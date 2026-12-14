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

    // ── Filter panel (#374) ──
    /// <summary>L key (Ctrl/Cmd+Shift+L clears every filter while the filter panel is shown).</summary>
    L,
}
