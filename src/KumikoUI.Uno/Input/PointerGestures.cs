using KumikoUI.Core.Rendering;
using Windows.UI;

namespace KumikoUI.Uno.Input;

/// <summary>
/// Pure WinUI pointer and color translation used by the Uno host, kept free of any live UI so it can be unit tested.
/// Double-tap and long-press detection are shared by every host (<c>KumikoTapTracker</c>, <c>KumikoLongPressTracker</c>).
/// </summary>
internal static class PointerGestures
{
    /// <summary>WinUI pointer timestamps are in microseconds; Core wants milliseconds.</summary>
    internal static long ToMillis(ulong timestampMicroseconds) => (long)(timestampMicroseconds / 1000);

    /// <summary>Converts a WinUI color to a Core color, keeping null as null.</summary>
    internal static KumikoColor? ToKumikoColor(Color? color)
        => color is { } c ? new KumikoColor(c.R, c.G, c.B, c.A) : null;
}
