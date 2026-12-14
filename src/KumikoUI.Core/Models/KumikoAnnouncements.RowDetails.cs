namespace KumikoUI.Core.Models;

/// <summary>The announcements of row details (#341).</summary>
public static partial class KumikoAnnouncements
{
    /// <summary>
    /// The announcement after a row's details opened or closed; when they opened, what the panel says follows
    /// (<see cref="Rendering.IKumikoRowDetailsRenderer.GetAccessibleText"/>).
    /// </summary>
    /// <param name="strings">The text table.</param>
    /// <param name="isExpanded">Whether the details are open now.</param>
    /// <param name="panelText">The text of the panel, or <c>null</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string RowDetailsChanged(KumikoStrings strings, bool isExpanded, string? panelText = null)
    {
        ArgumentNullException.ThrowIfNull(strings);
        if (!isExpanded) return strings.AnnounceRowDetailsCollapsed;
        return string.IsNullOrEmpty(panelText) ? strings.AnnounceRowDetailsExpanded : $"{strings.AnnounceRowDetailsExpanded}. {panelText}";
    }

    /// <summary>
    /// The accessible hint of a grid: <see cref="GridHint"/>, and how to open details when the keyboard can
    /// (<see cref="KumikoRowDetailsTriggers.Toggle"/>).
    /// </summary>
    /// <param name="gridHint">The hint about the size and the current cell.</param>
    /// <param name="source">The grid's source.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
    public static string WithRowDetailsHint(string gridHint, KumikoSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.RowDetailsOrNull is { IsEnabled: true } details && (details.Triggers & KumikoRowDetailsTriggers.Toggle) != 0
            ? $"{gridHint}. {source.Strings.AccessibleRowDetailsHint}"
            : gridHint;
    }

    /// <summary>What a <see cref="KumikoRowDetailsColumn"/>'s cell is called when the current cell moves to it.</summary>
    /// <param name="strings">The text table.</param>
    /// <param name="isExpanded">Whether the row's details are open.</param>
    /// <exception cref="ArgumentNullException"><paramref name="strings"/> is <c>null</c>.</exception>
    public static string RowDetailsToggle(KumikoStrings strings, bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(strings);
        return isExpanded ? strings.CollapseRowDetails : strings.ExpandRowDetails;
    }
}
