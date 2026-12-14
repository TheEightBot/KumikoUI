#pragma warning disable KUMIKOEXP002
using System.Collections.ObjectModel;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Models;
using static KumikoUI.Core.Tests.Tree.TreeTestSource;

namespace KumikoUI.Core.Tests.Tree;

/// <summary>A <see cref="KumikoSource"/> that shows a hierarchy (#461, #462) and refuses grouping (#469).</summary>
public sealed class TreeSourceTests
{
    private static Node Find(KumikoSource source, string name) =>
        (Node)source.Tree!.AllRoots.SelectMany(Walk).First(n => ((Node)n.DataItem).Name == name).DataItem;

    private static IEnumerable<KumikoHierarchyNode> Walk(KumikoHierarchyNode node) =>
        new[] { node }.Concat((node.AllChildren ?? []).SelectMany(Walk));

    [Fact]
    public void ChildCollections_BecomeRowsWithLevels()
    {
        var source = Create(Roots());
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a2 0:b+ 1:b1 0:c", Describe(source));
        Assert.Equal(8, source.RowCount);
        Assert.Equal(8, source.DataRowCount);
        Assert.Equal(8, source.ItemCount);
        Assert.Equal("a11", source.GetCellValue(2, source.Columns[0]));
        Assert.False(source.IsGroupingActive);
    }

    [Fact]
    public void CollapsedByDefault_ShowsTheRoots_AndCountsEveryItem()
    {
        var source = Create(Roots(), expanded: false);
        Assert.Equal("0:a- 0:b- 0:c", Describe(source));
        Assert.Equal(8, source.ItemCount);
    }

    [Fact]
    public void ParentIds_ByProperty_ByDelegate_AndWithARootValue()
    {
        Node[] items =
        [
            new("child") { Id = 2, ParentId = 1 },
            new("root") { Id = 1, ParentId = 0 },
            new("other") { Id = 3, ParentId = 0 },
        ];
        const string expected = "0:root+ 1:child 0:other";
        Assert.Equal(expected, Describe(Create(items, binding: KumikoHierarchyBinding.FromParentId(
            i => ((Node)i).Id, i => ((Node)i).ParentId is 0 ? null : ((Node)i).ParentId))));

        items[1].ParentId = items[2].ParentId = null;
        Assert.Equal(expected, Describe(Create(items,
            binding: KumikoHierarchyBinding.FromParentIdProperties(nameof(Node.Id), nameof(Node.ParentId)))));
    }

    [Fact]
    public void ANonListEnumerable_AndNullItems_Work()
    {
        IEnumerable<Node?> Lazy() { yield return new Node("a", new Node("b")); yield return null; }
        Assert.Equal("0:a+ 1:b", Describe(Create(Lazy())));
        Assert.Equal("", Describe(Create(Array.Empty<Node>())));
    }

    [Fact]
    public void TheBindingCanBeSetAfterTheItems_AndClearedAgain()
    {
        var roots = Roots();
        var source = new KumikoSource();
        source.SetItems(roots);
        Assert.Equal(3, source.RowCount);
        Assert.Null(source.GetTreeNode(0));

        source.HierarchyBinding = KumikoHierarchyBinding.FromChildren(i => ((Node)i).Children);
        Assert.Equal("0:a- 0:b- 0:c", Describe(source));

        source.HierarchyBinding = null;
        Assert.False(source.IsTree);
        Assert.Equal(3, source.RowCount);
        roots.Add(new Node("d"));
        Assert.Equal(4, source.RowCount);
    }

    [Fact]
    public void Sort_OrdersEachSiblingSet()
    {
        var source = Create(Roots());
        source.SetSort(source.Columns[0], KumikoSortDirection.Descending);
        Assert.Equal("0:c 0:b+ 1:b1 0:a+ 1:a2 1:a1+ 2:a12 2:a11", Describe(source));
        source.ClearSort();
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a2 0:b+ 1:b1 0:c", Describe(source));
    }

    [Fact]
    public void Filter_KeepsAncestors_AsContext()
    {
        var source = Create(Roots());
        source.SetFilter(i => ((Node)i).Name is "a12" or "c");
        Assert.Equal("0:a+? 1:a1+? 2:a12 0:c", Describe(source));
        source.SetFilter(null);
        Assert.Equal(8, source.RowCount);
    }

    [Fact]
    public void Summaries_CountMatchesOnce_WhateverIsCollapsed()
    {
        var roots = Roots();
        foreach (var n in new[] { roots[0], roots[0].Children![0], roots[1].Children![0] }) n.Size = 10;
        var source = Create(roots);
        source.AddTableSummaryRow(new TableSummaryRow
        {
            Name = "t",
            Columns = { new SummaryColumnDescription { PropertyName = nameof(Node.Size), SummaryType = SummaryType.Sum } },
        });
        string Total() => Assert.Single(source.ComputedBottomSummaries.Concat(source.ComputedTopSummaries)).Values.Values.Single();

        string all = Total();
        Assert.Contains("30", all);
        source.SetAllTreeNodesExpanded(false);
        Assert.Equal(all, Total());

        roots[1].Children![0].Size = 5; // in place, for a row that is not shown
        Assert.Contains("25", Total());

        roots[1].Children!.Add(new Node("b2") { Size = 100 });
        Assert.Contains("125", Total());

        source.SetFilter(i => ((Node)i).Name == "a1"); // "a" is context and not counted
        Assert.Contains("10", Total());
    }

    [Fact]
    public void Grouping_IsRefused()
    {
        var source = Create(Roots());
        var group = new GroupDescription(nameof(Node.Name));
        Assert.Throws<InvalidOperationException>(() => source.AddGroupDescription(group));
        Assert.Throws<InvalidOperationException>(() => source.InsertGroupDescription(0, group));
        Assert.Throws<InvalidOperationException>(() => source.SetGroupDescriptions([group]));
        Assert.Empty(source.GroupDescriptions);
        source.SetGroupDescriptions(null);
        source.ClearGroupDescriptions();
        Assert.Equal(8, source.RowCount);

        var grouped = new KumikoSource();
        grouped.AddGroupDescription(group);
        var binding = KumikoHierarchyBinding.FromChildrenProperty(nameof(Node.Children));
        Assert.Contains("group", Assert.Throws<InvalidOperationException>(() => grouped.HierarchyBinding = binding).Message);
        Assert.False(grouped.IsTree);
    }

    [Fact]
    public void ALayoutWithGroups_LoadsWithoutThem()
    {
        var flat = new KumikoSource();
        flat.SetColumns([new KumikoColumn { PropertyName = nameof(Node.Name) }]);
        flat.AddGroupDescription(new GroupDescription(nameof(Node.Name)));
        flat.SetSort(flat.Columns[0], KumikoSortDirection.Descending);
        var layout = KumikoLayoutState.Capture(flat);

        var source = Create(Roots(), expanded: false);
        layout.ApplyTo(source);
        Assert.Empty(source.GroupDescriptions);
        Assert.Equal("0:c 0:b- 0:a-", Describe(source));
        Assert.Empty(KumikoLayoutState.Capture(source).Groups!);
    }

    [Fact]
    public void RemoteSources_AndRowRemoval_AreRefused()
    {
        var source = Create(Roots());
        Assert.Equal(KumikoRemoveResult.NotSupportedSource, source.RemoveItems([source.GetItem(0)]));
        Assert.Equal(KumikoReorderResult.NotSupportedSource, source.ReorderRow(0, 1));
    }

    [Fact]
    public void Search_WalksCollapsedRows_AndRevealsThem()
    {
        var source = Create(Roots(), expanded: false);
        source.SearchText = "1";
        Assert.Equal(4, source.SearchMatchCount); // a1 a11 a12 b1
        Assert.True(source.FindSearchMatch(CellPosition.Invalid, false, out var item, out _));
        Assert.Equal("a1", ((Node)item).Name);
        Assert.Equal(1, source.ExpandToItem(item));
        Assert.Equal("0:a+ 1:a1- 1:a2 0:b- 0:c", Describe(source));
        Assert.Equal(1, source.GetSearchMatchOrdinal(new CellPosition(1, 0)));
        Assert.True(source.FindSearchMatch(new CellPosition(3, 0), false, out item, out _));
        Assert.Equal("b1", ((Node)item).Name);
        source.ExpandToItem(item);
        Assert.Equal(4, source.GetSearchMatchOrdinal(new CellPosition(4, 0)));
    }

    // ── Expansion ────────────────────────────────────────────────

    [Fact]
    public void Toggling_InsertsAndRemovesRows_WithTheSmallestNotification()
    {
        var source = Create(Roots(), expanded: false);
        var changes = new List<string>();
        source.ViewChanged += (_, e) => changes.Add($"{e.Kind} {e.ViewIndex} {e.Count}");

        Assert.True(source.SetTreeNodeExpanded(source.GetItem(0), true));
        Assert.Equal("0:a+ 1:a1- 1:a2 0:b- 0:c", Describe(source));
        Assert.True(source.SetTreeNodeExpanded(source.GetItem(1), true));
        Assert.True(source.SetTreeNodeExpanded(source.GetItem(0), false));
        Assert.Equal("0:a- 0:b- 0:c", Describe(source));
        Assert.True(source.SetTreeNodeExpanded(source.GetItem(0), true));
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a2 0:b- 0:c", Describe(source));
        Assert.Equal(["Insert 1 2", "Insert 2 2", "Remove 1 4", "Insert 1 4"], changes);
    }

    [Fact]
    public void NodeEvents_AreRaisedInOrder_AndCanCancel()
    {
        var source = Create(Roots(), expanded: false);
        var log = new List<string>();
        bool cancel = false;
        source.TreeNodeExpanding += (_, e) => { log.Add($"expanding {e.DataItem} {e.Level} {source.RowCount}"); e.Cancel = cancel; };
        source.TreeNodeExpanded += (_, e) => log.Add($"expanded {e.DataItem} {source.RowCount}");
        source.TreeNodeCollapsing += (_, e) => { log.Add($"collapsing {e.DataItem} {source.RowCount}"); e.Cancel = cancel; };
        source.TreeNodeCollapsed += (_, e) => log.Add($"collapsed {e.DataItem} {source.RowCount}");

        var a = source.GetItem(0);
        Assert.True(source.SetTreeNodeExpanded(a, true));
        Assert.True(source.SetTreeNodeExpanded(a, true)); // already: no events
        Assert.True(source.SetTreeNodeExpanded(a, false));
        Assert.Equal(["expanding a 0 3", "expanded a 5", "collapsing a 5", "collapsed a 3"], log);

        cancel = true;
        Assert.False(source.SetTreeNodeExpanded(a, true));
        Assert.Equal(-1, source.ExpandToItem(Find(source, "a11")));
        Assert.Equal("0:a- 0:b- 0:c", Describe(source));

        log.Clear();
        Assert.True(source.SetTreeNodeExpanded(Find(source, "c"), true)); // a leaf only remembers it
        source.SetAllTreeNodesExpanded(true);
        Assert.Empty(log);
        Assert.False(source.SetTreeNodeExpanded(new Node("stranger"), true));
    }

    [Fact]
    public void ExpandAll_AndCollapseAll_AlsoApplyToLaterNodes()
    {
        var roots = Roots();
        var source = Create(roots, expanded: false);
        source.SetAllTreeNodesExpanded(true);
        Assert.Equal(8, source.RowCount);
        roots.Add(new Node("d", new Node("d1")));
        Assert.Equal(10, source.RowCount);
        source.SetAllTreeNodesExpanded(false);
        Assert.Equal(4, source.RowCount);
    }

    [Fact]
    public void ExpandToItem_ExpandsTheAncestors_OutermostFirst()
    {
        var source = Create(Roots(), expanded: false);
        var expanded = new List<string>();
        source.TreeNodeExpanded += (_, e) => expanded.Add(e.DataItem.ToString()!);
        Assert.Equal(3, source.ExpandToItem(Find(source, "a12")));
        Assert.Equal(["a", "a1"], expanded);

        source.SetFilter(i => ((Node)i).Name != "b1");
        Assert.Equal(-1, source.ExpandToItem(Find(source, "b1"))); // hidden by the filter
        Assert.Equal(-1, source.ExpandToItem(new Node("stranger")));
    }

    [Fact]
    public void CollapsingAnAncestor_MovesTheCurrentCell_AndDropsHiddenSelection()
    {
        var source = Create(Roots());
        var selection = new KumikoSelectionModel(source);
        selection.SetCurrentCell(2, 1); // a11
        selection.SetSelectedItems([source.GetItem(2), source.GetItem(7)]);

        source.SetTreeNodeExpanded(source.GetItem(0), false);

        Assert.Equal(new CellPosition(0, 1), selection.CurrentCell);
        Assert.Equal("a", selection.CurrentItem!.ToString());
        Assert.Equal(["c"], selection.SelectedItems.Select(i => i.ToString()));
        Assert.Equal([3], selection.SelectedRows);
    }

    [Fact]
    public void AutoExpandToMatches_IsForgottenWithTheFilter()
    {
        var source = Create(Roots(), expanded: false);
        source.TreeExpandsToMatches = true;
        source.SetFilter(i => ((Node)i).Name is "a12" or "b1");
        Assert.Equal("0:a+? 1:a1+? 2:a12 0:b+? 1:b1", Describe(source));
        source.SetTreeNodeExpanded(source.GetItem(0), false);
        Assert.Equal("0:a-? 0:b+? 1:b1", Describe(source));
        source.SetFilter(i => ((Node)i).Name is "a11" or "b1"); // the same filtering goes on
        Assert.Equal("0:a-? 0:b+? 1:b1", Describe(source));
        source.SetFilter(null);
        Assert.Equal("0:a- 0:b- 0:c", Describe(source));
    }

    // ── Live changes ─────────────────────────────────────────────

    [Fact]
    public void ChildChanges_UpdateTheRows_AndKeepExpansionAndSelection()
    {
        var roots = Roots();
        var source = Create(roots);
        var selection = new KumikoSelectionModel(source);
        selection.SetCurrentCell(7, 0); // c
        var changes = new List<string>();
        source.ViewChanged += (_, e) => changes.Add($"{e.Kind} {e.ViewIndex} {e.Count}");

        roots[0].Children!.Insert(0, new Node("a0"));
        Assert.Equal("0:a+ 1:a0 1:a1+ 2:a11 2:a12 1:a2 0:b+ 1:b1 0:c", Describe(source));
        roots[1].Children!.Clear();
        Assert.Equal("0:a+ 1:a0 1:a1+ 2:a11 2:a12 1:a2 0:b 0:c", Describe(source));
        roots[0].Children!.Move(0, 2);
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a2 1:a0 0:b 0:c", Describe(source));
        roots[0].Children![1] = new Node("a9");
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a9 1:a0 0:b 0:c", Describe(source));
        roots[1].Children!.Add(new Node("b7"));
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a9 1:a0 0:b+ 1:b7 0:c", Describe(source));
        roots.RemoveAt(0);
        Assert.Equal("0:b+ 1:b7 0:c", Describe(source));

        Assert.Equal("Insert 1 1", changes[0]);
        Assert.Equal("Remove 7 1", changes[1]);
        Assert.Equal("Remove 0 6", changes[^1]);
        Assert.Equal("c", selection.CurrentItem!.ToString());
        Assert.Equal(2, selection.CurrentCell.Row);
        Assert.Equal(3, source.ItemCount);
    }

    [Fact]
    public void ChangesOfHiddenNodes_AreFollowed()
    {
        var roots = Roots();
        var source = Create(roots, expanded: false);
        roots[0].Children![0].Children!.Add(new Node("a13"));
        roots[2].Children!.Add(new Node("c1")); // a leaf gets a chevron
        Assert.Equal("0:a- 0:b- 0:c-", Describe(source));
        Assert.Equal(10, source.ItemCount);
        source.SetAllTreeNodesExpanded(true);
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 2:a13 1:a2 0:b+ 1:b1 0:c+ 1:c1", Describe(source));
    }

    [Fact]
    public void ReplacingTheChildCollection_OrAParentId_MovesRows()
    {
        foreach (var binding in new[]
                 {
                     KumikoHierarchyBinding.FromChildrenProperty(nameof(Node.Children)),
                     KumikoHierarchyBinding.FromChildren(i => ((Node)i).Children),
                 })
        {
            var roots = Roots();
            var source = Create(roots, binding: binding);
            roots[1].Children = [new Node("b2"), new Node("b3")];
            Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a2 0:b+ 1:b2 1:b3 0:c", Describe(source));
            roots[1].Children!.RemoveAt(0); // the new collection is observed
            roots[0].Children = null;
            Assert.Equal("0:a 0:b+ 1:b3 0:c", Describe(source));
        }

        foreach (var binding in new[]
                 {
                     KumikoHierarchyBinding.FromParentIdProperties(nameof(Node.Id), nameof(Node.ParentId)),
                     KumikoHierarchyBinding.FromParentId(i => ((Node)i).Id, i => ((Node)i).ParentId),
                 })
        {
            ObservableCollection<Node> items =
                [new("x") { Id = 1 }, new("y") { Id = 2 }, new("z") { Id = 3, ParentId = 1 }, new("w") { Id = 4, ParentId = 3 }];
            var source = Create(items, binding: binding);
            Assert.Equal("0:x+ 1:z+ 2:w 0:y", Describe(source));
            items[2].ParentId = 2;
            Assert.Equal("0:x 0:y+ 1:z+ 2:w", Describe(source));
            items.Add(new Node("v") { Id = 5, ParentId = 1 });
            items.Remove(items[3]);
            Assert.Equal("0:x+ 1:v 0:y+ 1:z", Describe(source));
        }
    }

    [Fact]
    public void AValueThatSortsOrFilters_RebuildsTheView()
    {
        var roots = Roots();
        var source = Create(roots);
        source.SetSort(source.Columns[0], KumikoSortDirection.Ascending);
        roots[0].Name = "z";
        Assert.Equal("0:b+ 1:b1 0:c 0:z+ 1:a1+ 2:a11 2:a12 1:a2", Describe(source));
        roots[2].Children!.Add(new Node("c2"));
        roots[2].Children!.Add(new Node("c1"));
        Assert.Equal("0:b+ 1:b1 0:c+ 1:c1 1:c2 0:z+ 1:a1+ 2:a11 2:a12 1:a2", Describe(source));
    }

    [Fact]
    public void ABatch_RebuildsOnce_AndReadsAreCurrent()
    {
        var roots = Roots();
        var source = Create(roots);
        int raised = 0;
        source.ViewChanged += (_, _) => raised++;
        using (source.BeginUpdate())
        {
            for (int i = 0; i < 20; i++) roots[2].Children!.Add(new Node($"c{i}"));
            Assert.Equal(28, source.RowCount);
            source.SetTreeNodeExpanded(roots[0], false);
            Assert.Equal(24, source.RowCount);
            source.SetTreeNodeExpanded(roots[2], false);
        }
        Assert.Equal(1, raised);
        Assert.Equal("0:a- 0:b+ 1:b1 0:c-", Describe(source));
    }

    [Fact]
    public void RepeatedItems_AndCycles_DoNotStopTheTree()
    {
        var roots = Roots();
        var source = Create(roots);
        roots[2].Children!.Add(roots[0].Children![1]); // a2 twice
        Assert.Single(source.Tree!.Issues);
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a2 0:b+ 1:b1 0:c", Describe(source));
        roots[0].Children!.RemoveAt(1);
        Assert.Empty(source.Tree.Issues);
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 0:b+ 1:b1 0:c+ 1:a2", Describe(source));
    }

    // ── Lifetime and threads ─────────────────────────────────────

    [Fact]
    public void Detach_StopsObserving_AttachFollowsAgain_DisposeLeavesNothing()
    {
        var roots = Roots();
        var source = Create(roots);
        source.SetTreeNodeExpanded(roots[1], false);
        source.Detach();
        Assert.False(roots[0].IsObserved);
        roots[1].Children!.Add(new Node("b2"));
        roots.Add(new Node("d"));
        Assert.Equal(7, source.RowCount);

        source.Attach();
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a2 0:b- 0:c 0:d", Describe(source));
        var b1 = roots[1].Children![0];
        Assert.True(b1.IsObserved);
        roots[1].Children!.RemoveAt(0);
        Assert.False(b1.IsObserved); // it left the tree

        source.Dispose();
        Assert.False(roots[0].IsObserved);
        Assert.Equal(0, source.RowCount);
        roots.Add(new Node("e"));
        roots[0].Children!.Clear();
        Assert.Equal(0, source.RowCount);
    }

    [Fact]
    public void ReplacingTheItems_ForgetsTheOldOnes()
    {
        var old = Roots();
        var source = Create(old);
        source.SetItems(new ObservableCollection<Node> { new("x", new Node("y")) });
        Assert.Equal("0:x+ 1:y", Describe(source));
        old[0].Children!.Clear();
        Assert.Equal("0:x+ 1:y", Describe(source));
        Assert.False(old[0].IsObserved);
    }
}
