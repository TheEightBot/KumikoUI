namespace KumikoUI.Core.Models;

/// <summary>
/// Whether one group is expanded, in a <see cref="KumikoLayoutState"/>. A group is named by the keys of the groups
/// around it, outermost first, so groups with the same text but different keys stay apart.
/// </summary>
public sealed class KumikoGroupExpansionLayoutState
{
    /// <summary>The group's property and key at each level, outermost first.</summary>
    public List<KumikoGroupKeyLayoutState> Path { get; set; } = new();

    /// <summary>Whether the group is expanded.</summary>
    public bool IsExpanded { get; set; }
}
