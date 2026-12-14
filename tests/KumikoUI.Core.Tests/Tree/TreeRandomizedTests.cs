using System.Collections.ObjectModel;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Models;
using static KumikoUI.Core.Tests.Tree.TreeTestSource;

namespace KumikoUI.Core.Tests.Tree;

/// <summary>
/// Any sequence of changes leaves a tree source with exactly the rows a source built from scratch shows, with the same
/// nodes expanded, and an observer that only applies the notifications ends up with them too (#467).
/// </summary>
public class TreeRandomizedTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    public void IncrementalChanges_EqualAFullRebuild(int seed, bool parentIds)
    {
        var random = new Random(seed);
        int nextId = 1;
        var items = new ObservableCollection<Node>(); // the roots, or every item
        var live = new List<Node>();
        Node New() => new($"n{nextId}") { Id = nextId++, Size = random.Next(20) };
        for (int i = 0; i < 6; i++) Add(New(), null);

        var binding = parentIds
            ? KumikoHierarchyBinding.FromParentIdProperties(nameof(Node.Id), nameof(Node.ParentId))
            : KumikoHierarchyBinding.FromChildrenProperty(nameof(Node.Children));
        var source = Create(items, expanded: true, binding);
        var selection = new KumikoSelectionModel(source);
        var mirror = Rows(source);
        source.ViewChanged += (_, e) =>
        {
            if (e.Kind == KumikoViewChangeKind.Insert)
                mirror.InsertRange(e.ViewIndex, Enumerable.Range(e.ViewIndex, e.Count).Select(source.GetItem));
            else if (e.Kind == KumikoViewChangeKind.Remove)
                mirror.RemoveRange(e.ViewIndex, e.Count);
            else if (e.Kind != KumikoViewChangeKind.Redraw)
                mirror = Rows(source);
        };

        for (int step = 0; step < 400; step++)
        {
            var selected = selection.SelectedItems.Cast<Node>().FirstOrDefault();
            int kind = random.Next(12);
            Step(kind);

            var fresh = Create(items, expanded: false, binding);
            foreach (var node in live)
                fresh.SetTreeNodeExpanded(node, source.FindTreeNode(node)!.IsExpanded);
            if (source.Columns[1].SortDirection != KumikoSortDirection.None)
            {
                fresh.ToggleSort(fresh.Columns[1]);
                if (source.Columns[1].SortDirection != KumikoSortDirection.Ascending) fresh.ToggleSort(fresh.Columns[1]);
            }
            fresh.SetFilter(_filter);
            string expected = Describe(fresh);
            fresh.Dispose();

            Assert.True(expected == Describe(source), $"step {step}: expected {expected}, got {Describe(source)}");
            Assert.True(mirror.SequenceEqual(Rows(source)), $"step {step}: the notifications do not add up");
            if (kind != 11 && selected != null && live.Contains(selected) && source.IndexOfItem(selected) >= 0)
                Assert.True(selection.IsSelected(selected), $"step {step}: lost the selection");
        }

        source.Dispose();
        Assert.All(live, n => Assert.False(n.IsObserved));

        void Add(Node node, Node? parent)
        {
            live.Add(node);
            if (parentIds)
            {
                node.ParentId = parent?.Id;
                items.Insert(random.Next(items.Count + 1), node);
            }
            else
            {
                var siblings = parent?.Children ?? items;
                siblings.Insert(random.Next(siblings.Count + 1), node);
            }
        }

        void Step(int kind)
        {
            var any = live[random.Next(live.Count)];
            var siblings = parentIds ? items : random.Next(3) == 0 ? items : any.Children!;
            switch (kind)
            {
                case 0 or 1 or 2:
                    Add(New(), random.Next(4) == 0 ? null : any);
                    break;
                case 3 when siblings.Count > 1:
                    var gone = siblings[random.Next(siblings.Count)];
                    siblings.Remove(gone);
                    Forget(gone);
                    break;
                case 4 when siblings.Count > 1:
                    siblings.Move(random.Next(siblings.Count), random.Next(siblings.Count));
                    break;
                case 5 when siblings.Count > 1:
                    int at = random.Next(siblings.Count);
                    var old = siblings[at];
                    var replacement = New();
                    live.Add(replacement);
                    siblings[at] = replacement;
                    Forget(old);
                    break;
                case 6 when parentIds:
                    any.ParentId = random.Next(4) == 0 ? null : live[random.Next(live.Count)].Id; // orphans and cycles too
                    break;
                case 6:
                    var moved = any.Children!.FirstOrDefault();
                    if (moved == null) break;
                    any.Children!.Remove(moved);
                    items.Add(moved);
                    break;
                case 7:
                    source.SetTreeNodeExpanded(any, random.Next(2) == 0);
                    break;
                case 8:
                    any.Size = random.Next(20);
                    break;
                case 9:
                    source.ToggleSort(source.Columns[1]);
                    break;
                case 10:
                    int limit = random.Next(20);
                    _filter = random.Next(2) == 0 ? null : i => ((Node)i).Size >= limit;
                    source.SetFilter(_filter);
                    break;
                case 11 when source.RowCount > 0:
                    selection.SetSelectedItems([source.GetItem(random.Next(source.RowCount))]);
                    break;
            }
        }

        void Forget(Node node)
        {
            live.Remove(node);
            if (!parentIds)
                foreach (var child in node.Children!) Forget(child);
        }
    }

    private Func<object, bool>? _filter;

    private static List<object> Rows(KumikoSource source) => Enumerable.Range(0, source.RowCount).Select(source.GetItem).ToList();
}
