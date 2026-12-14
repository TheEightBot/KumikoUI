using KumikoUI.Core.Models;

namespace KumikoUI.Core.Components;

/// <summary>
/// Builds the column menu entries for choosing a column's summary aggregates at runtime (#407). An app adds them to
/// the grid's column menu from the <c>ColumnMenuOpening</c> event (<see cref="KumikoColumnMenuOpeningEventArgs"/>):
/// <code>
/// grid.ColumnMenuOpening += (_, e) =&gt;
/// {
///     foreach (var item in KumikoSummaryMenu.CreateItems(source, e.Column)) e.Items.Add(item);
/// };
/// </code>
/// Choosing an entry calls <see cref="KumikoSource.SetColumnSummary"/> (or <see cref="KumikoSource.ClearColumnSummaries"/>),
/// which adds or removes the aggregate in the editable summary row and shows the result at once.
/// </summary>
public static class KumikoSummaryMenu
{
    /// <summary>The <see cref="DrawnMenuItem.Key"/> of the caption entry ("Summaries").</summary>
    public const string CaptionKey = "Summaries";

    /// <summary>The <see cref="DrawnMenuItem.Key"/> of the entry that removes all of the column's aggregates.</summary>
    public const string NoneKey = "SummaryNone";

    /// <summary>The prefix of the key of an aggregate's entry; the key is the prefix followed by the <see cref="SummaryType"/> name ("Summary.Average").</summary>
    public const string KeyPrefix = "Summary.";

    /// <summary>The <see cref="DrawnMenuItem.Key"/> of the entry for <paramref name="type"/>.</summary>
    /// <param name="type">The aggregate.</param>
    /// <returns>The key, for example "Summary.Average".</returns>
    public static string KeyFor(SummaryType type) => KeyPrefix + type;

    /// <summary>
    /// Creates the entries for <paramref name="column"/>: a separator, a disabled caption (<see cref="KumikoStrings.SummaryMenu"/>),
    /// one checked or unchecked entry for each aggregate the column offers (<see cref="KumikoColumn.EffectiveAllowedSummaries"/>,
    /// labeled with the <see cref="KumikoStrings"/> summary label without its trailing colon), and a None entry
    /// (<see cref="KumikoStrings.SummaryNone"/>) that is enabled while the column has an aggregate. The entries read
    /// the source's state now, so create them each time a menu opens.
    /// </summary>
    /// <param name="source">The grid's data source.</param>
    /// <param name="column">The column the menu is for.</param>
    /// <returns>The entries; empty when the column offers no aggregate (no property name, or none allowed).</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static IReadOnlyList<DrawnMenuItem> CreateItems(KumikoSource source, KumikoColumn column)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(column);

        var allowed = column.EffectiveAllowedSummaries;
        var items = new List<DrawnMenuItem>();
        if (allowed == KumikoSummaryTypes.None) return items;

        var strings = source.Strings;
        items.Add(DrawnMenuItem.Separator());
        items.Add(new DrawnMenuItem(CaptionKey, strings.SummaryMenu) { IsEnabled = false });
        foreach (var type in KumikoSummaryTypesExtensions.MenuOrder)
        {
            if ((allowed & type.ToFlag()) == 0) continue;
            var captured = type;
            bool has = source.HasColumnSummary(column, type);
            items.Add(new DrawnMenuItem(KeyFor(type), LabelText(strings, type),
                () => source.SetColumnSummary(column, captured, !source.HasColumnSummary(column, captured)))
            {
                IsChecked = has,
            });
        }
        items.Add(new DrawnMenuItem(NoneKey, strings.SummaryNone, () => source.ClearColumnSummaries(column))
        {
            IsEnabled = source.GetColumnSummaries(column).Count > 0,
        });
        return items;
    }

    private static string LabelText(KumikoStrings strings, SummaryType type) => strings.SummaryLabel(type).TrimEnd(' ', ':', '\u00A0');
}
