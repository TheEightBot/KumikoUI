using System.Text.Json;

namespace KumikoUI.Core.Models;

/// <summary>
/// A grid's user-adjustable layout: column order, width, visibility and freeze mode, the sort, the column filters,
/// the cross-column filter expression and the grouping, and optionally the expanded groups, selection, scroll
/// position and summary rows. Take one with <see cref="Capture(KumikoSource)"/> (or the hosts'
/// <c>GetLayoutState()</c>), store it with <see cref="ToJson"/>, and put it back with <see cref="FromJson"/> and
/// <see cref="ApplyTo(KumikoSource)"/> (or the hosts' <c>ApplyLayoutState()</c>).
/// </summary>
/// <remarks>
/// <para>
/// Columns are matched by name: <see cref="KumikoColumn.Key"/>, else <see cref="KumikoColumn.PropertyName"/>. A column
/// with neither is not saved. Applying a layout tolerates a different set of columns: a saved column the grid no
/// longer has is ignored, and a column the layout does not mention keeps its position and settings (it is only
/// removed from the sort, which the layout replaces as a whole).
/// </para>
/// <para>
/// Version 2 can also hold which groups are expanded, the selection, the scroll position and the summary rows. They
/// are opt-in: <see cref="KumikoLayoutCaptureOptions.Parts"/> picks them when capturing and when applying, and by
/// default only the columns and the grouping are used, as before. A part that was not captured is null, and applying
/// leaves that part of the grid as it is, so layouts saved by version 1 load unchanged.
/// </para>
/// <para>
/// Not saved: a predicate set with <see cref="KumikoSource.SetFilter"/>, and delegates such as
/// <see cref="GroupDescription.KeySelector"/> or a custom summary aggregate. The JSON is produced by a
/// System.Text.Json source generator, so it works under Native AOT and full trimming.
/// </para>
/// </remarks>
public sealed class KumikoLayoutState
{
    /// <summary>
    /// The first format version, 1. It stays 1, because the value of a shipped constant cannot change; the version
    /// <see cref="Capture(KumikoSource)"/> writes is <see cref="LatestVersion"/>.
    /// </summary>
    [Obsolete("The version that is written is LatestVersion; this constant keeps its 1.0 value, 1.")]
    public const int CurrentVersion = 1;

    /// <summary>
    /// The format version <see cref="Capture(KumikoSource)"/> writes: 2, which adds the expanded groups, selection,
    /// scroll position and summary rows. Newer properties are ignored by older readers, and version 1 layouts load
    /// unchanged.
    /// </summary>
    public const int LatestVersion = 2;

    /// <summary>The format version the layout was saved with. Default: <see cref="LatestVersion"/>.</summary>
    public int Version { get; set; } = LatestVersion;

    /// <summary>
    /// The columns, in <see cref="KumikoSource.Columns"/> order (the on-screen order follows from it and each
    /// column's <see cref="KumikoColumnLayoutState.FreezeMode"/>). Null leaves the columns, sort and filters as they
    /// are when the layout is applied.
    /// </summary>
    public List<KumikoColumnLayoutState>? Columns { get; set; } = new();

    /// <summary>
    /// The grouping, outermost level first. Empty removes the grouping when the layout is applied; null leaves it
    /// as it is.
    /// </summary>
    public List<KumikoGroupLayoutState>? Groups { get; set; } = new();

    /// <summary>
    /// Which groups are expanded or collapsed: every group whose state differs from <see cref="DefaultGroupExpanded"/>,
    /// named by the keys of its path. Null leaves the expansion as it is when the layout is applied; a list (even an
    /// empty one) replaces it. Keys that no longer exist are ignored. Group keys made by a
    /// <see cref="GroupDescription.KeySelector"/> match only when the selector gives the same values.
    /// In a tree grid, which has no groups, it names the nodes instead (#468): a path of one level without a property
    /// name, whose value is the item's <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/> key.
    /// </summary>
    public List<KumikoGroupExpansionLayoutState>? ExpandedGroups { get; set; }

    /// <summary>
    /// Whether groups without their own entry in <see cref="ExpandedGroups"/> are expanded
    /// (<see cref="KumikoSource.DefaultGroupExpanded"/>), or in a tree grid the nodes. Null leaves it as it is.
    /// </summary>
    public bool? DefaultGroupExpanded { get; set; }

    /// <summary>
    /// The selected items and the current cell, named by <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>.
    /// Null leaves the selection as it is.
    /// </summary>
    public KumikoSelectionLayoutState? Selection { get; set; }

    /// <summary>
    /// The scroll position. Null leaves the grid where it is. Put it back with
    /// <see cref="KumikoScrollLayoutState.ApplyTo"/>, or with the hosts' <c>ApplyLayoutState</c>.
    /// </summary>
    public KumikoScrollLayoutState? Scroll { get; set; }

    /// <summary>
    /// The table summary rows. Null leaves them as they are; a list (even an empty one) replaces them. An aggregate of
    /// type <see cref="SummaryType.Custom"/> keeps the function of the grid's row of the same name and is dropped when
    /// there is none.
    /// </summary>
    public List<KumikoSummaryRowLayoutState>? TableSummaryRows { get; set; }

    /// <summary>The group summary rows; see <see cref="TableSummaryRows"/>.</summary>
    public List<KumikoSummaryRowLayoutState>? GroupSummaryRows { get; set; }

    /// <summary>
    /// The cross-column filter expression (<see cref="KumikoSource.FilterExpression"/>, #408). <see cref="Capture(KumikoSource)"/>
    /// writes an empty group when the source has none, which clears the expression when the layout is applied; null
    /// (a layout saved before expressions existed) leaves it as it is. Conditions name their columns by key, so a
    /// condition on a column the grid no longer has is inactive. It is skipped when the rows come from a server without
    /// <see cref="Data.KumikoRemoteCapabilities.FilterExpression"/>.
    /// </summary>
    public KumikoFilterExpressionLayoutState? FilterExpression { get; set; }

    /// <summary>Take the current columns and grouping of <paramref name="source"/> (<see cref="KumikoLayoutParts.Default"/>).</summary>
    /// <param name="source">The data source whose columns and grouping to read.</param>
    /// <returns>A new layout, independent of the source.</returns>
    public static KumikoLayoutState Capture(KumikoSource source) => Capture(source, null, null, null, null);

    /// <summary>
    /// Take the parts of <paramref name="source"/> that <paramref name="options"/> picks and that the source alone
    /// holds: columns, grouping, group expansion and summary rows. Selection and scroll need
    /// <see cref="Capture(KumikoSource, KumikoSelectionModel?, ScrollState?, KumikoStyle?, KumikoLayoutCaptureOptions?)"/>.
    /// </summary>
    /// <param name="source">The data source to read.</param>
    /// <param name="options">The parts to take; null takes <see cref="KumikoLayoutParts.Default"/>.</param>
    /// <returns>A new layout, independent of the source.</returns>
    public static KumikoLayoutState Capture(KumikoSource source, KumikoLayoutCaptureOptions? options) =>
        Capture(source, null, null, null, options);

    /// <summary>
    /// Take the parts that <paramref name="options"/> picks. A part whose input is null (no
    /// <paramref name="selection"/>, no <paramref name="scroll"/>) is not captured. The selection needs
    /// <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>; without it the part is skipped with one trace warning.
    /// The first visible item of the scroll part needs the selector and <paramref name="style"/>; without them only the
    /// offsets are saved.
    /// </summary>
    /// <param name="source">The data source to read.</param>
    /// <param name="selection">The selection model of the grid, or null.</param>
    /// <param name="scroll">The scroll state of the grid, or null.</param>
    /// <param name="style">The grid's style, which gives the row heights, or null.</param>
    /// <param name="options">The parts to take and the item key selector; null takes <see cref="KumikoLayoutParts.Default"/>.</param>
    /// <returns>A new layout, independent of the source.</returns>
    public static KumikoLayoutState Capture(KumikoSource source, KumikoSelectionModel? selection, ScrollState? scroll,
        KumikoStyle? style, KumikoLayoutCaptureOptions? options)
    {
        ArgumentNullException.ThrowIfNull(source);
        var parts = options?.Parts ?? KumikoLayoutParts.Default;
        var selector = options?.ItemKeySelector;
        var state = new KumikoLayoutState { Columns = null, Groups = null };

        if ((parts & KumikoLayoutParts.Columns) != 0)
        {
            CaptureColumns(source, state);
            state.FilterExpression = KumikoFilterExpressionLayoutState.From(source.FilterExpression); // #408
        }
        if ((parts & KumikoLayoutParts.Grouping) != 0)
            CaptureGroups(source, state);
        if (source.IsTree && (parts & KumikoLayoutParts.GroupExpansion) != 0)
        {
            if (selector == null) KumikoLayoutRestore.WarnNoItemKeySelector(KumikoLayoutParts.GroupExpansion);
            else (state.DefaultGroupExpanded, state.ExpandedGroups) = source.CaptureTreeExpansion(selector);
        }
        else if ((parts & KumikoLayoutParts.GroupExpansion) != 0)
        {
            state.DefaultGroupExpanded = source.DefaultGroupExpanded;
            state.ExpandedGroups = source.CaptureGroupExpansion();
        }
        if ((parts & KumikoLayoutParts.Summaries) != 0)
        {
            state.TableSummaryRows = source.TableSummaryRows.Select(CaptureSummaryRow).ToList();
            state.GroupSummaryRows = source.GroupSummaryRows.Select(CaptureSummaryRow).ToList();
        }
        if ((parts & KumikoLayoutParts.Selection) != 0 && selection != null)
        {
            if (selector == null) KumikoLayoutRestore.WarnNoItemKeySelector(KumikoLayoutParts.Selection);
            else state.Selection = CaptureSelection(source, selection, selector);
        }
        if ((parts & KumikoLayoutParts.Scroll) != 0 && scroll != null)
            state.Scroll = CaptureScroll(source, scroll, style, selector);
        return state;
    }

    private static KumikoSummaryRowLayoutState CaptureSummaryRow(TableSummaryRow row) => new()
    {
        Name = row.Name,
        Position = row.Position,
        Title = row.Title,
        Columns = row.Columns.Select(CaptureSummaryColumn).ToList(),
    };

    private static KumikoSummaryRowLayoutState CaptureSummaryRow(GroupSummaryRow row) => new()
    {
        Name = row.Name,
        Levels = row.Levels,
        Title = row.Title,
        Columns = row.Columns.Select(CaptureSummaryColumn).ToList(),
    };

    private static KumikoSummaryColumnLayoutState CaptureSummaryColumn(SummaryColumnDescription column) => new()
    {
        PropertyName = column.PropertyName,
        SummaryType = column.SummaryType,
        Format = column.Format,
        Label = column.Label,
    };

    private static KumikoSelectionLayoutState CaptureSelection(
        KumikoSource source, KumikoSelectionModel selection, Func<object, string?> selector)
    {
        var state = new KumikoSelectionLayoutState();
        foreach (int row in selection.SelectedRows.OrderBy(r => r))
        {
            if (source.IsNonDataRow(row)) continue;
            string? key = selector(source.GetItem(row));
            if (key != null) state.SelectedKeys.Add(key);
        }
        if (selection.CurrentItem is { } current && selector(current) is { } currentKey)
        {
            state.CurrentKey = currentKey;
            state.CurrentColumnKey = selection.CurrentColumn is { } column && !string.IsNullOrEmpty(column.LayoutKey)
                ? column.LayoutKey
                : null;
        }
        return state;
    }

    private static KumikoScrollLayoutState CaptureScroll(
        KumikoSource source, ScrollState scroll, KumikoStyle? style, Func<object, string?>? selector)
    {
        var state = new KumikoScrollLayoutState
        {
            OffsetX = float.IsFinite(scroll.OffsetX) ? scroll.OffsetX : 0,
            OffsetY = float.IsFinite(scroll.OffsetY) ? scroll.OffsetY : 0,
        };
        int rowCount = source.RowCount - source.FixedBottomRowCount;
        if (selector == null || style == null || rowCount == 0) return state;

        // The first data row at or below the top of the scrolling rows: the anchor that survives a change of the data
        // or of the row heights.
        int row = Math.Max(source.FixedTopRowCount, source.RowLayout.GetScrollRowAt(scroll.OffsetY, style));
        for (int scanned = 0; row < rowCount && scanned < 256; row++, scanned++)
        {
            if (source.IsNonDataRow(row)) continue;
            state.FirstVisibleKey = selector(source.GetItem(row));
            break;
        }
        return state;
    }

    private static void CaptureGroups(KumikoSource source, KumikoLayoutState state)
    {
        state.Groups = new List<KumikoGroupLayoutState>();
        foreach (var group in source.GroupDescriptions)
        {
            state.Groups.Add(new KumikoGroupLayoutState
            {
                PropertyName = group.PropertyName,
                Header = group.Header,
                SortDirection = group.GroupSortDirection,
                SortSummaryPropertyName = group.SortBySummary?.PropertyName,
                SortSummaryType = group.SortBySummary?.SummaryType,
            });
        }
    }

    private static void CaptureColumns(KumikoSource source, KumikoLayoutState state)
    {
        state.Columns = new List<KumikoColumnLayoutState>();
        var columns = source.Columns;
        for (int i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            string key = column.LayoutKey;
            if (string.IsNullOrEmpty(key)) continue;

            bool sorted = column.SortDirection != KumikoSortDirection.None;
            state.Columns.Add(new KumikoColumnLayoutState
            {
                Key = key,
                IsVisible = column.IsVisible,
                FreezeMode = column.FreezeMode,
                SizeMode = column.SizeMode,
                // Star and Auto widths are layout output, and a never-set width is the default: neither is the user's.
                Width = column.SizeMode == ColumnSizeMode.Fixed && column.HasExplicitWidth ? column.Width : null,
                StarWeight = column.SizeMode == ColumnSizeMode.Star ? column.StarWeight : null,
                SortDirection = sorted ? column.SortDirection : KumikoSortDirection.None,
                SortOrder = sorted ? column.SortOrder : 0,
                Filter = KumikoFilterLayoutState.From(column.ActiveFilter),
            });
        }
    }

    /// <summary>
    /// Apply this layout to <paramref name="source"/> as one change (one rebuild, one
    /// <see cref="KumikoSource.ViewChanged"/>): the matched columns take the saved order among themselves (the
    /// others keep their places), visibility, freeze mode, sizing and filter; the sort, the grouping and the filter
    /// expression are replaced.
    /// </summary>
    /// <remarks>
    /// The sort is set with <see cref="KumikoSource.SetSort"/> and the filters with
    /// <see cref="KumikoSource.SetColumnFilter"/>, so their events are raised and a filter on a column that does not
    /// allow filtering is skipped. A saved group whose property is already grouped by keeps that
    /// <see cref="GroupDescription"/> (and its selectors) with the saved sort direction; others are created from
    /// the saved property name and header. On a MAUI or Uno grid call the grid's <c>ApplyLayoutState</c> instead, which
    /// also updates its <c>GroupDescriptions</c> collection. Applies <see cref="KumikoLayoutParts.Default"/>: the
    /// columns and the grouping.
    /// </remarks>
    /// <param name="source">The data source to change.</param>
    public void ApplyTo(KumikoSource source) => ApplyTo(source, null, null);

    /// <summary>
    /// Apply the parts of this layout that <paramref name="options"/> picks to <paramref name="source"/>, as one change:
    /// columns, grouping, group expansion and summary rows. Selection and scroll need
    /// <see cref="ApplyTo(KumikoSource, KumikoSelectionModel?, KumikoLayoutCaptureOptions?)"/> and
    /// <see cref="KumikoScrollLayoutState.ApplyTo"/>.
    /// </summary>
    /// <param name="source">The data source to change.</param>
    /// <param name="options">The parts to apply; null applies <see cref="KumikoLayoutParts.Default"/>.</param>
    public void ApplyTo(KumikoSource source, KumikoLayoutCaptureOptions? options) => ApplyTo(source, null, options);

    /// <summary>
    /// Apply the parts of this layout that <paramref name="options"/> picks, as one change to the source (one rebuild,
    /// one <see cref="KumikoSource.ViewChanged"/>), then the selection. A part this layout does not hold (it is null) is
    /// left as it is.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Group expansion replaces the expanded state: the saved groups are found by their keys, and a group the layout
    /// does not name takes <see cref="DefaultGroupExpanded"/>. It is set before the view is rebuilt, so a rebuild on a
    /// worker (<see cref="KumikoSource.BackgroundRebuildThreshold"/>) builds the restored state straight away. Finding
    /// the groups reads the group key of every item once on the calling thread, stopping early once all are found.
    /// </para>
    /// <para>
    /// The selection part needs the current view: it is applied at once, or, while a background rebuild is pending, when
    /// the rebuild has published its view. Items are found by <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>;
    /// keys no item has, and items a filter hides, are dropped. Without a selector the part is skipped with one trace
    /// warning. The current cell moves to its item and column when both still exist.
    /// </para>
    /// <para>
    /// Summary rows are replaced by new rows with the saved settings; a <see cref="SummaryType.Custom"/> aggregate keeps
    /// the function of the row of the same name and is left out when there is none.
    /// </para>
    /// </remarks>
    /// <param name="source">The data source to change.</param>
    /// <param name="selection">The selection model to restore the selection into, or null to leave the selection alone.</param>
    /// <param name="options">The parts to apply and the item key selector; null applies <see cref="KumikoLayoutParts.Default"/>.</param>
    public void ApplyTo(KumikoSource source, KumikoSelectionModel? selection, KumikoLayoutCaptureOptions? options)
    {
        ArgumentNullException.ThrowIfNull(source);
        var parts = options?.Parts ?? KumikoLayoutParts.Default;
        source.BeginUpdate();
        try
        {
            if (Columns != null && (parts & KumikoLayoutParts.Columns) != 0)
                ApplyColumns(source, Columns);
            if (Groups != null && !source.IsTree && (parts & KumikoLayoutParts.Grouping) != 0)
                ApplyGroups(source, Groups, savesSortSummary: Version >= 2);
            if ((parts & KumikoLayoutParts.GroupExpansion) != 0 && (ExpandedGroups != null || DefaultGroupExpanded != null))
            {
                if (!source.IsTree) source.RestoreGroupExpansion(DefaultGroupExpanded, ExpandedGroups);
                else if (options!.ItemKeySelector is { } itemKey) source.RestoreTreeExpansion(DefaultGroupExpanded, ExpandedGroups, itemKey);
                else KumikoLayoutRestore.WarnNoItemKeySelector(KumikoLayoutParts.GroupExpansion);
            }
            if ((parts & KumikoLayoutParts.Summaries) != 0)
                ApplySummaries(source, TableSummaryRows, GroupSummaryRows);
            if (FilterExpression != null && (parts & KumikoLayoutParts.Columns) != 0)
            {
                var expression = FilterExpression.ToExpression();
                // A server that does not take an expression refuses it; the rest of the layout still applies.
                if (expression != null ? source.TakesFilterExpression : source.FilterExpression != null)
                    source.SetFilterExpression(expression); // raises FilterExpressionChanged
            }
        }
        finally
        {
            source.EndUpdate();
        }

        if ((parts & KumikoLayoutParts.Selection) != 0 && Selection != null && selection != null)
        {
            var selector = options?.ItemKeySelector;
            if (selector == null)
            {
                KumikoLayoutRestore.WarnNoItemKeySelector(KumikoLayoutParts.Selection);
                return;
            }
            var saved = Selection;
            KumikoLayoutRestore.WhenViewCurrent(source, KumikoLayoutRestore.SelectionSlot,
                () => RestoreSelection(source, selection, selector, saved));
        }
    }

    private static void RestoreSelection(
        KumikoSource source, KumikoSelectionModel selection, Func<object, string?> selector, KumikoSelectionLayoutState saved)
    {
        var selectedKeys = (saved.SelectedKeys ?? new List<string>()).Where(k => k != null).ToList();
        var keys = new HashSet<string>(selectedKeys, StringComparer.Ordinal);
        if (saved.CurrentKey != null) keys.Add(saved.CurrentKey);
        var found = KumikoLayoutRestore.FindItems(source, selector, keys);

        selection.SetSelectedItems(selectedKeys.Where(found.ContainsKey).Select(k => found[k]).ToList());

        if (saved.CurrentKey != null && found.TryGetValue(saved.CurrentKey, out var current))
        {
            int row = source.IndexOfItem(current);
            if (row < 0) return;

            int column = -1;
            var columns = source.Columns;
            for (int i = 0; i < columns.Count && saved.CurrentColumnKey != null; i++)
            {
                if (columns[i].IsShown && string.Equals(columns[i].LayoutKey, saved.CurrentColumnKey, StringComparison.Ordinal))
                {
                    column = i;
                    break;
                }
            }
            if (column < 0)
            {
                // The first column on screen
                var first = source.DisplayColumns.Count > 0 ? source.DisplayColumns[0] : null;
                for (int i = 0; i < columns.Count && first != null; i++)
                    if (ReferenceEquals(columns[i], first)) column = i;
                if (column < 0) column = 0;
            }
            selection.SetCurrentCell(row, column);
        }
    }

    private static void ApplySummaries(
        KumikoSource source, List<KumikoSummaryRowLayoutState>? table, List<KumikoSummaryRowLayoutState>? group)
    {
        if (table != null)
        {
            var current = source.TableSummaryRows.ToList();
            source.ClearTableSummaryRows();
            foreach (var saved in table.Where(r => r != null))
            {
                var existing = current.FirstOrDefault(r => r.Name == saved.Name);
                source.AddTableSummaryRow(new TableSummaryRow(saved.Name, saved.Position ?? SummaryPosition.Bottom)
                {
                    Title = saved.Title,
                    Columns = RestoreSummaryColumns(saved.Columns, existing?.Columns),
                });
            }
        }
        if (group != null)
        {
            var current = source.GroupSummaryRows.ToList();
            source.ClearGroupSummaryRows();
            foreach (var saved in group.Where(r => r != null))
            {
                var existing = current.FirstOrDefault(r => r.Name == saved.Name);
                source.AddGroupSummaryRow(new GroupSummaryRow(saved.Name)
                {
                    Title = saved.Title,
                    Levels = saved.Levels ?? GroupSummaryLevels.Innermost,
                    Columns = RestoreSummaryColumns(saved.Columns, existing?.Columns),
                });
            }
        }
    }

    // The saved aggregates as descriptions. The code a description holds (a custom aggregate function, a cell renderer)
    // is not saved, so it comes from the grid's row of the same name with the same property and type.
    private static List<SummaryColumnDescription> RestoreSummaryColumns(
        List<KumikoSummaryColumnLayoutState>? saved, List<SummaryColumnDescription>? current)
    {
        var result = new List<SummaryColumnDescription>();
        if (saved == null) return result;

        var used = new HashSet<SummaryColumnDescription>(ReferenceEqualityComparer.Instance);
        foreach (var column in saved.Where(c => c != null && !string.IsNullOrEmpty(c.PropertyName)))
        {
            var match = current?.FirstOrDefault(c =>
                !used.Contains(c) && c.PropertyName == column.PropertyName && c.SummaryType == column.SummaryType);
            if (match != null) used.Add(match);
            if (column.SummaryType == SummaryType.Custom && match?.CustomAggregate == null) continue;

            result.Add(new SummaryColumnDescription(column.PropertyName, column.SummaryType, column.Format)
            {
                Label = column.Label,
                CustomAggregate = match?.CustomAggregate,
                CustomCellRenderer = match?.CustomCellRenderer,
            });
        }
        return result;
    }

    private static void ApplyColumns(KumikoSource source, List<KumikoColumnLayoutState> saved)
    {
        // The current columns by name; with duplicate names only the first can be matched.
        var byKey = new Dictionary<string, KumikoColumn>(StringComparer.Ordinal);
        foreach (var column in source.Columns)
        {
            string key = column.LayoutKey;
            if (!string.IsNullOrEmpty(key)) byKey.TryAdd(key, column);
        }

        // The saved columns the source still has, in saved order (the first entry for a name wins).
        var matched = new List<(KumikoColumnLayoutState State, KumikoColumn Column)>();
        var matchedColumns = new HashSet<KumikoColumn>();
        matched.AddRange(saved
            .Where(s => s is not null && !string.IsNullOrEmpty(s.Key))
            .Select(s => (State: s, Column: byKey.GetValueOrDefault(s.Key!)))
            .Where(m => m.Column is not null && matchedColumns.Add(m.Column))
            .Select(m => (m.State, m.Column!)));

        // Order: the positions the matched columns hold now get the matched columns in saved order, so columns the
        // layout does not know stay where they are.
        var desired = source.Columns.ToList();
        int next = 0;
        for (int i = 0; i < desired.Count; i++)
        {
            if (matchedColumns.Contains(desired[i]))
                desired[i] = matched[next++].Column;
        }
        for (int i = 0; i < desired.Count; i++)
        {
            int from = IndexOf(source.Columns, desired[i]);
            if (from != i) source.ReorderColumn(from, i);
        }

        foreach (var (state, column) in matched)
        {
            column.IsVisible = state.IsVisible;
            column.FreezeMode = state.FreezeMode;
            if (state.SizeMode == ColumnSizeMode.Fixed && state.Width is { } width && width > 0 && float.IsFinite(width))
            {
                column.ApplyUserWidth(width); // switches a Star or Auto column to Fixed
            }
            else
            {
                column.SizeMode = state.SizeMode;
            }
            if (state.StarWeight is { } weight && weight > 0 && float.IsFinite(weight))
                column.StarWeight = weight;
        }

        // The sort is replaced as a whole, in saved priority order.
        source.ClearSort();
        var sorted = matched
            .Where(m => m.State.SortDirection != KumikoSortDirection.None)
            .OrderBy(m => m.State.SortOrder <= 0 ? int.MaxValue : m.State.SortOrder)
            .ToList();
        int order = 1;
        foreach (var (state, column) in sorted)
            source.SetSort(column, state.SortDirection, order++);

        foreach (var (state, column) in matched)
        {
            var filter = state.Filter?.ToFilterDescription(column);
            if (filter != null || column.ActiveFilter != null)
                source.SetColumnFilter(column, filter);
        }
    }

    private static void ApplyGroups(KumikoSource source, List<KumikoGroupLayoutState> saved, bool savesSortSummary)
    {
        var groups = new List<GroupDescription>(saved.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var state in saved.Where(s => s is not null && !string.IsNullOrEmpty(s.PropertyName) && seen.Add(s.PropertyName)))
        {

            GroupDescription? group = null;
            foreach (var existing in source.GroupDescriptions)
            {
                if (existing.PropertyName == state.PropertyName) { group = existing; break; }
            }
            group ??= new GroupDescription(state.PropertyName) { Header = state.Header };
            group.GroupSortDirection = state.SortDirection;
            if (state.SortSummaryType is { } type && type != SummaryType.Custom)
            {
                // Keep the live description when it is the same aggregate, so its other settings survive
                if (group.SortBySummary is not { } live || live.SummaryType != type ||
                    !string.Equals(live.PropertyName, state.SortSummaryPropertyName ?? "", StringComparison.Ordinal))
                    group.SortBySummary = new SummaryColumnDescription(state.SortSummaryPropertyName ?? "", type);
            }
            else if (savesSortSummary && state.SortSummaryType == null && group.SortBySummary is not { SummaryType: SummaryType.Custom })
            {
                // Saved sorted by key. A custom aggregate is not saved and version 1 saved none at all, so those stay.
                group.SortBySummary = null;
            }
            groups.Add(group);
        }
        source.SetGroupDescriptions(groups);
    }

    private static int IndexOf(IReadOnlyList<KumikoColumn> columns, KumikoColumn column)
    {
        for (int i = 0; i < columns.Count; i++)
            if (ReferenceEquals(columns[i], column)) return i;
        return -1;
    }

    /// <summary>This layout as compact JSON (camelCase names, enums as strings, null values left out).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, KumikoLayoutJsonContext.Default.KumikoLayoutState);

    /// <summary>
    /// Read a layout written by <see cref="ToJson"/>. Unknown properties are ignored and missing ones take their
    /// defaults, so layouts saved by other versions still load. A value of an enum that this version does not know, from
    /// a layout a later version saved, leaves out only the part that holds it: the filter condition, the aggregate or
    /// summary row, the group, or the column setting.
    /// </summary>
    /// <remarks>
    /// Version 1.0.0 cannot do that: it refuses a whole layout with a filter on a time value
    /// (<see cref="KumikoFilterValueKind.Time"/>). Everything else this version saves loads there.
    /// </remarks>
    /// <param name="json">The JSON text.</param>
    /// <returns>The layout.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    /// <exception cref="JsonException">The text is not valid JSON for a layout, or is the JSON literal null.</exception>
    public static KumikoLayoutState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        KumikoLayoutState? state;
        try
        {
            state = JsonSerializer.Deserialize(json, KumikoLayoutJsonContext.Default.KumikoLayoutState);
        }
        catch (JsonException)
        {
            if (KumikoLayoutJsonRepair.Repair(json) is not { } known) throw;
            state = known.Deserialize(KumikoLayoutJsonContext.Default.KumikoLayoutState);
        }
        return state ?? throw new JsonException("The JSON does not contain a layout.");
    }
}
