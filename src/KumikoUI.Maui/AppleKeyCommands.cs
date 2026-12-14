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
}
