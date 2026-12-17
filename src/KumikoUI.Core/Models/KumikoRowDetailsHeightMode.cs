namespace KumikoUI.Core.Models;

/// <summary>How tall the details panels of rows are (<see cref="KumikoRowDetails.HeightMode"/>).</summary>
public enum KumikoRowDetailsHeightMode
{
    /// <summary>Every panel is <see cref="KumikoRowDetails.Height"/> tall. The default, and the cheapest.</summary>
    Fixed,

    /// <summary>
    /// The renderer measures each panel at its width (<see cref="Rendering.IKumikoRowDetailsRenderer.Measure"/>), within
    /// <see cref="KumikoRowDetails.MinHeight"/> and <see cref="KumikoRowDetails.MaxHeight"/>.
    /// </summary>
    Auto
}
