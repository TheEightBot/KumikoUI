using KumikoUI.Core.Input;

namespace KumikoUI.Maui;

/// <summary>
/// Which shortcuts <c>KeyInputResponder</c> claims from UIKit as key commands on Apple platforms; every other shortcut
/// arrives as a key press. A shortcut is one or the other, so it reaches the grid once. Command is reported as
/// <see cref="InputModifiers.Control"/>. Kept apart from UIKit so it can be tested.
/// </summary>
internal static class AppleKeyCommands
{
    private const InputModifiers Command = InputModifiers.Control, Shift = InputModifiers.Shift, Option = InputModifiers.Alt;

    /// <summary>
    /// The letters pressed with Command that the Edit menu has too (and redo's Shift+Z): UIKit gives them to the menu or to
    /// the key command, never to a key press.
    /// </summary>
    public static readonly (KumikoKey Key, InputModifiers Modifiers)[] EditingLetters =
    {
        (KumikoKey.A, Command), (KumikoKey.C, Command), (KumikoKey.X, Command), (KumikoKey.V, Command),
        (KumikoKey.Z, Command), (KumikoKey.Y, Command), (KumikoKey.Z, Command | Shift),
    };

    /// <summary>
    /// The arrows with Command or Option that mean something to the grid: the column headers, the edges of the cells and the
    /// details panels. The text system would move its caret with them, so they are claimed while the grid uses one of these.
    /// </summary>
    public static readonly (KumikoKey Key, InputModifiers Modifiers)[] Arrows =
    {
        (KumikoKey.Up, Command), (KumikoKey.Down, Command), (KumikoKey.Left, Command), (KumikoKey.Right, Command),
        (KumikoKey.Up, Command | Shift), (KumikoKey.Down, Command | Shift),
        (KumikoKey.Left, Command | Shift), (KumikoKey.Right, Command | Shift),
        (KumikoKey.Up, Option), (KumikoKey.Down, Option),
        (KumikoKey.Up, Command | Option), (KumikoKey.Down, Command | Option),
    };

    /// <summary>
    /// Whether a key press of a letter is left to its key command. Only the exact combination is: Command+Shift+C, say, is no
    /// key command and arrives as a key press, for an app that binds it.
    /// </summary>
    public static bool IsEditingLetter(KumikoKey key, InputModifiers modifiers) =>
        Array.IndexOf(EditingLetters, (key, modifiers)) >= 0;

    /// <summary>
    /// Whether a key press goes no further than the grid: always for the keys KumikoUI 1.0 took, and for the others (the
    /// function keys, a letter or digit with Command or Control, the menu key) only when the grid or the app's
    /// <c>PreviewKeyDown</c> <paramref name="handled"/> it, so the shortcuts of the app around the grid keep working.
    /// </summary>
    public static bool IsTaken(KumikoKey key, bool handled) => handled || IsNavigationKey(key);

    /// <summary>
    /// The modifiers of a key press. Command is <see cref="InputModifiers.Control"/>, and so is the Control key for the keys
    /// the grid gives up when nothing handles them. With the keys of KumikoUI 1.0 Control makes no difference, as before.
    /// </summary>
    public static InputModifiers Modifiers(KumikoKey key, bool shift, bool command, bool option, bool control) =>
        (shift ? Shift : 0) | (option ? Option : 0) | (command || control && !IsNavigationKey(key) ? Command : 0);

    private static bool IsNavigationKey(KumikoKey key) => key is
        KumikoKey.Left or KumikoKey.Right or KumikoKey.Up or KumikoKey.Down or KumikoKey.Home or KumikoKey.End or
        KumikoKey.PageUp or KumikoKey.PageDown or KumikoKey.Escape or KumikoKey.Delete or KumikoKey.Enter or
        KumikoKey.Tab or KumikoKey.Space or KumikoKey.F2;
}
