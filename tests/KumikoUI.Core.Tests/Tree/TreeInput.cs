using System.Collections;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Tree;

/// <summary>An <see cref="InputGrid"/> that shows a tree of <see cref="Node"/>s: Name 200 px wide, then Size 100.</summary>
internal static class TreeInput
{
    public const float Padding = 8f, Chevron = 14f, Gap = 6f;

    public static InputGrid Create(IEnumerable? items = null, bool expanded = true, float height = 400, Action<InputGrid>? configure = null)
    {
        var grid = new InputGrid(rows: 0, viewportHeight: height, viewportWidth: 400, configure: g =>
        {
            g.Source.SetColumns([
                new KumikoColumn { Header = "Name", PropertyName = nameof(Node.Name), Width = 200 },
                new KumikoColumn { Header = "Size", PropertyName = nameof(Node.Size), ColumnType = KumikoColumnType.Numeric, Width = 100 },
            ]);
            g.Style.IconProvider = new RecordingIconProvider();
            g.Source.TreeExpandedByDefault = expanded;
            g.Source.HierarchyBinding = KumikoHierarchyBinding.FromChildrenProperty(nameof(Node.Children));
            g.Source.SetItems(items ?? TreeTestSource.Roots());
            configure?.Invoke(g);
        });
        return grid;
    }

    public static RecordingIconProvider Icons(this InputGrid grid) => (RecordingIconProvider)grid.Style.IconProvider;

    /// <summary>The x of the middle of a row's chevron, in a first column at the left edge.</summary>
    public static float ChevronX(this InputGrid grid, int row) =>
        Padding + grid.Source.GetTreeNode(row)!.Level * grid.Style.GroupIndentWidth + Chevron / 2;

    public static void TapChevron(this InputGrid grid, int row) => grid.Tap(grid.ChevronX(row), grid.RowY(row));

    public static string Rows(this InputGrid grid) => TreeTestSource.Describe(grid.Source);
}
