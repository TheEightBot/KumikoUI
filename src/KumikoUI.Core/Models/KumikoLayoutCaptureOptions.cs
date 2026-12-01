namespace KumikoUI.Core.Models;

/// <summary>
/// Which parts of the grid a <see cref="KumikoLayoutState"/> is captured from and applied to, and how items are named
/// in a saved layout. Pass it to <see cref="KumikoLayoutState.Capture(KumikoSource, KumikoLayoutCaptureOptions?)"/>
/// and <see cref="KumikoLayoutState.ApplyTo(KumikoSource, KumikoLayoutCaptureOptions?)"/>, or to the hosts'
/// <c>GetLayoutState</c> and <c>ApplyLayoutState</c>. Without options only <see cref="KumikoLayoutParts.Default"/> is used,
/// which is what a layout held before version 2.
/// </summary>
public sealed class KumikoLayoutCaptureOptions
{
    /// <summary>
    /// The parts to capture and to apply. A part the layout does not hold (it is null) is never applied, whatever this
    /// says. Default: <see cref="KumikoLayoutParts.Default"/>.
    /// </summary>
    public KumikoLayoutParts Parts { get; set; } = KumikoLayoutParts.Default;

    /// <summary>
    /// Names an item in the saved layout: a stable identifier such as a database key, never the same for two items.
    /// Selection and the first visible item are saved and restored by these names, because the items themselves
    /// do not survive a restart. Return null for an item that cannot be named; it is left out. Without a selector the
    /// <see cref="KumikoLayoutParts.Selection"/> part is skipped (with one trace warning), and the scroll part keeps
    /// only its offsets.
    /// </summary>
    public Func<object, string?>? ItemKeySelector { get; set; }
}
