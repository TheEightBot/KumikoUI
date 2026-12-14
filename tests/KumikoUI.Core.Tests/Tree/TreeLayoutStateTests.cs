using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using static KumikoUI.Core.Tests.Tree.TreeTestSource;

namespace KumikoUI.Core.Tests.Tree;

/// <summary>The expansion of a tree in a saved layout (#468): by item key, through JSON, next to the other parts.</summary>
public class TreeLayoutStateTests
{
    private static KumikoLayoutCaptureOptions Options(KumikoLayoutParts parts = KumikoLayoutParts.All) =>
        new() { Parts = parts, ItemKeySelector = item => "#" + ((Node)item).Name };

    /// <summary>A layout that holds the expansion alone: the default, and the keys of the nodes in the other state.</summary>
    private static KumikoLayoutState Saved(bool expandedByDefault, params string[] keys) => new()
    {
        Columns = null,
        Groups = null,
        DefaultGroupExpanded = expandedByDefault,
        ExpandedGroups = keys.Select(k => new KumikoGroupExpansionLayoutState { Path = [new() { Value = k, ValueKind = KumikoFilterValueKind.Text }], IsExpanded = !expandedByDefault }).ToList(),
    };

    private static void AssertSaved(KumikoLayoutState state, bool expandedByDefault, params string[] keys)
    {
        Assert.Equal(expandedByDefault, state.DefaultGroupExpanded);
        Assert.Equal(keys, state.ExpandedGroups!.Select(e => Assert.Single(e.Path).Value));
        Assert.All(state.ExpandedGroups!, e => Assert.Equal(!expandedByDefault, e.IsExpanded));
        Assert.All(state.ExpandedGroups!, e => Assert.Equal("", e.Path[0].PropertyName));
    }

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
        AssertSaved(saved, expandedByDefault, "#a", "#a1");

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
        AssertSaved(KumikoLayoutState.Capture(source, Options()), expandedByDefault: true);
    }

    [Fact]
    public void UnknownKeys_AreIgnored_AndAParentIdTreeIsFoundByItsItems()
    {
        Node N(string name, int id, int? parent) => new(name) { Id = id, ParentId = parent };
        var source = Create(new[] { N("x1", 2, 1), N("x", 1, null), N("y", 3, null), N("y1", 4, 3) }, expanded: false,
            KumikoHierarchyBinding.FromParentId(i => ((Node)i).Id, i => ((Node)i).ParentId));
        KumikoLayoutState.FromJson("""
            { "version": 2, "other": 1, "defaultGroupExpanded": false, "expandedGroups": [
              { "isExpanded": true, "path": [ { "value": "#gone" } ] }, { "isExpanded": true, "path": [ { "value": "#x" } ] },
              { "isExpanded": true, "path": [ { "propertyName": "Name", "value": "#y" } ] }, { "isExpanded": true, "path": [ { "value": null } ] },
              { "isExpanded": true, "path": [ { "value": "#y" }, { "value": "#y1" } ] }, { "isExpanded": false, "path": [ { "value": "#y" } ] },
              { "isExpanded": true, "path": [] }, { "isExpanded": true, "path": null }, null ] }
            """).ApplyTo(source, Options());
        Assert.Equal("0:x+ 1:x1 0:y-", Describe(source));

        // One of the two alone leaves the other as it is.
        KumikoLayoutState.FromJson("""{ "defaultGroupExpanded": false }""").ApplyTo(source, Options());
        Assert.Equal("0:x+ 1:x1 0:y-", Describe(source));
        KumikoLayoutState.FromJson("""{ "expandedGroups": [ { "isExpanded": true, "path": [ { "value": "#y" } ] } ] }""").ApplyTo(source, Options());
        Assert.Equal("0:x- 0:y+ 1:y1", Describe(source));
        KumikoLayoutState.FromJson("""{ "defaultGroupExpanded": true }""").ApplyTo(source, Options());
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

        var collapsed = Saved(expandedByDefault: false);
        collapsed.ApplyTo(source);
        collapsed.ApplyTo(source, new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.All });
        Assert.Equal(rows, Describe(source));
        var unnamed = KumikoLayoutState.Capture(source, new KumikoLayoutCaptureOptions { Parts = KumikoLayoutParts.All }); // no selector
        Assert.Null(unnamed.ExpandedGroups);
        Assert.Null(unnamed.DefaultGroupExpanded);
        Assert.Null(KumikoLayoutState.Capture(source).ExpandedGroups);
        collapsed.ApplyTo(source, Options());
        Assert.Equal("0:a- 0:b- 0:c", Describe(source));
    }

    [Fact]
    public void AGroupedGrid_IgnoresTheNodesOfATree()
    {
        var flat = new KumikoSource();
        flat.SetColumns([new KumikoColumn { PropertyName = "Name" }]);
        flat.SetItems(Roots());
        flat.AddGroupDescription(new GroupDescription("Name"));
        Saved(expandedByDefault: true, "a").ApplyTo(flat, Options()); // "a" is a group's key too
        Assert.Equal(6, flat.RowCount); // three open groups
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
        AssertSaved(saved, expandedByDefault: false, "#b");

        Saved(expandedByDefault: false, "#a").ApplyTo(source, Options());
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
        var saved = Saved(expandedByDefault: false, "#n3");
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
