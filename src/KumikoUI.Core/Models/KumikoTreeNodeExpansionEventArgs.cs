using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Models;

/// <summary>Event data of a tree grid row that was expanded or collapsed.</summary>
[Experimental("KUMIKOEXP002", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public class KumikoTreeNodeEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="item">The data item of the row.</param>
    /// <param name="level">The depth of the row: 0 for a root.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public KumikoTreeNodeEventArgs(object item, int level)
    {
        ArgumentNullException.ThrowIfNull(item);
        Item = item;
        Level = level;
    }

    /// <summary>The data item of the row.</summary>
    public object Item { get; }

    /// <summary>The depth of the row: 0 for a root, 1 for its children, and so on.</summary>
    public int Level { get; }
}

/// <summary>Event data of a tree grid row that is about to expand or collapse. Set <see cref="Cancel"/> to keep it as it is.</summary>
[Experimental("KUMIKOEXP002", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoTreeNodeCancelEventArgs : KumikoTreeNodeEventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="item">The data item of the row.</param>
    /// <param name="level">The depth of the row: 0 for a root.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public KumikoTreeNodeCancelEventArgs(object item, int level) : base(item, level)
    {
    }

    /// <summary>Set to true to leave the row as it is.</summary>
    public bool Cancel { get; set; }
}
