namespace KumikoUI.Core.Models;

/// <summary>Whether and how a cell flashes when its value changes while it is on screen (#399).</summary>
public enum KumikoValueFlashMode
{
    /// <summary>No flash. The default.</summary>
    None,

    /// <summary>The cell flashes with <see cref="KumikoStyle.ValueFlashColor"/> on any change of its value.</summary>
    Changed,

    /// <summary>
    /// A number flashes with <see cref="KumikoStyle.ValueFlashUpColor"/> when it rose and
    /// <see cref="KumikoStyle.ValueFlashDownColor"/> when it fell; other values flash as with <see cref="Changed"/>.
    /// </summary>
    UpDown
}
