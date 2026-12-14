using KumikoUI.Core.Input;

namespace KumikoUI.Hosting.Tests;

/// <summary>A physical key, named once for every host; each host's test maps it to its platform's key code.</summary>
public enum HostKey
{
    /// <summary>Up arrow.</summary>
    Up,
    /// <summary>Down arrow.</summary>
    Down,
    /// <summary>Left arrow.</summary>
    Left,
    /// <summary>Right arrow.</summary>
    Right,
    /// <summary>Home.</summary>
    Home,
    /// <summary>End.</summary>
    End,
    /// <summary>Page Up.</summary>
    PageUp,
    /// <summary>Page Down.</summary>
    PageDown,
    /// <summary>Tab.</summary>
    Tab,
    /// <summary>Enter.</summary>
    Enter,
    /// <summary>Escape.</summary>
    Escape,
    /// <summary>Space bar.</summary>
    Space,
    /// <summary>Forward delete.</summary>
    Delete,
    /// <summary>Backspace.</summary>
    Backspace,
    /// <summary>F2.</summary>
    F2,
    /// <summary>F10.</summary>
    F10,
    /// <summary>The Menu (Application) key.</summary>
    Menu,
    /// <summary>The letter A.</summary>
    A,
    /// <summary>The letter C.</summary>
    C,
    /// <summary>The letter F.</summary>
    F,
    /// <summary>The letter V.</summary>
    V,
    /// <summary>The letter X.</summary>
    X,
    /// <summary>The letter Y.</summary>
    Y,
    /// <summary>The letter Z.</summary>
    Z,
    /// <summary>The letter D (a letter that has no grid shortcut: bindable, #342).</summary>
    D,
    /// <summary>The letter W.</summary>
    W,
    /// <summary>The digit 1 on the main row.</summary>
    Digit1,
    /// <summary>The digit 0 on the main row.</summary>
    Digit0,
    /// <summary>F1.</summary>
    F1,
    /// <summary>F5.</summary>
    F5,
    /// <summary>F12.</summary>
    F12,
}

/// <summary>
/// The key mapping every host must agree on (#450): a physical key with modifiers, and the <see cref="KumikoKey"/>
/// Core receives. Each host's test project maps <see cref="HostKey"/> to its platform's key codes and runs the whole
/// table against its own mapping, so a key added to one host and forgotten in another fails a test.
/// </summary>
/// <remarks>
/// A letter is a key only as a shortcut (Ctrl, or Command on Apple keyboards); without one it is text and arrives
/// through the host's text input, which the hosts handle differently, so the table holds letters with Ctrl only.
/// </remarks>
public static class KeyMappingTable
{
    /// <summary>The rows: key, modifiers, the Core key expected.</summary>
    public static TheoryData<HostKey, InputModifiers, KumikoKey> Rows => new()
    {
        { HostKey.Up, InputModifiers.None, KumikoKey.Up },
        { HostKey.Down, InputModifiers.None, KumikoKey.Down },
        { HostKey.Left, InputModifiers.None, KumikoKey.Left },
        { HostKey.Right, InputModifiers.None, KumikoKey.Right },
        { HostKey.Up, InputModifiers.Shift, KumikoKey.Up },
        { HostKey.Home, InputModifiers.None, KumikoKey.Home },
        { HostKey.End, InputModifiers.None, KumikoKey.End },
        { HostKey.PageUp, InputModifiers.None, KumikoKey.PageUp },
        { HostKey.PageDown, InputModifiers.None, KumikoKey.PageDown },
        { HostKey.Tab, InputModifiers.None, KumikoKey.Tab },
        { HostKey.Tab, InputModifiers.Shift, KumikoKey.Tab },
        { HostKey.Enter, InputModifiers.None, KumikoKey.Enter },
        { HostKey.Escape, InputModifiers.None, KumikoKey.Escape },
        { HostKey.Space, InputModifiers.None, KumikoKey.Space },
        { HostKey.Delete, InputModifiers.None, KumikoKey.Delete },
        { HostKey.Backspace, InputModifiers.None, KumikoKey.Backspace },
        { HostKey.F2, InputModifiers.None, KumikoKey.F2 },
        { HostKey.Menu, InputModifiers.None, KumikoKey.ContextMenu },
        { HostKey.F10, InputModifiers.Shift, KumikoKey.ContextMenu },
        { HostKey.F10, InputModifiers.None, KumikoKey.F10 },
        { HostKey.A, InputModifiers.Control, KumikoKey.A },
        { HostKey.C, InputModifiers.Control, KumikoKey.C },
        { HostKey.F, InputModifiers.Control, KumikoKey.F },
        { HostKey.V, InputModifiers.Control, KumikoKey.V },
        { HostKey.X, InputModifiers.Control, KumikoKey.X },
        { HostKey.Y, InputModifiers.Control, KumikoKey.Y },
        { HostKey.Z, InputModifiers.Control, KumikoKey.Z },
        // ── Keys for key bindings (#342): letters and digits as shortcuts, function keys always ──
        { HostKey.D, InputModifiers.Control, KumikoKey.D },
        { HostKey.W, InputModifiers.Control, KumikoKey.W },
        { HostKey.Digit0, InputModifiers.Control, KumikoKey.Digit0 },
        { HostKey.Digit1, InputModifiers.Control, KumikoKey.Digit1 },
        { HostKey.F1, InputModifiers.None, KumikoKey.F1 },
        { HostKey.F5, InputModifiers.Shift, KumikoKey.F5 },
        { HostKey.F12, InputModifiers.None, KumikoKey.F12 },
    };
}
