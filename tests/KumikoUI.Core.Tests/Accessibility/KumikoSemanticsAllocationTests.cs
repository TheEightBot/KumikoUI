using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Kernel;
using KumikoUI.Core.Tests.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Accessibility;

/// <summary>The accessibility tree costs no allocation per frame: without one, without listeners, and while it is read (#456).</summary>
[Collection(nameof(RenderAllocationCollection))]
public class KumikoSemanticsAllocationTests
{
    private static long Least(Action frames)
    {
        for (int i = 0; i < 20; i++) frames();
        long least = long.MaxValue;
        for (int attempt = 0; attempt < 5 && least > 0; attempt++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 50; i++) frames();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        return least;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AScrollingGrid_WithoutAssistiveTechnology_AllocatesNothing(bool withTree)
    {
        var grid = new SemanticGrid(rows: 500);
        if (!withTree) grid.Tree.Dispose();
        float y = 0;
        long bytes = Least(() =>
        {
            y = y >= 300 ? 0 : y + 30;
            grid.Engine.Scroll.ScrollTo(0, y);
            grid.Draw();
            grid.Tree.Flush();
        });
        Assert.Equal(0, bytes);
        Assert.Empty(grid.Changes);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ReadingTheWholeRealizedTree_WhileScrolling_AllocatesNothing(bool grouped, bool rule)
    {
        var grid = new SemanticGrid(rows: 500, g =>
        {
            if (grouped) g.Source.AddGroupDescription(new GroupDescription("City"));
            if (!rule) return;
            g.AddColumn(new KumikoColumn { PropertyName = "check", ColumnType = KumikoColumnType.Selection, Width = 40 });
            g.Engine.Selection.CanSelectItem = static item => ((SemanticGrid.Person)item).Age != 22;
            g.Engine.Selection.Select(g.People[0]);
        });
        grid.Engine.Selection.SetCurrentCell(3, 1);
        grid.Listen();
        var buffers = Enumerable.Range(0, 4).Select(_ => new List<KumikoSemanticId>(64)).ToArray();
        int read = 0;
        void Read(KumikoSemanticId id, int depth)
        {
            if (grid.Tree.TryGetNode(id, out var node)) read += node.Name?.Length ?? 1;
            if (depth == buffers.Length) return;
            var children = buffers[depth];
            children.Clear();
            grid.Tree.GetChildren(id, children);
            for (int i = 0; i < children.Count; i++) Read(children[i], depth + 1);
        }

        float y = 0;
        long bytes = Least(() =>
        {
            y = y >= 300 ? 0 : y + 30;
            grid.Engine.Scroll.ScrollTo(0, y);
            grid.Draw();
            grid.Changes.Clear();
            grid.Tree.Flush();
            Read(grid.Tree.Root, 0);
        });
        Assert.Equal(0, bytes);
        Assert.True(read > 0);
    }
}
