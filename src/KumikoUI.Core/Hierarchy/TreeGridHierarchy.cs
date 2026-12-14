using System.Globalization;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Hierarchy;

/// <summary>
/// The hierarchy properties of the tree grid controls (#462): resolves the property paths, or the binding set in code,
/// to the one <see cref="KumikoHierarchyBinding"/> the source shows. Every host forwards its properties here, so they
/// mean the same on all of them.
/// </summary>
internal sealed class TreeGridHierarchy
{
    // A tree grid is a tree from the start: until it knows how to find children, every item is a root without any.
    private static readonly KumikoHierarchyBinding s_rootsOnly = KumikoHierarchyBinding.FromChildren(_ => null);

    private readonly KumikoSource _source;
    private string? _childrenPath;
    private string? _idPath;
    private string? _parentIdPath;
    private object? _rootParentId;
    private KumikoHierarchyBinding? _binding;

    public TreeGridHierarchy(KumikoSource source)
    {
        _source = source;
        Apply();
    }

    /// <summary>The property path of the child collection. Wins over <see cref="IdPath"/> and <see cref="ParentIdPath"/>.</summary>
    public string? ChildrenPath
    {
        get => _childrenPath;
        set => Set(ref _childrenPath, value);
    }

    /// <summary>The property path of an item's id. Needs <see cref="ParentIdPath"/>.</summary>
    public string? IdPath
    {
        get => _idPath;
        set => Set(ref _idPath, value);
    }

    /// <summary>The property path of the id of an item's parent. Needs <see cref="IdPath"/>.</summary>
    public string? ParentIdPath
    {
        get => _parentIdPath;
        set => Set(ref _parentIdPath, value);
    }

    /// <summary>The parent id that marks a root, next to null.</summary>
    public object? RootParentId
    {
        get => _rootParentId;
        set => Set(ref _rootParentId, value);
    }

    /// <summary>A binding made in code. Wins over every path.</summary>
    public KumikoHierarchyBinding? Binding
    {
        get => _binding;
        set => Set(ref _binding, value);
    }

    private void Set<T>(ref T field, T value)
    {
        if (Equals(field, value)) return;
        field = value;
        Apply();
    }

    private void Apply()
    {
        var current = _source.HierarchyBinding;
        var resolved = Resolve();
        if (!ReferenceEquals(current, resolved)) _source.HierarchyBinding = resolved;
    }

    private KumikoHierarchyBinding Resolve()
    {
        if (_binding != null) return _binding;
        if (!string.IsNullOrEmpty(_childrenPath)) return KumikoHierarchyBinding.FromChildrenProperty(_childrenPath);
        if (string.IsNullOrEmpty(_idPath) || string.IsNullOrEmpty(_parentIdPath)) return s_rootsOnly;

        string idPath = _idPath, parentIdPath = _parentIdPath;
        object? root = _rootParentId;
        return root is null
            ? KumikoHierarchyBinding.FromParentIdProperties(idPath, parentIdPath)
            : new ParentIdBinding(
                item => KumikoAccessorRegistry.GetPath(item.GetType(), idPath).GetValue(item),
                item => KumikoAccessorRegistry.GetPath(item.GetType(), parentIdPath).GetValue(item) is { } id && !IsRoot(id, root)
                    ? id
                    : null,
                EqualityComparer<object>.Default)
            {
                ReadPaths = [idPath, parentIdPath],
            };
    }

    /// <summary>
    /// Whether <paramref name="parentId"/> is the root value. XAML sets an <see cref="object"/> property to a string, so
    /// a string also matches a parent id of another type by its invariant text ("0", "-1", a GUID).
    /// </summary>
    private static bool IsRoot(object parentId, object root) =>
        parentId.Equals(root) ||
        root is string text && parentId is not string &&
        string.Equals(Convert.ToString(parentId, CultureInfo.InvariantCulture), text, StringComparison.OrdinalIgnoreCase);
}
