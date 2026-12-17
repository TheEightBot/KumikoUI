using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Models;
using static KumikoUI.Core.Tests.Tree.TreeTestSource;

namespace KumikoUI.Core.Tests.Tree;

/// <summary>How the hierarchy properties of the tree grid controls resolve to a binding (#462).</summary>
public class TreeGridHierarchyTests
{
    private static Node[] Flat(int? root) =>
    [
        new("x") { Id = 1, ParentId = root }, new("y") { Id = 2, ParentId = 1 }, new("z") { Id = 3, ParentId = root },
    ];

    [Fact]
    public void WithoutAnyProperty_EveryItemIsARoot_AndTheSourceIsATree()
    {
        var source = new KumikoSource();
        var hierarchy = new TreeGridHierarchy(source);
        source.SetItems(Flat(null));
        Assert.True(source.IsTree);
        Assert.Equal("0:x 0:y 0:z", Describe(source));

        hierarchy.IdPath = nameof(Node.Id); // not enough on its own
        Assert.Equal("0:x 0:y 0:z", Describe(source));
        hierarchy.ParentIdPath = nameof(Node.ParentId);
        Assert.Equal("0:x- 0:z", Describe(source));
    }

    [Theory]
    [InlineData(0)]
    [InlineData("0")]
    public void TheRootValue_MatchesByValue_OrByText(object root)
    {
        var source = new KumikoSource { TreeExpandedByDefault = true };
        _ = new TreeGridHierarchy(source) { IdPath = nameof(Node.Id), ParentIdPath = nameof(Node.ParentId), RootParentId = root };
        var items = Flat(0);
        source.SetItems(items);
        Assert.Equal("0:x+ 1:y 0:z", Describe(source));
        Assert.Empty(source.Tree!.Issues);

        items[2].ParentId = 2; // the paths are still known, so a change moves the item
        Assert.Equal("0:x+ 1:y+ 2:z", Describe(source));
        items[2].ParentId = 0;
        Assert.Equal("0:x+ 1:y 0:z", Describe(source));
    }

    [Fact]
    public void Precedence_BindingThenChildrenThenIds()
    {
        var source = new KumikoSource { TreeExpandedByDefault = true };
        var hierarchy = new TreeGridHierarchy(source) { IdPath = nameof(Node.Id), ParentIdPath = nameof(Node.ParentId) };
        source.SetItems(Roots());
        hierarchy.ChildrenPath = nameof(Node.Children);
        Assert.Equal(8, source.RowCount);
        hierarchy.Binding = KumikoHierarchyBinding.FromChildren(i => ((Node)i).Name == "a" ? ((Node)i).Children : null);
        Assert.Equal("0:a+ 1:a1 1:a2 0:b 0:c", Describe(source));
        hierarchy.Binding = null;
        Assert.Equal(8, source.RowCount);
        hierarchy.ChildrenPath = "";
        Assert.Equal(KumikoHierarchyShape.ParentId, source.HierarchyBinding!.Shape);
    }
}
