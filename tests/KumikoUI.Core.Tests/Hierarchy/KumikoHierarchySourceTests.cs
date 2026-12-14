using System.Collections;
using System.Collections.ObjectModel;
using KumikoUI.Core.Data;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Tests.Data;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Hierarchy;

/// <summary>A node type for the child-collection binding; [KumikoGridItem] gives it generated accessors.</summary>
[KumikoGridItem]
internal sealed class TreeItem
{
    public TreeItem(string name, params TreeItem[] children)
    {
        Name = name;
        Children = new ObservableCollection<TreeItem>(children);
    }

    public string Name { get; set; }
    public int Rank { get; set; }
    public ObservableCollection<TreeItem> Children { get; set; }

    public override string ToString() => Name;
}

/// <summary>A flat-list item for the parent-id binding; [KumikoGridItem] gives it generated accessors.</summary>
[KumikoGridItem]
internal sealed class FlatItem
{
    public FlatItem(int id, int? parentId, string name)
    {
        Id = id;
        ParentId = parentId;
        Name = name;
    }

    public int Id { get; set; }
    public int? ParentId { get; set; }
    public string Name { get; set; }

    public override string ToString() => Name;
}

/// <summary>The hierarchical row source (#454): both binding shapes, sort, filter, expansion and incremental updates.</summary>
public sealed class KumikoHierarchySourceTests
{
    private static readonly IComparer<object> s_byName =
        Comparer<object>.Create((a, b) => string.CompareOrdinal(a.ToString(), b.ToString()));

    private static readonly IComparer<object> s_byNameDescending =
        Comparer<object>.Create((a, b) => string.CompareOrdinal(b.ToString(), a.ToString()));

    private static KumikoHierarchySource Children(IEnumerable roots, bool expandAll = true)
    {
        var source = new KumikoHierarchySource(KumikoHierarchyBinding.FromChildren(i => ((TreeItem)i).Children));
        if (expandAll)
            source.ExpandAll();
        source.ItemsSource = roots;
        return source;
    }

    private static KumikoHierarchySource ParentIds(IEnumerable items, bool expandAll = true)
    {
        var source = new KumikoHierarchySource(KumikoHierarchyBinding.FromParentId(
            i => ((FlatItem)i).Id, i => ((FlatItem)i).ParentId));
        if (expandAll)
            source.ExpandAll();
        source.ItemsSource = items;
        return source;
    }

    /// <summary>Rows as "level:name" with a "+" (expanded) or "-" (collapsed) marker for rows with children.</summary>
    private static string Describe(KumikoHierarchySource source) =>
        string.Join(" ", source.Rows.Select((r, i) =>
        {
            Assert.Equal(i, r.Node!.RowIndex);
            return $"{r.Level}:{r.DataItem}{(r.HasChildren ? r.IsExpanded ? "+" : "-" : "")}";
        }));

    private static ObservableCollection<TreeItem> SampleTree() => new()
    {
        new TreeItem("b", new TreeItem("b2"), new TreeItem("b1", new TreeItem("b1x"))),
        new TreeItem("a", new TreeItem("a1")),
        new TreeItem("c"),
    };

    // ---- child-collection binding --------------------------------------------------------------------------

    [Fact]
    public void ChildCollection_FlattensDepthFirst_WithLevelsAndChildFlags()
    {
        using var source = Children(SampleTree());

        Assert.Equal("0:b+ 1:b2 1:b1+ 2:b1x 0:a+ 1:a1 0:c", Describe(source));
        Assert.Equal(3, source.Roots.Count);
        Assert.Null(source.Roots[0].Parent);
        Assert.Same(source.Roots[0], source.Roots[0].Children[1].Parent);
        Assert.Empty(source.Issues);
    }

    [Fact]
    public void CollapsedByDefault_ShowsRootsOnly_AndExpansionInsertsChildRows()
    {
        var roots = SampleTree();
        using var source = Children(roots, expandAll: false);
        Assert.Equal("0:b- 0:a- 0:c", Describe(source));

        var changes = new List<KumikoHierarchyChangedEventArgs>();
        source.RowsChanged += (_, e) => changes.Add(e);
        source.SetExpanded(roots[0], true);

        Assert.Equal("0:b+ 1:b2 1:b1- 0:a- 0:c", Describe(source));
        var change = Assert.Single(changes);
        Assert.Equal((KumikoHierarchyChangeKind.Replace, 0, 1, 3), (change.Kind, change.StartIndex, change.RemovedCount, change.InsertedCount));

        source.SetExpanded(roots[0], false);
        Assert.Equal("0:b- 0:a- 0:c", Describe(source));
        Assert.True(source.ExpandTo(roots[0].Children[1].Children[0]));
        Assert.Equal("0:b+ 1:b2 1:b1+ 2:b1x 0:a- 0:c", Describe(source));
        Assert.True(source.IsExpanded(roots[0]));
        Assert.False(source.IsExpanded(roots[1]));
    }

    [Fact]
    public void ExpansionState_IsKeptByItemAcrossRebuilds()
    {
        var roots = SampleTree();
        using var source = Children(roots, expandAll: false);
        source.SetExpanded(roots[1], true);
        source.SortComparer = s_byName; // a rebuild

        Assert.Equal("0:a+ 1:a1 0:b- 0:c", Describe(source));
        source.CollapseAll();
        Assert.Equal("0:a- 0:b- 0:c", Describe(source));
    }

    [Fact]
    public void ChildCollection_ItemThatIsItsOwnAncestor_IsReportedAsCycle_AndTheBuildEnds()
    {
        var a = new TreeItem("a");
        var b = new TreeItem("b", a);
        a.Children.Add(b); // a -> b -> a

        using var source = Children(new[] { a });

        Assert.Equal("0:a+ 1:b", Describe(source));
        var issue = Assert.Single(source.Issues);
        Assert.Equal(KumikoHierarchyIssueKind.Cycle, issue.Kind);
        Assert.Same(a, issue.DataItem);
    }

    [Fact]
    public void ChildCollection_ItemReachedTwice_IsReportedAsDuplicate_AndShownOnce()
    {
        var shared = new TreeItem("s");
        using var source = Children(new[] { new TreeItem("a", shared), new TreeItem("b", shared) });

        Assert.Equal("0:a+ 1:s 0:b", Describe(source));
        var issue = Assert.Single(source.Issues);
        Assert.Equal(KumikoHierarchyIssueKind.DuplicateItem, issue.Kind);
    }

    [Fact]
    public void NullItemsAndNullChildCollections_AreSkipped()
    {
        var item = new TreeItem("a") { Children = null! };
        using var source = Children(new object?[] { null, item });

        Assert.Equal("0:a", Describe(source));
    }

    [Fact]
    public void DeepChain_BuildsWithoutRecursion()
    {
        var root = new TreeItem("n0");
        var cursor = root;
        for (int i = 1; i < 20_000; i++)
        {
            var next = new TreeItem("n" + i);
            cursor.Children.Add(next);
            cursor = next;
        }

        using var source = Children(new[] { root });

        Assert.Equal(20_000, source.Rows.Count);
        Assert.Equal(19_999, source.Rows[^1].Level);
    }

    // ---- parent-id binding ---------------------------------------------------------------------------------

    private static List<FlatItem> SampleFlat() => new()
    {
        new FlatItem(3, 1, "b1"),
        new FlatItem(1, null, "b"),
        new FlatItem(2, null, "a"),
        new FlatItem(4, 2, "a1"),
        new FlatItem(5, 3, "b1x"),
    };

    [Fact]
    public void ParentId_LinksAFlatListInAnyOrder()
    {
        using var source = ParentIds(SampleFlat());

        Assert.Equal("0:b+ 1:b1+ 2:b1x 0:a+ 1:a1", Describe(source));
        Assert.Empty(source.Issues);
    }

    [Fact]
    public void ParentId_Orphan_IsReportedAndShownAsRoot()
    {
        var items = SampleFlat();
        items.Add(new FlatItem(9, 42, "lost"));

        using var source = ParentIds(items);

        Assert.Equal("0:b+ 1:b1+ 2:b1x 0:a+ 1:a1 0:lost", Describe(source));
        var issue = Assert.Single(source.Issues);
        Assert.Equal(KumikoHierarchyIssueKind.Orphan, issue.Kind);
        Assert.Equal("lost", issue.DataItem.ToString());
    }

    [Fact]
    public void ParentId_Cycle_IsReportedAndBrokenAtOneItem_WithItsDescendantsAttached()
    {
        var items = new List<FlatItem>
        {
            new(10, 30, "hanger"), // child of the cycle, not on it
            new(20, 30, "x"),      // x -> y -> x
            new(30, 20, "y"),
            new(40, 40, "self"),   // its own parent
            new(1, null, "root"),
        };

        using var source = ParentIds(items);

        Assert.Equal(2, source.Issues.Count);
        Assert.All(source.Issues, i => Assert.Equal(KumikoHierarchyIssueKind.Cycle, i.Kind));
        Assert.Equal("0:y+ 1:hanger 1:x 0:self 0:root", Describe(source));
    }

    [Fact]
    public void ParentId_DuplicateId_IsReported_AndTheFirstItemOwnsTheChildren()
    {
        var items = new List<FlatItem> { new(1, null, "first"), new(1, null, "second"), new(2, 1, "child") };

        using var source = ParentIds(items);

        Assert.Equal("0:first+ 1:child 0:second", Describe(source));
        Assert.Equal(KumikoHierarchyIssueKind.DuplicateId, Assert.Single(source.Issues).Kind);
    }

    [Fact]
    public void ParentId_ChangesToTheList_Rebuild()
    {
        var items = new ObservableCollection<FlatItem>(SampleFlat());
        using var source = ParentIds(items);

        items.Add(new FlatItem(6, 2, "a2"));

        Assert.Equal("0:b+ 1:b1+ 2:b1x 0:a+ 1:a1 1:a2", Describe(source));
    }

    // ---- sort and filter -----------------------------------------------------------------------------------

    [Fact]
    public void Sort_OrdersEachSiblingSetSeparately()
    {
        using var source = Children(SampleTree());
        source.SortComparer = s_byName;
        Assert.Equal("0:a+ 1:a1 0:b+ 1:b1+ 2:b1x 1:b2 0:c", Describe(source));

        source.SortComparer = s_byNameDescending;
        Assert.Equal("0:c 0:b+ 1:b2 1:b1+ 2:b1x 0:a+ 1:a1", Describe(source));

        source.SortComparer = null;
        Assert.Equal("0:b+ 1:b2 1:b1+ 2:b1x 0:a+ 1:a1 0:c", Describe(source));
    }

    [Fact]
    public void Sort_IsStableForEqualItems()
    {
        var roots = new[] { new TreeItem("x2") { Rank = 1 }, new TreeItem("x1") { Rank = 0 }, new TreeItem("x3") { Rank = 1 } };
        using var source = Children(roots);
        source.SortComparer = Comparer<object>.Create((a, b) => ((TreeItem)a).Rank.CompareTo(((TreeItem)b).Rank));

        Assert.Equal("0:x1 0:x2 0:x3", Describe(source));
    }

    [Fact]
    public void ParentId_SortsSiblings()
    {
        using var source = ParentIds(SampleFlat());
        source.SortComparer = s_byName;

        Assert.Equal("0:a+ 1:a1 0:b+ 1:b1+ 2:b1x", Describe(source));
    }

    [Fact]
    public void Filter_KeepsAncestorsOfMatches_AndMarksThemAsNotMatching()
    {
        using var source = Children(SampleTree());
        source.Filter = i => i.ToString() == "b1x" || i.ToString() == "c";

        Assert.Equal("0:b+ 1:b1+ 2:b1x 0:c", Describe(source));
        Assert.False(source.Rows[0].Node!.IsMatch);
        Assert.False(source.Rows[1].Node!.IsMatch);
        Assert.True(source.Rows[2].Node!.IsMatch);
        Assert.Single(source.Roots[0].Children); // b2 is filtered out of the sibling set
    }

    [Fact]
    public void Filter_HidesNonMatchingLeaves_AndChildlessNonMatchingParents()
    {
        using var source = Children(SampleTree());
        source.Filter = i => i.ToString()!.StartsWith('a');

        Assert.Equal("0:a+ 1:a1", Describe(source));
    }

    [Fact]
    public void Filter_AndSortTogether_WithParentIds()
    {
        using var source = ParentIds(SampleFlat());
        source.SortComparer = s_byNameDescending;
        source.Filter = i => i.ToString()!.EndsWith('1');

        Assert.Equal("0:b+ 1:b1 0:a+ 1:a1", Describe(source));
        Assert.Equal("0:b- 0:a-", Collapsed(source));
    }

    private static string Collapsed(KumikoHierarchySource source)
    {
        source.CollapseAll();
        return Describe(source);
    }

    [Fact]
    public void FilterThatMatchesNothing_LeavesNoRows()
    {
        using var source = Children(SampleTree());
        source.Filter = _ => false;

        Assert.Empty(source.Rows);
        Assert.Empty(source.Roots);
    }

    // ---- incremental updates -------------------------------------------------------------------------------

    /// <summary>The rows of a fresh source over the same data and settings, for comparison with an updated one.</summary>
    private static string Rebuilt(KumikoHierarchySource updated, IEnumerable roots)
    {
        using var fresh = new KumikoHierarchySource(updated.Binding)
        {
            SortComparer = updated.SortComparer,
            Filter = updated.Filter,
        };
        fresh.ExpandAll();
        foreach (var node in AllNodes(updated.Roots).Where(n => !updated.IsExpanded(n.DataItem)))
            fresh.SetExpanded(node.DataItem, false);

        fresh.ItemsSource = roots;
        return Describe(fresh);
    }

    private static IEnumerable<KumikoHierarchyNode> AllNodes(IEnumerable<KumikoHierarchyNode> nodes) =>
        nodes.SelectMany(n => new[] { n }.Concat(AllNodes(n.Children)));

    [Fact]
    public void InsertingASubtree_ReplacesOnlyTheParentsRows_AndMatchesARebuild()
    {
        var roots = SampleTree();
        using var source = Children(roots);
        var changes = new List<KumikoHierarchyChangedEventArgs>();
        source.RowsChanged += (_, e) => changes.Add(e);
        var untouched = source.Rows[4].Node; // "a", outside the changed subtree

        roots[0].Children[1].Children.Add(new TreeItem("b1y", new TreeItem("b1y1")));

        Assert.Equal("0:b+ 1:b2 1:b1+ 2:b1x 2:b1y+ 3:b1y1 0:a+ 1:a1 0:c", Describe(source));
        Assert.Equal(Rebuilt(source, roots), Describe(source));
        var change = Assert.Single(changes);
        Assert.Equal((KumikoHierarchyChangeKind.Replace, 2, 2, 4), (change.Kind, change.StartIndex, change.RemovedCount, change.InsertedCount));
        Assert.Same(untouched, source.Rows[6].Node);
    }

    [Fact]
    public void RemovingASubtree_MatchesARebuild_AndForgetsItsNodes()
    {
        var roots = SampleTree();
        using var source = Children(roots);
        var removed = roots[0].Children[1];
        var removedChild = removed.Children[0];

        roots[0].Children.RemoveAt(1);

        Assert.Equal("0:b+ 1:b2 0:a+ 1:a1 0:c", Describe(source));
        Assert.Equal(Rebuilt(source, roots), Describe(source));
        Assert.Null(source.FindNode(removed));
        Assert.Null(source.FindNode(removedChild));

        removedChild.Children.Add(new TreeItem("ghost")); // no longer observed
        Assert.Equal("0:b+ 1:b2 0:a+ 1:a1 0:c", Describe(source));
    }

    [Fact]
    public void MovingASubtreeToAnotherParent_MatchesARebuild_AndKeepsItsExpansion()
    {
        var roots = SampleTree();
        using var source = Children(roots);
        var moved = roots[0].Children[1]; // b1 with b1x
        source.SetExpanded(moved, false);

        roots[0].Children.Remove(moved);
        roots[1].Children.Add(moved);

        Assert.Equal("0:b+ 1:b2 0:a+ 1:a1 1:b1- 0:c", Describe(source));
        Assert.Equal(Rebuilt(source, roots), Describe(source));
        Assert.Equal(1, source.FindNode(moved)!.Level);

        moved.Children.Add(new TreeItem("b1z")); // still observed under its new parent
        source.SetExpanded(moved, true);
        Assert.Equal("0:b+ 1:b2 0:a+ 1:a1 1:b1+ 2:b1x 2:b1z 0:c", Describe(source));
    }

    [Fact]
    public void MovingWithinASiblingSet_ReusesTheNodes_AndMatchesARebuild()
    {
        var roots = SampleTree();
        using var source = Children(roots);
        var b1 = source.FindNode(roots[0].Children[1]);

        roots[0].Children.Move(1, 0);

        Assert.Equal("0:b+ 1:b1+ 2:b1x 1:b2 0:a+ 1:a1 0:c", Describe(source));
        Assert.Same(b1, source.FindNode(roots[0].Children[0]));
        Assert.Equal(Rebuilt(source, roots), Describe(source));
    }

    [Fact]
    public void RootCollectionChanges_MatchARebuild()
    {
        var roots = SampleTree();
        using var source = Children(roots);

        roots.Insert(1, new TreeItem("z", new TreeItem("z1")));
        roots.RemoveAt(0);
        roots.Move(0, 2);

        Assert.Equal("0:a+ 1:a1 0:c 0:z+ 1:z1", Describe(source));
        Assert.Equal(Rebuilt(source, roots), Describe(source));
    }

    [Fact]
    public void IncrementalUpdates_UnderSortAndFilter_MatchARebuild()
    {
        var roots = SampleTree();
        using var source = Children(roots);
        source.SortComparer = s_byName;
        source.Filter = i => i.ToString()!.Contains('1', StringComparison.Ordinal) || i.ToString() == "c";
        Assert.Equal("0:a+ 1:a1 0:b+ 1:b1+ 2:b1x 0:c", Describe(source));

        roots[0].Children.Add(new TreeItem("b0", new TreeItem("b01"))); // a match below a non-match
        Assert.Equal(Rebuilt(source, roots), Describe(source));

        roots[2].Children.Add(new TreeItem("nope"));                    // a non-match under a match
        Assert.Equal(Rebuilt(source, roots), Describe(source));

        roots[1].Children.Clear();                                    // a's only match goes, so a goes
        Assert.Equal("0:b+ 1:b0+ 2:b01 1:b1+ 2:b1x 0:c", Describe(source));
        Assert.Equal(Rebuilt(source, roots), Describe(source));

        roots[1].Children.Add(new TreeItem("a9"));                     // and comes back with a new match
        Assert.Equal(Rebuilt(source, roots), Describe(source));
    }

    [Theory]
    [InlineData(1, false, false)]
    [InlineData(2, true, false)]
    [InlineData(3, false, true)]
    [InlineData(4, true, true)]
    public void RandomEdits_AlwaysMatchARebuild(int seed, bool sorted, bool filtered)
    {
        var random = new Random(seed);
        int next = 0;
        var roots = new ObservableCollection<TreeItem>();
        var all = new List<TreeItem>();
        TreeItem NewItem()
        {
            var item = new TreeItem("n" + next++.ToString("D3", System.Globalization.CultureInfo.InvariantCulture));
            all.Add(item);
            return item;
        }

        ObservableCollection<TreeItem> RandomCollection(TreeItem? exclude)
        {
            // The roots or the children of an item that is not inside `exclude` (so a move never makes a cycle).
            var candidates = all.Where(i => exclude is null || !Contains(exclude, i)).ToList();
            return candidates.Count == 0 || random.Next(4) == 0 ? roots : candidates[random.Next(candidates.Count)].Children;
        }

        for (int i = 0; i < 8; i++)
            RandomCollection(null).Add(NewItem());

        using var source = Children(roots);
        if (sorted)
            source.SortComparer = s_byNameDescending;
        if (filtered)
            source.Filter = item => item.ToString()!.EndsWith('3') || item.ToString()!.EndsWith('7');

        for (int step = 0; step < 300; step++)
        {
            var target = RandomCollection(null);
            switch (random.Next(5))
            {
                case 0 or 1:
                    target.Insert(random.Next(target.Count + 1), NewItem());
                    break;
                case 2 when target.Count > 0:
                    target.RemoveAt(random.Next(target.Count));
                    break;
                case 3 when target.Count > 1:
                    target.Move(random.Next(target.Count), random.Next(target.Count));
                    break;
                case 4:
                    var attached = all.Where(item => FindParentCollection(roots, item) is not null).ToList();
                    if (attached.Count == 0)
                        break;
                    var moved = attached[random.Next(attached.Count)];
                    FindParentCollection(roots, moved)!.Remove(moved);
                    var destination = RandomCollection(moved);
                    destination.Insert(random.Next(destination.Count + 1), moved);
                    break;
            }

            if (random.Next(6) == 0 && source.Rows.Count > 0)
            {
                var row = source.Rows[random.Next(source.Rows.Count)];
                source.SetExpanded(row.DataItem!, !row.IsExpanded);
            }

            Assert.Equal(Rebuilt(source, roots), Describe(source));
        }
    }

    private static bool Contains(TreeItem root, TreeItem item) =>
        ReferenceEquals(root, item) || root.Children.Any(c => Contains(c, item));

    private static ObservableCollection<TreeItem>? FindParentCollection(ObservableCollection<TreeItem> collection, TreeItem item)
    {
        if (collection.Contains(item))
            return collection;
        foreach (var child in collection)
        {
            if (FindParentCollection(child.Children, item) is { } found)
                return found;
        }

        return null;
    }

    [Fact]
    public void ChangesUnderACollapsedParent_RaiseNoRowChange()
    {
        var roots = SampleTree();
        using var source = Children(roots, expandAll: false);
        int changes = 0;
        source.RowsChanged += (_, _) => changes++;

        roots[0].Children[1].Children.Add(new TreeItem("hidden"));

        Assert.Equal(0, changes);
        source.ExpandAll();
        Assert.Contains("2:hidden", Describe(source), StringComparison.Ordinal);
    }

    [Fact]
    public void ReplacingAChildCollection_IsObservedAfterRefresh()
    {
        var roots = SampleTree();
        using var source = Children(roots);
        roots[2].Children = new ObservableCollection<TreeItem> { new("c1") };

        source.Refresh();
        roots[2].Children.Add(new TreeItem("c2"));

        Assert.EndsWith("0:c+ 1:c1 1:c2", Describe(source), StringComparison.Ordinal);
    }

    [Fact]
    public void Dispose_StopsObserving()
    {
        var roots = SampleTree();
        var source = Children(roots);
        source.Dispose();
        int changes = 0;
        source.RowsChanged += (_, _) => changes++;

        roots.Add(new TreeItem("late"));
        roots[0].Children.Add(new TreeItem("late2"));

        Assert.Equal(0, changes);
    }

    // ---- background build ----------------------------------------------------------------------------------

    [Fact]
    public async Task RefreshAsync_ReadsOnAWorker_AndAppliesOnTheCallingThread()
    {
        using var ui = new TestUiThread();
        var roots = SampleTree();
        var readThreads = new HashSet<int>();
        int appliedOn = -1;
        var source = ui.Invoke(() =>
        {
            var s = new KumikoHierarchySource(KumikoHierarchyBinding.FromChildren(i =>
            {
                lock (readThreads)
                    readThreads.Add(Environment.CurrentManagedThreadId);
                return ((TreeItem)i).Children;
            }));
            s.ExpandAll();
            s.ItemsSource = roots;
            s.RowsChanged += (_, _) => appliedOn = Environment.CurrentManagedThreadId;
            roots.Add(new TreeItem("d")); // observed, applied incrementally
            lock (readThreads)
                readThreads.Clear();
            return s;
        });

        await ui.Invoke(() => source.RefreshAsync());

        Assert.Equal("0:b+ 1:b2 1:b1+ 2:b1x 0:a+ 1:a1 0:c 0:d", ui.Invoke(() => Describe(source)));
        Assert.NotEmpty(readThreads);
        Assert.DoesNotContain(ui.ManagedThreadId, readThreads);
        Assert.Equal(ui.ManagedThreadId, appliedOn);
        ui.Invoke(source.Dispose);
    }

    [Fact]
    public async Task RefreshAsync_KeepsExpansionChangedWhileItRuns_AndIsSupersededByRefresh()
    {
        using var ui = new TestUiThread();
        var roots = SampleTree();
        using var gate = new ManualResetEventSlim(false);
        var source = ui.Invoke(() => new KumikoHierarchySource(KumikoHierarchyBinding.FromChildren(i =>
        {
            if (Environment.CurrentManagedThreadId != ui.ManagedThreadId)
                gate.Wait(TimeSpan.FromSeconds(10)); // worker reads wait for the test
            return ((TreeItem)i).Children;
        }))
        { ItemsSource = roots });
        Assert.Equal("0:b- 0:a- 0:c", ui.Invoke(() => Describe(source)));

        var pending = ui.Invoke(() => source.RefreshAsync());
        ui.Invoke(() => source.SetExpanded(roots[1], true)); // made while the build runs
        gate.Set();
        await pending;
        Assert.Equal("0:b- 0:a+ 1:a1 0:c", ui.Invoke(() => Describe(source)));

        gate.Reset();
        var superseded = ui.Invoke(() => source.RefreshAsync());
        ui.Invoke(() =>
        {
            roots.RemoveAt(2);         // held back: a build is running
            source.Refresh();          // supersedes it and reads the removal
            roots[0].Children.Clear(); // held back again: the superseded build still runs
        });
        Assert.Equal("0:b- 0:a+ 1:a1", ui.Invoke(() => Describe(source)));
        gate.Set();
        await superseded;
        Assert.Equal("0:b 0:a+ 1:a1", ui.Invoke(() => Describe(source)));
        ui.Invoke(source.Dispose);
    }

    [Fact]
    public async Task RefreshAsync_CanBeCanceled_AndKeepsTheCurrentRows()
    {
        using var source = Children(SampleTree());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.RefreshAsync(cts.Token));
        Assert.Equal("0:b+ 1:b2 1:b1+ 2:b1x 0:a+ 1:a1 0:c", Describe(source));
    }

    // ---- argument checks -----------------------------------------------------------------------------------

    [Fact]
    public void Factories_RejectMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => KumikoHierarchyBinding.FromChildren(null!));
        Assert.Throws<ArgumentNullException>(() => KumikoHierarchyBinding.FromParentId(null!, _ => null));
        Assert.Throws<ArgumentException>(() => KumikoHierarchyBinding.FromChildrenProperty(""));
        Assert.Throws<ArgumentException>(() => KumikoHierarchyBinding.FromParentIdProperties("Id", ""));
        Assert.Throws<ArgumentNullException>(() => new KumikoHierarchySource(null!));
        Assert.Equal(KumikoHierarchyShape.ChildCollection, KumikoHierarchyBinding.FromChildrenProperty("Children").Shape);
        Assert.Equal(KumikoHierarchyShape.ParentId, KumikoHierarchyBinding.FromParentIdProperties("Id", "ParentId").Shape);
    }

    [Fact]
    public void UnknownItem_HasNoNode_AndExpandToReturnsFalse()
    {
        using var source = Children(SampleTree());

        Assert.Null(source.FindNode(new TreeItem("x")));
        Assert.False(source.ExpandTo(new TreeItem("x")));
    }

    [Fact]
    public void RowEquality_IsByNode()
    {
        using var source = Children(SampleTree());

        Assert.True(source.Rows[0] == source.Rows[0]);
        Assert.True(source.Rows[0] != source.Rows[1]);
        Assert.False(source.Rows[0].Equals((object)"x"));
        Assert.Equal(0, default(KumikoHierarchyRow).GetHashCode());
        Assert.Null(default(KumikoHierarchyRow).DataItem);
    }
}

/// <summary>
/// The property-name bindings read through <see cref="KumikoAccessorRegistry"/>, so with reflection switched off (as
/// under Native AOT) they still work for types with source-generated accessors.
/// </summary>
[Collection(nameof(ReflectionSwitchCollection))]
public sealed class KumikoHierarchyGeneratedAccessorTests : IDisposable
{
    public KumikoHierarchyGeneratedAccessorTests() =>
        AppContext.SetSwitch(KumikoAccessorRegistry.ReflectionSwitchName, false);

    public void Dispose() =>
        AppContext.SetSwitch(KumikoAccessorRegistry.ReflectionSwitchName, true);

    [Fact]
    public void ChildrenProperty_UsesTheGeneratedAccessor()
    {
        using var source = new KumikoHierarchySource(KumikoHierarchyBinding.FromChildrenProperty("Children"));
        source.ExpandAll();
        source.ItemsSource = new[] { new TreeItem("r", new TreeItem("r1", new TreeItem("r11"))) };

        Assert.Equal(new[] { "r", "r1", "r11" }, source.Rows.Select(r => r.DataItem!.ToString()));
        Assert.Equal(new[] { 0, 1, 2 }, source.Rows.Select(r => r.Level));
    }

    [Fact]
    public void ParentIdProperties_UseTheGeneratedAccessors()
    {
        using var source = new KumikoHierarchySource(KumikoHierarchyBinding.FromParentIdProperties("Id", "ParentId"));
        source.ExpandAll();
        source.ItemsSource = new[] { new FlatItem(2, 1, "child"), new FlatItem(1, null, "parent") };

        Assert.Equal(new[] { "parent", "child" }, source.Rows.Select(r => r.DataItem!.ToString()));
        Assert.Empty(source.Issues);
    }
}
