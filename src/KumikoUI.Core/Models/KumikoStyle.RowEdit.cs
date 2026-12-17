using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

// The row being edited as a whole (#351).
public sealed partial class KumikoStyle
{
    /// <summary>
    /// The color of the bar at the leading edge of the row that is being edited as a whole
    /// (<see cref="Editing.KumikoEditCommitUnit.Row"/>); null uses <see cref="AccentColor"/>. Set it to
    /// <see cref="KumikoColor.Transparent"/> for no bar.
    /// </summary>
    public KumikoColor? EditingRowIndicatorColor { get; set => Set(ref field, value); }
}
