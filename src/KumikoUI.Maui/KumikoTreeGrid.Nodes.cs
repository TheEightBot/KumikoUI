#pragma warning disable KUMIKOEXP002 // the tree grid's own event data

using KumikoUI.Core;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>The nodes of the tree grid: the column that shows them (#463), expanding and collapsing them (#464).</summary>
public partial class KumikoTreeGrid
{
    // ── Expander column ──

    /// <summary>Identifies the <see cref="ExpanderColumn"/> bindable property.</summary>
    public static readonly BindableProperty ExpanderColumnProperty = BindableProperty.Create(
        nameof(ExpanderColumn), typeof(KumikoColumn), typeof(KumikoTreeGrid), null,
        propertyChanged: (b, _, n) => ((KumikoTreeGrid)b)._grid.DataSource.RequestedTreeExpanderColumn = (KumikoColumn?)n);

    /// <summary>
    /// The column that shows the levels and the chevrons, one of <see cref="Columns"/>. Null (the default), or while that
    /// column is hidden, it is the first visible column that is not a selection column, also after columns were reordered.
    /// </summary>
    public KumikoColumn? ExpanderColumn
    {
        get => (KumikoColumn?)GetValue(ExpanderColumnProperty);
        set => SetValue(ExpanderColumnProperty, value);
    }

    /// <summary>Identifies the <see cref="IndentWidth"/> bindable property.</summary>
    public static readonly BindableProperty IndentWidthProperty = BindableProperty.Create(
        nameof(IndentWidth), typeof(double), typeof(KumikoTreeGrid), double.NaN,
        propertyChanged: (b, _, n) => ((KumikoTreeGrid)b)._grid.DataSource.TreeIndentWidth = ToIndent((double)n));

    /// <summary>
    /// How far a level is indented from its parent, in device-independent units. <see cref="double.NaN"/> (the default)
    /// uses <see cref="KumikoStyle.GroupIndentWidth"/>; 0 shows every level at the left edge.
    /// </summary>
    public double IndentWidth
    {
        get => (double)GetValue(IndentWidthProperty);
        set => SetValue(IndentWidthProperty, value);
    }

    /// <summary>Identifies the <see cref="MaxIndentLevel"/> bindable property.</summary>
    public static readonly BindableProperty MaxIndentLevelProperty = BindableProperty.Create(
        nameof(MaxIndentLevel), typeof(int), typeof(KumikoTreeGrid), KumikoSource.DefaultTreeMaxIndentLevel,
        propertyChanged: (b, _, n) => ((KumikoTreeGrid)b)._grid.DataSource.TreeMaxIndentLevel = (int)n);

    /// <summary>
    /// The deepest level that is indented further than its parent, 10 by default; rows below it line up with it, so a deep
    /// tree does not push its text out of the column. The roots are level 0. In a column too narrow for the indentation,
    /// the chevrons stay inside it.
    /// </summary>
    public int MaxIndentLevel
    {
        get => (int)GetValue(MaxIndentLevelProperty);
        set => SetValue(MaxIndentLevelProperty, value);
    }

    // ── Filtering ──

    /// <summary>Identifies the <see cref="ExpandToMatches"/> bindable property.</summary>
    public static readonly BindableProperty ExpandToMatchesProperty = BindableProperty.Create(
        nameof(ExpandToMatches), typeof(bool), typeof(KumikoTreeGrid), false,
        propertyChanged: (b, _, n) => ((KumikoTreeGrid)b)._grid.DataSource.TreeExpandsToMatches = (bool)n);

    /// <summary>
    /// Whether a filter expands the rows that lead to its matches. Default <c>false</c>: the expansion stays as it is, and a
    /// match below a collapsed row shows as that row in muted italics. What is expanded or collapsed while the filter is
    /// active is forgotten with it, and the expansion from before comes back.
    /// </summary>
    public bool ExpandToMatches
    {
        get => (bool)GetValue(ExpandToMatchesProperty);
        set => SetValue(ExpandToMatchesProperty, value);
    }

    private static float? ToIndent(double value) => double.IsFinite(value) ? (float)value : null;

    // ── Expanding and collapsing ──

    /// <summary>Whether the node of <paramref name="item"/> has children and is expanded.</summary>
    /// <param name="item">An item of the tree.</param>
    /// <returns>False for an item without children and for one that is not in the tree.</returns>
    public bool IsExpanded(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _grid.DataSource.FindTreeNode(item) is { HasChildren: true, IsExpanded: true };
    }

    /// <summary>
    /// Expands the node of <paramref name="item"/>, after <see cref="NodeExpanding"/>. Its ancestors stay as they are; see
    /// <see cref="ExpandToItem"/>. An item without children remembers it for when it gets some, without events.
    /// </summary>
    /// <param name="item">An item of the tree.</param>
    /// <returns>Whether the node is expanded now: false when a handler canceled or the item is not in the tree.</returns>
    public bool Expand(object item) => _grid.InputController.SetTreeItemExpanded(item, true, _grid.DataSource, _grid.Selection);

    /// <summary>
    /// Collapses the node of <paramref name="item"/>, after <see cref="NodeCollapsing"/>. Nodes below it keep their state. An
    /// open edit is committed first, as when the user collapses it.
    /// </summary>
    /// <param name="item">An item of the tree.</param>
    /// <returns>Whether the node is collapsed now: false when the open edit was refused, a handler canceled, or the item is
    /// not in the tree.</returns>
    public bool Collapse(object item) => _grid.InputController.SetTreeItemExpanded(item, false, _grid.DataSource, _grid.Selection);

    /// <summary>Expands every node, and the ones added later. Raises no node events, as for a whole grid of groups.</summary>
    public void ExpandAll() => _grid.DataSource.SetAllTreeNodesExpanded(true);

    /// <summary>
    /// Collapses every node, so only the roots show, after committing an open edit; nodes added later start collapsed. Raises
    /// no node events.
    /// </summary>
    /// <returns>False, collapsing nothing, when the open edit was refused.</returns>
    public bool CollapseAll() => _grid.InputController.CollapseAllTreeNodes(_grid.DataSource, _grid.Selection);

    /// <summary>
    /// Expands the ancestors of <paramref name="item"/>, outermost first, and scrolls its row into view. The same as
    /// <see cref="ScrollToItem"/> with its default arguments.
    /// </summary>
    /// <param name="item">An item of the tree.</param>
    /// <returns>False when the item has no row: it is not in the tree, a filter hides it, or a handler canceled an
    /// expansion.</returns>
    public bool ExpandToItem(object item) => ScrollToItem(item);

    /// <summary>
    /// Raised before a node expands, by the user or by a method. Set <c>Cancel</c> to prevent it. A handler may add the
    /// node's children here. Not raised by <see cref="ExpandAll"/>.
    /// </summary>
    public event EventHandler<KumikoTreeNodeCancelEventArgs>? NodeExpanding;

    /// <summary>Raised before a node collapses. Set <c>Cancel</c> to prevent it. Not raised by <see cref="CollapseAll"/>.</summary>
    public event EventHandler<KumikoTreeNodeCancelEventArgs>? NodeCollapsing;

    /// <summary>Raised after a node expanded and its rows are shown.</summary>
    public event EventHandler<KumikoTreeNodeEventArgs>? NodeExpanded;

    /// <summary>Raised after a node collapsed and its rows are gone.</summary>
    public event EventHandler<KumikoTreeNodeEventArgs>? NodeCollapsed;

    private void InitializeNodeEvents()
    {
        var source = _grid.DataSource;
        source.TreeNodeExpanding += (_, e) => NodeExpanding?.Invoke(this, e);
        source.TreeNodeCollapsing += (_, e) => NodeCollapsing?.Invoke(this, e);
        source.TreeNodeExpanded += (_, e) => NodeExpanded?.Invoke(this, e);
        source.TreeNodeCollapsed += (_, e) => NodeCollapsed?.Invoke(this, e);
    }
}
