using System.Collections;
using System.Collections.ObjectModel;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;
using static KumikoUI.Core.Tests.Tree.TreeTestSource;

namespace KumikoUI.Core.Tests.Tree;

/// <summary>A tree is sorted and filtered by the background view pipeline (#254, #466), and changes made meanwhile are kept.</summary>
[Collection(nameof(BackgroundRebuildCollection))]
public class TreeBackgroundTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static ObservableCollection<Node> ManyRoots(int count, int children) =>
        new(Enumerable.Range(0, count).Select(i =>
            new Node($"r{i}", Enumerable.Range(0, children).Select(c => new Node($"r{i}.{c}") { Size = -c }).ToArray()) { Size = -i }));

    private static KumikoSource NewSource(IEnumerable items, int threshold = 100)
    {
        var source = Create(items, expanded: true);
        source.BackgroundRebuildThreshold = threshold;
        return source;
    }

    private static Task Updated(TestUiThread ui, KumikoSource source) => ui.Invoke(source.WhenViewUpdatedAsync).WaitAsync(Timeout);

    private static string First(KumikoSource source, int count) =>
        string.Join(" ", Enumerable.Range(0, count).Select(r => source.GetItem(r).ToString()));

    private sealed class GateComparer : IComparer
    {
        public readonly ManualResetEventSlim Entered = new();
        public readonly ManualResetEventSlim Release = new();

        public int Compare(object? x, object? y)
        {
            Entered.Set();
            Release.Wait(Timeout);
            return Comparer<object>.Default.Compare(x, y);
        }
    }

    [Fact]
    public async Task ASort_RunsOnAWorker_AndTheOldRowsStayUntilItIsDone()
    {
        using var ui = new TestUiThread();
        var source = ui.Invoke(() => NewSource(ManyRoots(100, 3)));
        int before = ui.Invoke(() => source.BackgroundBuildsStarted);

        string during = ui.Invoke(() =>
        {
            source.ToggleSort(source.Columns[1]);
            Assert.True(source.IsViewUpdatePending);
            return First(source, 4);
        });
        await Updated(ui, source);

        Assert.Equal("r0 r0.0 r0.1 r0.2", during);
        Assert.Equal("r99 r99.2 r99.1 r99.0", ui.Invoke(() => First(source, 4)));
        Assert.Equal(before + 1, ui.Invoke(() => source.BackgroundBuildsStarted));
    }

    [Fact]
    public async Task ExpandingAndChangingDuringABuild_IsInTheNewRows()
    {
        using var ui = new TestUiThread();
        var roots = ManyRoots(100, 3);
        var source = ui.Invoke(() => NewSource(roots));
        var gate = new GateComparer();
        ui.Invoke(() =>
        {
            source.Columns[1].CustomComparer = gate;
            source.ToggleSort(source.Columns[1]);
        });
        Assert.True(gate.Entered.Wait(Timeout));

        ui.Invoke(() =>
        {
            Assert.True(source.SetTreeNodeExpanded(roots[99], false)); // only expansion: the build stays valid
            Assert.Equal(397, source.RowCount); // and the rows on screen follow at once
        });
        gate.Release.Set();
        await Updated(ui, source);
        Assert.Equal("r99 r98 r98.2", ui.Invoke(() => First(source, 3)));

        gate.Entered.Reset();
        gate.Release.Reset();
        ui.Invoke(() => source.ToggleSort(source.Columns[1])); // descending
        Assert.True(gate.Entered.Wait(Timeout));
        ui.Invoke(() =>
        {
            roots[0].Children!.Add(new Node("new") { Size = 5 });
            roots.Insert(0, new Node("top") { Size = 9 });
        });
        gate.Release.Set();
        await Updated(ui, source);
        Assert.Equal("top r0 new r0.0", ui.Invoke(() => First(source, 4)));
        Assert.Equal(399, ui.Invoke(() => source.RowCount));
    }

    [Fact]
    public async Task ReplacingTheHierarchyDuringABuild_DropsIt()
    {
        using var ui = new TestUiThread();
        var source = ui.Invoke(() => NewSource(ManyRoots(100, 3)));
        var gate = new GateComparer();
        ui.Invoke(() =>
        {
            source.Columns[1].CustomComparer = gate;
            source.ToggleSort(source.Columns[1]);
        });
        Assert.True(gate.Entered.Wait(Timeout));
        ui.Invoke(() =>
        {
            source.Columns[1].CustomComparer = null;
            source.HierarchyBinding = KumikoHierarchyBinding.FromChildren(_ => null);
        });
        gate.Release.Set();
        await Updated(ui, source);
        Assert.Equal(100, ui.Invoke(() => source.RowCount));
        Assert.Equal("r99 r98", ui.Invoke(() => First(source, 2)));
    }

    [Fact]
    public async Task ConstantChanges_NeitherFailNorStarveTheTree()
    {
        using var ui = new TestUiThread();
        var roots = ManyRoots(300, 10);
        var source = ui.Invoke(() => NewSource(roots));
        ui.Invoke(() => source.ToggleSort(source.Columns[1]));
        for (int i = 0; i < 200; i++)
        {
            int n = i;
            ui.Invoke(() =>
            {
                if (n % 3 == 0) roots[n].Children!.Clear();
                else if (n % 3 == 1) roots[n].Children!.Add(new Node("x") { Size = n });
                else source.ToggleSort(source.Columns[1]);
            });
        }
        await Updated(ui, source);

        ui.Invoke(() =>
        {
            var expected = NewSource(roots, int.MaxValue);
            for (int s = 0; s < (int)source.Columns[1].SortDirection; s++) expected.ToggleSort(expected.Columns[1]);
            Assert.Equal(source.Columns[1].SortDirection, expected.Columns[1].SortDirection);
            Assert.Equal(Describe(expected), Describe(source));
        });
    }
}
