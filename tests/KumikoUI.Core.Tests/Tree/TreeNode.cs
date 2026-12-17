using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using KumikoUI.Core.Data;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Tree;

/// <summary>An observable node for both binding shapes of a tree source.</summary>
[KumikoGridItem]
public sealed class Node : INotifyPropertyChanged
{
    private string _name;
    private double _size;
    private int? _parentId;
    private ObservableCollection<Node>? _children;

    public Node(string name, params Node[] children)
    {
        _name = name;
        _children = children.Length > 0 ? new ObservableCollection<Node>(children) : new ObservableCollection<Node>();
    }

    public int Id { get; set; }
    public int? ParentId { get => _parentId; set => Set(ref _parentId, value); }
    public string Name { get => _name; set => Set(ref _name, value); }
    public double Size { get => _size; set => Set(ref _size, value); }
    public ObservableCollection<Node>? Children { get => _children; set => Set(ref _children, value); }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Whether anything observes the node (leak checks).</summary>
    public bool IsObserved => PropertyChanged != null;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public override string ToString() => Name;
}

internal static class TreeTestSource
{
    /// <summary>a(a1(a11 a12) a2) b(b1) c</summary>
    public static ObservableCollection<Node> Roots() =>
    [
        new Node("a", new Node("a1", new Node("a11"), new Node("a12")), new Node("a2")),
        new Node("b", new Node("b1")),
        new Node("c"),
    ];

    public static KumikoSource Create(System.Collections.IEnumerable items, bool expanded = true, KumikoHierarchyBinding? binding = null)
    {
        var source = new KumikoSource { TreeExpandedByDefault = expanded };
        source.SetColumns(
        [
            new KumikoColumn { Header = "Name", PropertyName = nameof(Node.Name), Width = 200 },
            new KumikoColumn { Header = "Size", PropertyName = nameof(Node.Size), ColumnType = KumikoColumnType.Numeric },
        ]);
        source.HierarchyBinding = binding ?? KumikoHierarchyBinding.FromChildrenProperty(nameof(Node.Children));
        source.SetItems(items);
        return source;
    }

    /// <summary>The rows as "level:name" with "+" (expanded) or "-" (collapsed) for rows with children and "?" for context rows.</summary>
    public static string Describe(KumikoSource source)
    {
        var parts = new List<string>();
        for (int row = 0; row < source.RowCount; row++)
        {
            var node = source.GetTreeNode(row)!;
            Assert.Same(source.GetItem(row), node.DataItem);
            Assert.Equal(row, node.RowIndex);
            Assert.Equal(row, source.IndexOfItem(node.DataItem));
            Assert.False(source.IsNonDataRow(row));
            parts.Add($"{node.Level}:{node.DataItem}{(node.HasChildren ? node.IsExpanded ? "+" : "-" : "")}{(node.IsMatch ? "" : "?")}");
        }
        return string.Join(" ", parts);
    }
}
