using System.Collections;
using System.Collections.Specialized;

namespace KumikoUI.Core.Hierarchy;

/// <summary>
/// Builds the node tree of a <see cref="KumikoHierarchySource"/>. Everything here only reads the items (through the
/// binding's selectors, the comparer and the filter) and writes only new nodes, so a full build can run on a worker
/// thread. Every walk is iterative, so a deep hierarchy cannot overflow the stack.
/// </summary>
internal static class HierarchyBuilder
{
    /// <summary>The settings a build reads.</summary>
    internal sealed class Settings
    {
        public required KumikoHierarchyBinding Binding { get; init; }
        public IComparer<object>? Comparer { get; init; }
        public Predicate<object>? Filter { get; init; }
        public required Func<object, bool> IsExpanded { get; init; }
    }

    /// <summary>The result of a full build.</summary>
    internal sealed class Result
    {
        public Result(IEqualityComparer<object> keyComparer) => Nodes = new Dictionary<object, KumikoHierarchyNode>(keyComparer);

        public List<KumikoHierarchyNode> AllRoots { get; } = new();
        public List<KumikoHierarchyNode> VisibleRoots { get; set; } = new();
        public Dictionary<object, KumikoHierarchyNode> Nodes { get; }
        public List<KumikoHierarchyIssue> Issues { get; } = new();
        public List<KumikoHierarchyRow> Rows { get; } = new();
    }

    /// <summary>Builds the whole hierarchy from <paramref name="items"/>, then flattens it.</summary>
    public static Result Build(IEnumerable? items, Settings settings, CancellationToken cancellationToken)
    {
        var result = new Result(settings.Binding.KeyComparer);
        if (items is not null)
        {
            if (settings.Binding is ParentIdBinding parentIds)
                BuildParentIds(items, parentIds, settings, result, cancellationToken);
            else
                BuildChildCollections(items, (ChildCollectionBinding)settings.Binding, settings, result, cancellationToken);
        }

        result.VisibleRoots = ApplyFilter(result.AllRoots, settings.Filter, cancellationToken);
        Flatten(result.VisibleRoots, result.Rows);
        return result;
    }

    // ---- child-collection binding ----------------------------------------------------------------------------

    private static void BuildChildCollections(IEnumerable items, ChildCollectionBinding binding, Settings settings,
        Result result, CancellationToken cancellationToken)
    {
        ReadSiblings(items, owner: null, binding, settings, result.Nodes, result.Issues, result.AllRoots, reuse: null, created: null);
        Sort(result.AllRoots, settings.Comparer);
        foreach (var root in result.AllRoots)
            ExpandSubtree(root, binding, settings, result.Nodes, result.Issues, cancellationToken);
    }

    /// <summary>
    /// Reads the items of one sibling set into <paramref name="output"/>. An item already in <paramref name="nodes"/>
    /// is reused when <paramref name="reuse"/> holds it (it was a child of the same owner before), and otherwise
    /// reported as a cycle or a duplicate. New nodes are registered and, when <paramref name="created"/> is given,
    /// added to it.
    /// </summary>
    internal static void ReadSiblings(IEnumerable items, KumikoHierarchyNode? owner, KumikoHierarchyBinding binding,
        Settings settings, Dictionary<object, KumikoHierarchyNode> nodes, List<KumikoHierarchyIssue> issues,
        List<KumikoHierarchyNode> output, Dictionary<object, KumikoHierarchyNode>? reuse, List<KumikoHierarchyNode>? created)
    {
        int ordinal = 0;
        foreach (var item in items)
        {
            if (item is null)
                continue;
            var key = binding.GetKey(item);
            if (reuse is not null && reuse.Remove(key, out var kept))
            {
                kept.Ordinal = ordinal++;
                output.Add(kept);
                continue;
            }

            if (nodes.ContainsKey(key))
            {
                issues.Add(new KumikoHierarchyIssue(IsAncestorOrSelf(owner, key, binding.KeyComparer)
                    ? KumikoHierarchyIssueKind.Cycle
                    : KumikoHierarchyIssueKind.DuplicateItem, item, owner));
                continue;
            }

            var node = new KumikoHierarchyNode(item, key, owner, ordinal++) { IsExpanded = settings.IsExpanded(key) };
            nodes.Add(key, node);
            output.Add(node);
            created?.Add(node);
        }
    }

    /// <summary>Reads the children of <paramref name="start"/> and of every new descendant, depth first.</summary>
    internal static void ExpandSubtree(KumikoHierarchyNode start, ChildCollectionBinding binding, Settings settings,
        Dictionary<object, KumikoHierarchyNode> nodes, List<KumikoHierarchyIssue> issues, CancellationToken cancellationToken)
    {
        var stack = new Stack<KumikoHierarchyNode>();
        stack.Push(start);
        while (stack.TryPop(out var node))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var children = binding.GetChildren(node.DataItem);
            node.ObservedChildren = children as INotifyCollectionChanged;
            node.Relation = children;
            if (children is null)
                continue;

            var list = new List<KumikoHierarchyNode>();
            ReadSiblings(children, node, binding, settings, nodes, issues, list, reuse: null, created: null);
            if (list.Count == 0)
                continue;
            Sort(list, settings.Comparer);
            node.AllChildren = list;
            for (int i = list.Count - 1; i >= 0; i--)
                stack.Push(list[i]);
        }
    }

    private static bool IsAncestorOrSelf(KumikoHierarchyNode? node, object key, IEqualityComparer<object> comparer)
    {
        for (; node is not null; node = node.Parent)
        {
            if (comparer.Equals(node.Key, key))
                return true;
        }

        return false;
    }

    // ---- parent-id binding -----------------------------------------------------------------------------------

    private static void BuildParentIds(IEnumerable items, ParentIdBinding binding, Settings settings, Result result,
        CancellationToken cancellationToken)
    {
        var all = new List<KumikoHierarchyNode>();
        var byId = new Dictionary<object, KumikoHierarchyNode>(binding.KeyComparer);
        foreach (var item in items)
        {
            if (item is null)
                continue;
            var key = binding.GetKey(item);
            var node = new KumikoHierarchyNode(item, key, null, all.Count) { IsExpanded = settings.IsExpanded(key) };
            all.Add(node);
            if (!byId.TryAdd(key, node))
                result.Issues.Add(new KumikoHierarchyIssue(KumikoHierarchyIssueKind.DuplicateId, item, null));
            else
                result.Nodes.Add(key, node);
        }

        // Link every item to its parent. An item naming a missing parent is an orphan and becomes a root.
        foreach (var node in all)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var parentId = binding.GetParentId(node.DataItem);
            node.Relation = parentId;
            if (parentId is null)
            {
                result.AllRoots.Add(node);
            }
            else if (byId.TryGetValue(parentId, out var parent))
            {
                node.Parent = parent;
                (parent.AllChildren ??= new()).Add(node);
            }
            else
            {
                result.Issues.Add(new KumikoHierarchyIssue(KumikoHierarchyIssueKind.Orphan, node.DataItem, null));
                result.AllRoots.Add(node);
            }
        }

        foreach (var root in result.AllRoots)
            Reach(root);

        // What no root reaches lies on, or hangs below, a parent cycle. Walk up from it until a node repeats: that
        // node is on the cycle. Detach it from its parent and make it a root, which breaks the cycle.
        var walk = new HashSet<KumikoHierarchyNode>();
        // Lazy: a node reached from an earlier cycle break is skipped when the loop gets to it.
        foreach (var node in all.Where(static n => !n.Reached))
        {
            walk.Clear();
            var cursor = node;
            while (walk.Add(cursor))
                cursor = cursor.Parent!; // unreached nodes always have a parent, or they would be roots
            cursor.Parent!.AllChildren!.Remove(cursor);
            cursor.Parent = null;
            result.Issues.Add(new KumikoHierarchyIssue(KumikoHierarchyIssueKind.Cycle, cursor.DataItem, null));
            result.AllRoots.Add(cursor);
            Reach(cursor);
        }

        // Roots keep list order (orphans and cycle breaks after the true roots) before sorting.
        result.AllRoots.Sort(static (a, b) => a.Ordinal.CompareTo(b.Ordinal));
        Sort(result.AllRoots, settings.Comparer);
        foreach (var node in all.Where(static n => n.AllChildren is not null))
            Sort(node.AllChildren!, settings.Comparer);
    }

    /// <summary>Marks <paramref name="root"/> and its descendants reached and gives them their levels.</summary>
    private static void Reach(KumikoHierarchyNode root)
    {
        root.Level = 0;
        root.Reached = true;
        var stack = new Stack<KumikoHierarchyNode>();
        stack.Push(root);
        while (stack.TryPop(out var node))
        {
            if (node.AllChildren is not { } children)
                continue;
            foreach (var child in children.Where(static c => !c.Reached))
            {
                child.Reached = true;
                child.Level = node.Level + 1;
                stack.Push(child);
            }
        }
    }

    // ---- passes shared by both bindings and by incremental updates -------------------------------------------

    /// <summary>Sorts one sibling set; equal items keep their source order.</summary>
    internal static void Sort(List<KumikoHierarchyNode> siblings, IComparer<object>? comparer)
    {
        if (siblings.Count < 2)
            return;
        if (comparer is null)
        {
            siblings.Sort(static (a, b) => a.Ordinal.CompareTo(b.Ordinal));
            return;
        }

        siblings.Sort((a, b) =>
        {
            int c = comparer.Compare(a.DataItem, b.DataItem);
            return c != 0 ? c : a.Ordinal.CompareTo(b.Ordinal);
        });
    }

    /// <summary>
    /// Evaluates <paramref name="filter"/> over <paramref name="top"/> and every descendant, keeping a node visible
    /// when it matches or a descendant does (so the ancestors of a match stay). Returns the visible nodes of
    /// <paramref name="top"/>.
    /// </summary>
    internal static List<KumikoHierarchyNode> ApplyFilter(List<KumikoHierarchyNode> top, Predicate<object>? filter,
        CancellationToken cancellationToken)
    {
        // Pre-order list, then a reverse pass: children are decided before their parent.
        var order = new List<KumikoHierarchyNode>();
        var stack = new Stack<KumikoHierarchyNode>(top);
        while (stack.TryPop(out var node))
        {
            order.Add(node);
            if (node.AllChildren is { } children)
            {
                foreach (var child in children)
                    stack.Push(child);
            }
        }

        for (int i = order.Count - 1; i >= 0; i--)
        {
            if ((i & 0x3FF) == 0)
                cancellationToken.ThrowIfCancellationRequested();
            UpdateVisibility(order[i], filter);
        }

        return VisibleOf(top, filter);
    }

    /// <summary>Recomputes one node's match, visibility and visible children from its (already decided) children.</summary>
    internal static void UpdateVisibility(KumikoHierarchyNode node, Predicate<object>? filter)
    {
        node.IsMatch = filter is null || filter(node.DataItem);
        if (node.AllChildren is { } children)
        {
            node.VisibleChildren = VisibleOf(children, filter);
            node.IsVisible = node.IsMatch || node.VisibleChildren.Count > 0;
        }
        else
        {
            node.VisibleChildren = null;
            node.IsVisible = node.IsMatch;
        }
    }

    private static List<KumikoHierarchyNode> VisibleOf(List<KumikoHierarchyNode> nodes, Predicate<object>? filter) =>
        filter is null ? nodes : nodes.FindAll(static n => n.IsVisible);

    /// <summary>
    /// Appends the rows of <paramref name="top"/> and of the descendants of expanded nodes to <paramref name="rows"/>,
    /// in display order, setting each node's <see cref="KumikoHierarchyNode.RowIndex"/> to its index in
    /// <paramref name="rows"/>.
    /// </summary>
    internal static void Flatten(IReadOnlyList<KumikoHierarchyNode> top, List<KumikoHierarchyRow> rows)
    {
        var stack = new Stack<(IReadOnlyList<KumikoHierarchyNode> List, int Index)>();
        stack.Push((top, 0));
        while (stack.TryPop(out var frame))
        {
            if (frame.Index >= frame.List.Count)
                continue;
            stack.Push((frame.List, frame.Index + 1));
            var node = frame.List[frame.Index];
            node.RowIndex = rows.Count;
            rows.Add(new KumikoHierarchyRow(node));
            if (node.IsExpanded && node.VisibleChildren is { Count: > 0 } children)
                stack.Push((children, 0));
        }
    }

    /// <summary>
    /// Visits <paramref name="top"/> and every descendant in display order, as if everything were expanded:
    /// with <paramref name="visibleOnly"/> only the nodes the filter keeps.
    /// </summary>
    internal static void PreOrder(IReadOnlyList<KumikoHierarchyNode> top, bool visibleOnly, Action<KumikoHierarchyNode> action)
    {
        var stack = new Stack<(IReadOnlyList<KumikoHierarchyNode> List, int Index)>();
        stack.Push((top, 0));
        while (stack.TryPop(out var frame))
        {
            if (frame.Index >= frame.List.Count)
                continue;
            stack.Push((frame.List, frame.Index + 1));
            var node = frame.List[frame.Index];
            action(node);
            if ((visibleOnly ? node.VisibleChildren : node.AllChildren) is { Count: > 0 } children)
                stack.Push((children, 0));
        }
    }

    /// <summary>Visits <paramref name="top"/> and every descendant (including hidden ones).</summary>
    internal static void ForEachNode(IEnumerable<KumikoHierarchyNode> top, Action<KumikoHierarchyNode> action)
    {
        var stack = new Stack<KumikoHierarchyNode>(top);
        while (stack.TryPop(out var node))
        {
            action(node);
            if (node.AllChildren is { } children)
            {
                foreach (var child in children)
                    stack.Push(child);
            }
        }
    }
}
