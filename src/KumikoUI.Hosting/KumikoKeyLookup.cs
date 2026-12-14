using KumikoUI.Core.Input;

namespace KumikoUI.Hosting;

/// <summary>
/// The <see cref="KumikoKey"/> of a letter, a digit or a function key by its position, so every host maps these keys by one
/// rule (#342) instead of a table per host: a letter and a digit are keys only as shortcuts (with Control or Command held),
/// a function key always.
/// </summary>
internal static class KumikoKeyLookup
{
    private static readonly KumikoKey[] Letters =
    {
        KumikoKey.A, KumikoKey.B, KumikoKey.C, KumikoKey.D, KumikoKey.E, KumikoKey.F, KumikoKey.G, KumikoKey.H,
        KumikoKey.I, KumikoKey.J, KumikoKey.K, KumikoKey.L, KumikoKey.M, KumikoKey.N, KumikoKey.O, KumikoKey.P,
        KumikoKey.Q, KumikoKey.R, KumikoKey.S, KumikoKey.T, KumikoKey.U, KumikoKey.V, KumikoKey.W, KumikoKey.X,
        KumikoKey.Y, KumikoKey.Z,
    };

    private static readonly KumikoKey[] Digits =
    {
        KumikoKey.Digit0, KumikoKey.Digit1, KumikoKey.Digit2, KumikoKey.Digit3, KumikoKey.Digit4,
        KumikoKey.Digit5, KumikoKey.Digit6, KumikoKey.Digit7, KumikoKey.Digit8, KumikoKey.Digit9,
    };

    private static readonly KumikoKey[] Functions =
    {
        KumikoKey.F1, KumikoKey.F2, KumikoKey.F3, KumikoKey.F4, KumikoKey.F5, KumikoKey.F6,
        KumikoKey.F7, KumikoKey.F8, KumikoKey.F9, KumikoKey.F10, KumikoKey.F11, KumikoKey.F12,
    };

    /// <summary>The key of the letter at <paramref name="index"/> (0 is A, 25 is Z); <see cref="KumikoKey.None"/> outside.</summary>
    internal static KumikoKey Letter(int index) => (uint)index < (uint)Letters.Length ? Letters[index] : KumikoKey.None;

    /// <summary>The key of the digit <paramref name="digit"/> (0 to 9); <see cref="KumikoKey.None"/> outside.</summary>
    internal static KumikoKey Digit(int digit) => (uint)digit < (uint)Digits.Length ? Digits[digit] : KumikoKey.None;

    /// <summary>The key of function key F<paramref name="number"/> (1 to 12); <see cref="KumikoKey.None"/> outside.</summary>
    internal static KumikoKey Function(int number) =>
        (uint)(number - 1) < (uint)Functions.Length ? Functions[number - 1] : KumikoKey.None;

    /// <summary>Whether <paramref name="key"/> is a letter or a digit key: typed text unless a shortcut modifier is held.</summary>
    internal static bool IsTextKey(KumikoKey key) =>
        Array.IndexOf(Letters, key) >= 0 || Array.IndexOf(Digits, key) >= 0;
}
