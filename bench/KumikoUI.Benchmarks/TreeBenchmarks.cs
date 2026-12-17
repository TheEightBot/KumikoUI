using System.Collections.ObjectModel;
using BenchmarkDotNet.Attributes;
using KumikoUI.Core;
using KumikoUI.Core.Data;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Benchmarks;

/// <summary>An item of the benchmark tree: 100 roots with 10 children, each with 99 leaves (100 100 items, 3 levels).</summary>
[KumikoGridItem]
public sealed class TreeItem
{
    public string Name { get; set; } = "";
    public int Size { get; set; }
    public ObservableCollection<TreeItem>? Children { get; set; }

    public static List<TreeItem> Tree() => Enumerable.Range(0, 100).Select(r => Node($"r{r}", r, 10,
        c => Node($"r{r}.{c}", c, 99, l => new TreeItem { Name = $"r{r}.{c}.{l}", Size = (r * 7919 + c * 104729 + l * 1299709) % 1000 }))).ToList();

    public static TreeItem Node(string name, int size, int children, Func<int, TreeItem> child) =>
        new() { Name = name, Size = size, Children = new(Enumerable.Range(0, children).Select(child)) };
}

/// <summary>
/// The tree grid's data side on 100 000 items (#470), on the calling thread. A selection model listens, as in a grid, so
/// row identities are mapped too.
/// </summary>
[MemoryDiagnoser]
public class TreeBenchmarks
{
    private List<TreeItem> _items = null!;
    private KumikoSource _source = null!;
    private TreeItem _subtree = null!;
    private TreeItem _deepParent = null!;
    private bool _filtered, _descending;

    private static KumikoSource Create(List<TreeItem> items)
    {
        var source = new KumikoSource { BackgroundRebuildThreshold = int.MaxValue, TreeExpandedByDefault = true };
        source.SetColumns([
            new KumikoColumn { Header = "Name", PropertyName = nameof(TreeItem.Name) },
            new KumikoColumn { Header = "Size", PropertyName = nameof(TreeItem.Size), ColumnType = KumikoColumnType.Numeric },
        ]);
        source.HierarchyBinding = KumikoHierarchyBinding.FromChildrenProperty(nameof(TreeItem.Children));
        _ = new KumikoSelectionModel(source);
        source.SetItems(items);
        return source;
    }

    [GlobalSetup]
    public void Setup()
    {
        _items = TreeItem.Tree();
        _source = Create(_items);
        _ = _source.RowCount;
        _deepParent = _items[50].Children![5];
        _subtree = TreeItem.Node("new", 0, 10, c => TreeItem.Node($"new.{c}", c, 99, l => new TreeItem { Name = $"new.{c}.{l}" }));
    }

    /// <summary>Nodes, observation, flattening and the first view.</summary>
    [Benchmark]
    public int Build()
    {
        var source = Create(_items);
        int rows = source.RowCount;
        source.Dispose();
        return rows;
    }

    /// <summary>Collapse everything, then expand everything.</summary>
    [Benchmark]
    public int CollapseAll_ExpandAll()
    {
        _source.SetAllTreeNodesExpanded(false);
        _source.SetAllTreeNodesExpanded(true);
        return _source.RowCount;
    }

    /// <summary>One root with 1 000 rows below it.</summary>
    [Benchmark]
    public int CollapseOne_ExpandOne()
    {
        _source.SetTreeNodeExpanded(_items[50], false);
        _source.SetTreeNodeExpanded(_items[50], true);
        return _source.RowCount;
    }

    /// <summary>A subtree of 1 001 items goes into a collection at the second level, and out again.</summary>
    [Benchmark]
    public int InsertSubtree_RemoveSubtree()
    {
        _deepParent.Children!.Insert(50, _subtree);
        _deepParent.Children.RemoveAt(50);
        return _source.RowCount;
    }

    /// <summary>A filter one leaf in ten matches, with the ancestors kept; every second run clears it.</summary>
    [Benchmark]
    public int Filter_KeepingAncestors()
    {
        _filtered = !_filtered;
        _source.SetFilter(_filtered ? i => ((TreeItem)i).Size < 100 : null);
        return _source.RowCount;
    }

    /// <summary>Each sibling set sorted by a number, alternating the direction.</summary>
    [Benchmark]
    public int Sort_WithinSiblings()
    {
        _descending = !_descending;
        _source.SetSort(_source.Columns[1], _descending ? KumikoSortDirection.Descending : KumikoSortDirection.Ascending);
        return _source.RowCount;
    }
}

/// <summary>One frame of the same tree, 30 rows high, into a context that draws nothing (#470).</summary>
[MemoryDiagnoser]
public class TreeRenderBenchmarks
{
    private readonly KumikoRenderer _renderer = new();
    private readonly NoOpDrawingContext _context = new();
    private readonly KumikoStyle _style = new();
    private readonly ScrollState _scroll = new() { ViewportWidth = 1110, ViewportHeight = 40 + 30 * 36 };
    private KumikoSource _source = null!;
    private KumikoSelectionModel _selection = null!;
    private int _step;

    [GlobalSetup]
    public void Setup()
    {
        _source = new KumikoSource { TreeExpandedByDefault = true, BackgroundRebuildThreshold = int.MaxValue };
        _source.SetColumns(Enumerable.Range(0, 10).Select(i => new KumikoColumn
        {
            Header = $"C{i}", PropertyName = i == 0 ? nameof(TreeItem.Name) : nameof(TreeItem.Size), Width = 111,
        }));
        _source.HierarchyBinding = KumikoHierarchyBinding.FromChildrenProperty(nameof(TreeItem.Children));
        _selection = new KumikoSelectionModel(_source);
        _source.SetItems(TreeItem.Tree());
        for (int i = 0; i < 50; i++) Steady();
    }

    [Benchmark(Baseline = true)]
    public void Steady() => _renderer.Render(_context, _source, _scroll, _selection, _style);

    /// <summary>A row and 7 px further each frame, 200 offsets in the middle of the tree, then back.</summary>
    [Benchmark]
    public void Scrolling()
    {
        _step = (_step + 1) % 200;
        _scroll.OffsetY = 1_800_000f + _step * 43f;
        Steady();
    }
}
