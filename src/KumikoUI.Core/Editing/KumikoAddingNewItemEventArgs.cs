namespace KumikoUI.Core.Editing;

/// <summary>Event data for <see cref="EditSession.AddingNewItem"/>: supplies the item the new-item row edits.</summary>
public sealed class KumikoAddingNewItemEventArgs : EventArgs
{
    /// <summary>
    /// The new item, with its initial values. Do not add it to the collection: the grid does when the row commits. When
    /// it stays null the grid creates one with the parameterless constructor of the collection's item type, which needs
    /// reflection (<see cref="Data.KumikoAccessorRegistry.IsReflectionPropertyAccessSupported"/>); without either nothing
    /// is added.
    /// </summary>
    public object? NewItem { get; set; }

    /// <summary>Set to true to add nothing.</summary>
    public bool Cancel { get; set; }
}
