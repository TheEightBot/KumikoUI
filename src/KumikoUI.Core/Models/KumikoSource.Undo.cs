namespace KumikoUI.Core.Models;

// What undo and redo (#363) need of the source.
public sealed partial class KumikoSource
{
    /// <summary>
    /// Raised when the items an undo history refers to are gone or may hold anything: other items are bound, the collection
    /// raised a reset, or the source was detached or disposed.
    /// </summary>
    internal event Action? ItemsForgotten;

    /// <summary>The ones of <paramref name="wanted"/> that are in the bound collection, by reference, in one scan of it.</summary>
    internal HashSet<object> FindSourceItems(IEnumerable<object> wanted)
    {
        var missing = new HashSet<object>(wanted, ReferenceEqualityComparer.Instance);
        var found = new HashSet<object>(ReferenceEqualityComparer.Instance);
        if (IsRemoteActive || IsVirtualActive)
        {
            // Reading the list would request every page: only the rows that are loaded can be told
            found.UnionWith(missing.Where(item => IndexOfItem(item) >= 0));
            return found;
        }
        for (int i = 0; i < _sourceItems.Count && missing.Count > 0; i++)
        {
            if (_sourceItems[i] is { } item && missing.Remove(item)) found.Add(item);
        }
        return found;
    }
}
