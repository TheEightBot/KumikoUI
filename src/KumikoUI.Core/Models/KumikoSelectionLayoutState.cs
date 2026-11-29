namespace KumikoUI.Core.Models;

/// <summary>
/// The selected items and the current cell of a <see cref="KumikoLayoutState"/>, named by
/// <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>.
/// </summary>
public sealed class KumikoSelectionLayoutState
{
    /// <summary>The keys of the selected items, in row order.</summary>
    public List<string> SelectedKeys { get; set; } = new();

    /// <summary>The key of the item the current cell is on, or null when there is no current cell.</summary>
    public string? CurrentKey { get; set; }

    /// <summary>
    /// The name of the current cell's column (<see cref="KumikoColumn.Key"/>, else <see cref="KumikoColumn.PropertyName"/>),
    /// or null.
    /// </summary>
    public string? CurrentColumnKey { get; set; }
}
