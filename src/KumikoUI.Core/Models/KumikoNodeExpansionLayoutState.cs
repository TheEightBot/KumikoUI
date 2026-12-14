using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Models;

/// <summary>
/// Which nodes of a tree grid are expanded, in a <see cref="KumikoLayoutState"/> (#468). Nodes are named by
/// <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>, so the state survives a restart, a sort and a move to
/// another parent.
/// </summary>
[Experimental("KUMIKOEXP002", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed class KumikoNodeExpansionLayoutState
{
    /// <summary>Whether a node that <see cref="Keys"/> does not name is expanded.</summary>
    public bool IsExpandedByDefault { get; set; }

    /// <summary>
    /// The keys of the items whose node is in the other state: the expanded ones when
    /// <see cref="IsExpandedByDefault"/> is false, the collapsed ones when it is true. A key no item has is ignored.
    /// </summary>
    public List<string> Keys { get; set; } = new();
}
