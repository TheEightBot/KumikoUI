namespace KumikoUI.Core.Models;

/// <summary>Which step of the automatic layout save and restore failed (<see cref="KumikoLayoutStateErrorEventArgs"/>).</summary>
public enum KumikoLayoutStateOperation
{
    /// <summary>The store failed to read the saved layout (<see cref="IKumikoLayoutStore.LoadAsync"/>).</summary>
    Load,

    /// <summary>The saved text is not a layout (corrupt or foreign JSON), or applying it failed. The grid keeps its layout.</summary>
    Restore,

    /// <summary>Capturing the layout or the store failed to write it (<see cref="IKumikoLayoutStore.SaveAsync"/>).</summary>
    Save,
}
