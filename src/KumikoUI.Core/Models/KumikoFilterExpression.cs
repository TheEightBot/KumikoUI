using System.Collections.ObjectModel;

namespace KumikoUI.Core.Models;

/// <summary>
/// One node of a cross-column filter expression (#408): a group of nodes combined with AND or OR, or a condition on
/// one column. Set a tree with <see cref="KumikoSource.SetFilterExpression"/> (or the hosts' <c>FilterExpression</c>
/// property): a row must pass it as well as the column filters and the predicate set with
/// <see cref="KumikoSource.SetFilter"/>.
/// </summary>
/// <remarks>
/// <para>
/// A node is a condition when <see cref="Condition"/> is set, and a group otherwise. A condition names its column by
/// <see cref="ColumnKey"/>: the column's <see cref="KumikoColumn.Key"/>, else its <see cref="KumikoColumn.PropertyName"/>,
/// as <see cref="KumikoLayoutState"/> does. The condition is evaluated by the column's
/// <see cref="KumikoColumn.ColumnType"/>, as a column filter's conditions are; on a
/// <see cref="KumikoColumnType.Boolean"/> column it matches the cells equal to <see cref="FilterCondition.Value"/>
/// (a <see cref="bool"/>, or text that reads as one).
/// </para>
/// <para>
/// A condition whose key matches no column is inactive, and so is a group with no active children: an inactive node
/// is left out of its group (so an empty group passes every row, negated or not). Build trees with
/// <see cref="And"/>, <see cref="Or"/>, <see cref="Not"/> and <see cref="Where"/>, or set the properties directly.
/// </para>
/// <para>
/// The source keeps a read-only copy of the tree it is given (<see cref="IsReadOnly"/>); change a copy made with
/// <see cref="Clone"/> and set it again.
/// </para>
/// </remarks>
public sealed class KumikoFilterExpression
{
    /// <summary>The deepest tree <see cref="KumikoSource.SetFilterExpression"/> accepts: 16 levels, the root included.</summary>
    public const int MaxDepth = 16;

    private FilterCombination _combination = FilterCombination.And;
    private bool _isNegated;
    private string? _columnKey;
    private FilterCondition? _condition;

    /// <summary>Creates an empty group that combines its children with AND.</summary>
    public KumikoFilterExpression()
    {
        Children = new ChildCollection(this);
    }

    /// <summary>
    /// How a group combines its <see cref="Children"/>: <see cref="FilterCombination.And"/> (all of them, the
    /// default) or <see cref="FilterCombination.Or"/> (any of them). Ignored on a condition.
    /// </summary>
    /// <exception cref="InvalidOperationException">Set on a read-only node.</exception>
    public FilterCombination Combination
    {
        get => _combination;
        set { ThrowIfReadOnly(); _combination = value; }
    }

    /// <summary>Whether the node's result is negated (NOT): a group matches the rows its children reject, a condition the rows it rejects.</summary>
    /// <exception cref="InvalidOperationException">Set on a read-only node.</exception>
    public bool IsNegated
    {
        get => _isNegated;
        set { ThrowIfReadOnly(); _isNegated = value; }
    }

    /// <summary>The nodes of a group, in order. Ignored on a condition. Null entries are not allowed.</summary>
    public IList<KumikoFilterExpression> Children { get; }

    /// <summary>
    /// The column a condition reads: its <see cref="KumikoColumn.Key"/>, else its <see cref="KumikoColumn.PropertyName"/>
    /// (compared ordinally). A key that matches no column makes the condition inactive. Ignored on a group.
    /// </summary>
    /// <exception cref="InvalidOperationException">Set on a read-only node.</exception>
    public string? ColumnKey
    {
        get => _columnKey;
        set { ThrowIfReadOnly(); _columnKey = value; }
    }

    /// <summary>The condition, which makes this node a condition on <see cref="ColumnKey"/>; null for a group.</summary>
    /// <exception cref="InvalidOperationException">Set on a read-only node.</exception>
    public FilterCondition? Condition
    {
        get => _condition;
        set { ThrowIfReadOnly(); _condition = value; }
    }

    /// <summary>Whether this node is a group (<see cref="Condition"/> is null).</summary>
    public bool IsGroup => _condition == null;

    /// <summary>
    /// Whether this node (and the whole tree under it) can no longer be changed: true for the copy a source keeps
    /// (<see cref="KumikoSource.FilterExpression"/>). Its conditions are the source's own copies too; do not change
    /// them, change a <see cref="Clone"/> instead.
    /// </summary>
    public bool IsReadOnly { get; private set; }

    /// <summary>A group that matches the rows every one of <paramref name="children"/> matches.</summary>
    /// <param name="children">The nodes of the group.</param>
    /// <returns>A new group.</returns>
    public static KumikoFilterExpression And(params KumikoFilterExpression[] children) =>
        Group(FilterCombination.And, children);

    /// <summary>A group that matches the rows any of <paramref name="children"/> matches.</summary>
    /// <param name="children">The nodes of the group.</param>
    /// <returns>A new group.</returns>
    public static KumikoFilterExpression Or(params KumikoFilterExpression[] children) =>
        Group(FilterCombination.Or, children);

    /// <summary>A negated group that holds <paramref name="child"/>: it matches the rows the child rejects.</summary>
    /// <param name="child">The node to negate.</param>
    /// <returns>A new group.</returns>
    public static KumikoFilterExpression Not(KumikoFilterExpression child)
    {
        var group = Group(FilterCombination.And, new[] { child });
        group.IsNegated = true;
        return group;
    }

    /// <summary>A condition on the column named <paramref name="columnKey"/>.</summary>
    /// <param name="columnKey">The column's <see cref="KumikoColumn.Key"/>, else its <see cref="KumikoColumn.PropertyName"/>.</param>
    /// <param name="condition">The condition the column's values must meet.</param>
    /// <returns>A new condition node.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="columnKey"/> or <paramref name="condition"/> is null.</exception>
    public static KumikoFilterExpression Where(string columnKey, FilterCondition condition)
    {
        ArgumentNullException.ThrowIfNull(columnKey);
        ArgumentNullException.ThrowIfNull(condition);
        return new KumikoFilterExpression { ColumnKey = columnKey, Condition = condition };
    }

    /// <summary>
    /// A deep copy that can be changed: the nodes and their conditions are copied (a condition's
    /// <see cref="FilterCondition.Value"/> by reference). A condition's <see cref="Children"/> are not copied.
    /// </summary>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">The tree is deeper than <see cref="MaxDepth"/>, or contains itself.</exception>
    public KumikoFilterExpression Clone() => Copy(this, 1, readOnly: false);

    /// <summary>A read-only deep copy, for a source to keep.</summary>
    internal KumikoFilterExpression CloneReadOnly() => Copy(this, 1, readOnly: true);

    private static KumikoFilterExpression Group(FilterCombination combination, KumikoFilterExpression[] children)
    {
        ArgumentNullException.ThrowIfNull(children);
        var group = new KumikoFilterExpression { Combination = combination };
        foreach (var child in children)
            group.Children.Add(child);
        return group;
    }

    private static KumikoFilterExpression Copy(KumikoFilterExpression node, int depth, bool readOnly)
    {
        if (depth > MaxDepth)
            throw new ArgumentException(
                $"A filter expression can be at most {MaxDepth} levels deep (a tree that contains itself never ends).");
        var copy = new KumikoFilterExpression
        {
            _combination = node._combination,
            _isNegated = node._isNegated,
            _columnKey = node._columnKey,
            _condition = node._condition?.Clone(),
        };
        if (copy._condition == null)
        {
            var children = (ChildCollection)copy.Children;
            foreach (var child in node.Children)
                children.AddCopy(Copy(child, depth + 1, readOnly));
        }
        copy.IsReadOnly = readOnly;
        return copy;
    }

    private void ThrowIfReadOnly()
    {
        if (IsReadOnly)
            throw new InvalidOperationException(
                "This filter expression belongs to a KumikoSource and is read-only. Change a Clone() and set it again.");
    }

    /// <summary>The children of a node: no nulls, and no changes once the node is read-only.</summary>
    private sealed class ChildCollection : Collection<KumikoFilterExpression>
    {
        private readonly KumikoFilterExpression _owner;

        public ChildCollection(KumikoFilterExpression owner) => _owner = owner;

        /// <summary>Adds a copied child while the copy is still being built (before it is marked read-only).</summary>
        public void AddCopy(KumikoFilterExpression child) => Items.Add(child);

        protected override void InsertItem(int index, KumikoFilterExpression item)
        {
            _owner.ThrowIfReadOnly();
            ArgumentNullException.ThrowIfNull(item);
            base.InsertItem(index, item);
        }

        protected override void SetItem(int index, KumikoFilterExpression item)
        {
            _owner.ThrowIfReadOnly();
            ArgumentNullException.ThrowIfNull(item);
            base.SetItem(index, item);
        }

        protected override void RemoveItem(int index)
        {
            _owner.ThrowIfReadOnly();
            base.RemoveItem(index);
        }

        protected override void ClearItems()
        {
            _owner.ThrowIfReadOnly();
            base.ClearItems();
        }
    }
}
