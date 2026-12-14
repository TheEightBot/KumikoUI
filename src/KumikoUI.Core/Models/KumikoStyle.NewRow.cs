using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

// The new-item row (#348).
public sealed partial class KumikoStyle
{
    /// <summary>The background of the new-item row (<see cref="KumikoSource.NewRowPosition"/>); null uses <see cref="BackgroundColor"/>.</summary>
    public KumikoColor? NewRowBackgroundColor { get; set => Set(ref field, value); }

    /// <summary>
    /// The color of the new-item row's text (<see cref="KumikoStrings.NewRowPlaceholder"/>); null uses
    /// <see cref="EmptyViewTextColor"/>. The cells of an item being added are drawn as other cells are.
    /// </summary>
    public KumikoColor? NewRowTextColor { get; set => Set(ref field, value); }
}
