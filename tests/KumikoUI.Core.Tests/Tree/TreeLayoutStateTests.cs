using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using static KumikoUI.Core.Tests.Tree.TreeTestSource;

#pragma warning disable KUMIKOEXP002 // KumikoLayoutState.NodeExpansion

namespace KumikoUI.Core.Tests.Tree;

/// <summary>The expansion of a tree in a saved layout (#468): by item key, through JSON, next to the other parts.</summary>
public class TreeLayoutStateTests
{
    private static KumikoLayoutCaptureOptions Options(KumikoLayoutParts parts = KumikoLayoutParts.All) =>
        new() { Parts = parts, ItemKeySelector = item => "#" + ((Node)item).Name };

    private static KumikoLayoutState RoundTrip(KumikoLayoutState state) => KumikoLayoutState.FromJson(state.ToJson());

    private static Node Item(KumikoSource source, string name) =>
        source.SourceItems.Cast<Node>().Single(n => n.Name == name);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheExpansion_ComesBack_OnOtherInstancesOfTheItems(bool expandedByDefault)
    {
        var source = Create(Roots(), expandedByDefault);
        source.SetTreeNodeExpanded(Item(source, "a"), !expandedByDefault);
        source.SetTreeNodeExpanded(Item(source, "a1"), !expandedByDefault);
        var saved = RoundTrip(KumikoLayoutState.Capture(source, Options(KumikoLayoutParts.GroupExpansion)));
        Assert.Equal(expandedByDefault, saved.NodeExpansion!.IsExpandedByDefault);
        Assert.Equal(["#a", "#a1"], saved.NodeExpansion.Keys);
        Assert.Null(saved.ExpandedGroups);
        Assert.Null(saved.DefaultGroupExpanded);

        var other = Create(Roots(), !expandedByDefault); // another default too
        int events = 0;
        other.TreeNodeExpanded += (_, _) => events++;
        other.TreeNodeCollapsed += (_, _) => events++;
        saved.ApplyTo(other, Options());
        Assert.Equal(Describe(source), Describe(other));
        Assert.Equal(0, events);
        Item(other, "c").Children!.Add(new Node("c1", new Node("c11"))); // nodes added later start as the saved default says
        Assert.Equal(expandedByDefault, other.GetTreeNode(other.IndexOfItem(Item(other, "c")))!.IsExpanded);
    }

    [Fact]
    public void ExpandAll_IsSavedAsTheDefault()
    {
        var source = Create(Roots(), expanded: false);
        source.SetAllTreeNodesExpanded(true);
        var saved = KumikoLayoutState.Capture(source, Options()).NodeExpansion!;
        Assert.True(saved.IsExpandedByDefault);
        Assert.Empty(saved.Keys);
    }

    [Fact]
    public void UnknownKeys_AreIgnored_AndAParentIdTreeIsFoundByItsItems()
    {
        Node N(string name, int id, int? parent) => new(name) { Id = id, ParentId = parent };
        var source = Create(new[] { N("x1", 2, 1), N("x", 1, null), N("y", 3, null), N("y1", 4, 3) }, expanded: false,
            KumikoHierarchyBinding.FromParentId(i => ((Node)i).Id, i => ((Node)i).ParentId));
        KumikoLayoutState.FromJson("""{ "version": 2, "nodeExpansion": { "keys": [ "#gone", "#x", null ], "other": 1 } }""")
            .ApplyTo(source, Options());
        Assert.Equal("0:x+ 1:x1 0:y-", Describe(source));

        KumikoLayoutState.FromJson("""{ "nodeExpansion": { "isExpandedByDefault": true, "keys": null } }""").ApplyTo(source, Options());
        Assert.Equal("0:x+ 1:x1 0:y+ 1:y1", Describe(source));
    }

    [Fact]
    public void WithoutTheExpansion_ASelector_OrThePart_NothingChanges()
    {
        var source = Create(Roots());
        string rows = Describe(source);
        // Version 1, as 1.0.0 wrote it
        KumikoLayoutState.FromJson("""{ "version": 1, "columns": [ { "key": "Name", "width": 123 } ], "groups": [ { "propertyName": "Name" } ] }""")
            .ApplyTo(source, Options());
        Assert.Equal(123, source.Columns[0].Width);
        Assert.Equal(rows, Describe(source));

        var collapsed = new KumikoLayoutState { NodeExpansion = new() };
        collapsed.ApplyTo(source);
        collapsed.ApplyTo(source, new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.All });
        Assert.Equal(rows, Describe(source));
        Assert.Null(KumikoLayoutState.Capture(source, new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.All }).NodeExpansion);
        Assert.Null(KumikoLayoutState.Capture(source).NodeExpansion);
        collapsed.ApplyTo(source, Options());
        Assert.Equal("0:a- 0:b- 0:c", Describe(source));
    }

    [Fact]
    public void AFlatSource_WritesAndReadsNoNodes()
    {
        var flat = new KumikoSource();
        flat.SetItems(Roots());
        Assert.DoesNotContain("nodeExpansion", KumikoLayoutState.Capture(flat, Options()).ToJson());
        new KumikoLayoutState { NodeExpansion = new() { Keys = ["#a"] } }.ApplyTo(flat, Options());
        Assert.Equal(3, flat.RowCount);
    }

    [Fact]
    public void WhileAFilterExpandsToItsMatches_TheUsersOwnExpansionIsSavedAndRestored()
    {
        var source = Create(Roots(), expanded: false);
        source.TreeExpandsToMatches = true;
        source.SetTreeNodeExpanded(Item(source, "b"), true);
        source.SetFilter(i => ((Node)i).Name == "a11");
        Assert.Equal("0:a+? 1:a1+? 2:a11", Describe(source));
        var saved = RoundTrip(KumikoLayoutState.Capture(source, Options(KumikoLayoutParts.GroupExpansion)));
        Assert.Equal(["#b"], saved.NodeExpansion!.Keys);

        saved.NodeExpansion.Keys = ["#a"];
        saved.ApplyTo(source, Options());
        Assert.Equal("0:a+? 1:a1+? 2:a11", Describe(source));
        source.SetFilter(null);
        Assert.Equal("0:a+ 1:a1- 1:a2 0:b- 0:c", Describe(source));
    }

    [Fact]
    public void SelectionAndSort_AreRestoredWithTheExpansion()
    {
        var source = Create(Roots(), expanded: false);
        source.SetTreeNodeExpanded(Item(source, "a"), true);
        source.SetSort(source.Columns[0], KumikoSortDirection.Descending);
        var selection = new KumikoSelectionModel(source);
        selection.Select(Item(source, "a2"));
        var saved = RoundTrip(KumikoLayoutState.Capture(source, selection, new ScrollState(), new KumikoStyle(), Options()));

        var other = Create(Roots(), expanded: false);
        var otherSelection = new KumikoSelectionModel(other);
        saved.ApplyTo(other, otherSelection, Options());
        Assert.Equal("0:c 0:b- 0:a+ 1:a2 1:a1-", Describe(other));
        Assert.Equal("a2", Assert.Single(otherSelection.SelectedItems).ToString());
    }

    [Fact]
    public async Task ABackgroundRebuild_ShowsTheRestoredExpansion()
    {
        var source = Create(Enumerable.Range(0, 200).Select(i => new Node($"n{i}", new Node($"n{i}.0"))).ToList(), expanded: false);
        source.BackgroundRebuildThreshold = 1;
        var saved = new KumikoLayoutState { Columns = null, NodeExpansion = new() { Keys = ["#n3"] } };
        saved.ApplyTo(source, Options());
        for (int i = 0; i < 500 && source.IsViewUpdatePending; i++) await Task.Delay(10);
        Assert.Equal(201, source.RowCount);
        Assert.Equal("n3.0", source.GetItem(4).ToString());
    }

    [Fact]
    public void ExpandingIsAChange_ForTheAutomaticSave()
    {
        var source = Create(Roots());
        int changes = 0;
        source.TreeExpansionChanged += (_, _) => changes++;
        source.SetTreeNodeExpanded(Item(source, "a"), false);
        source.SetTreeNodeExpanded(Item(source, "a"), false); // already
        Assert.Equal(1, changes);
        source.SetAllTreeNodesExpanded(false);
        Assert.Equal(2, changes);
    }
}
