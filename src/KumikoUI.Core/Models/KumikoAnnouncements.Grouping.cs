namespace KumikoUI.Core.Models;

// Announcements of grouping by the user (#347).
public static partial class KumikoAnnouncements
{
    /// <summary>The announcement after the user grouped by a column, or moved its level; <paramref name="level"/> counts from 0.</summary>
    internal static string GroupedBy(KumikoStrings strings, string name, int level) =>
        Format(strings.AnnounceGroupedBy, name, level + 1);

    /// <summary>The announcement after the user removed a grouping level.</summary>
    internal static string GroupRemoved(KumikoStrings strings, string name) => Format(strings.AnnounceGroupRemoved, name);
}
