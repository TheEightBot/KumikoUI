using KumikoUI.Core.Input;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Optional haptic feedback (#101): a short vibration when a finger picks up or drops a row or column header and on
/// a long press, from Core's <see cref="KumikoInputController.HapticFeedbackRequested"/>. Off by default
/// (<see cref="EnableHaptics"/>).
/// </summary>
/// <remarks>
/// The iOS head uses <c>UIImpactFeedbackGenerator</c> (medium for a pick-up or a long press, light for a drop); the
/// Android head asks the activity's window for <c>PerformHapticFeedback</c>, which follows the system's touch feedback
/// setting and needs no permission. The desktop, WebAssembly and Windows heads have no haptics to give.
/// </remarks>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="EnableHaptics"/> dependency property.</summary>
    public static readonly DependencyProperty EnableHapticsProperty =
        DependencyProperty.Register(nameof(EnableHaptics), typeof(bool), typeof(KumikoDataGrid), new PropertyMetadata(false));

    /// <summary>
    /// Gets or sets whether the grid gives a short vibration when a finger picks up or drops a row or a column header,
    /// and on a long press that opens a context menu or an editor. iOS and Android heads only. Default: false.
    /// </summary>
    public bool EnableHaptics
    {
        get => (bool)GetValue(EnableHapticsProperty);
        set => SetValue(EnableHapticsProperty, value);
    }
}
