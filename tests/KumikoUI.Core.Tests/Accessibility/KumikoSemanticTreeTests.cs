using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Accessibility;

/// <summary>The control-neutral tree (#456): handles, merging, throttling and composition, with a source that is no grid.</summary>
public class KumikoSemanticTreeTests
{
    private sealed class Clock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void Advance(int milliseconds) => _ticks += milliseconds * TimeSpan.TicksPerMillisecond;
    }

    private static (KumikoSemanticTree Tree, FakeElementSource Source, List<KumikoSemanticsChange> Published, Clock Clock) Listening(
        params string[] items)
    {
        var source = new FakeElementSource();
        source.Items.AddRange(items);
        var clock = new Clock();
        var tree = new KumikoSemanticTree(source, clock);
        var published = new List<KumikoSemanticsChange>();
        tree.Changed += (KumikoSemanticTree _, in KumikoSemanticsChange change) => published.Add(change);
        tree.HasListeners = true;
        tree.Flush();
        published.Clear();
        return (tree, source, published, clock);
    }

    // ── Ids ───────────────────────────────────────────────────────

    [Fact]
    public void DefaultId_IsEmpty_AndDiffersFromAnIdOfTheFirstRole()
    {
        Assert.True(default(KumikoSemanticId).IsEmpty);
        Assert.False(new KumikoSemanticId(default).IsEmpty);
        Assert.NotEqual(default, new KumikoSemanticId(default));
    }

    [Fact]
    public void IdComparer_UsesTheSourcesRuleForKeys()
    {
        var source = new FakeElementSource { KeyComparer = new IgnoreCase() };
        source.Items.Add("a");
        using var tree = new KumikoSemanticTree(source);

        Assert.True(tree.IdComparer.Equals(FakeElementSource.Item("a"), FakeElementSource.Item("A")));
        Assert.Equal(tree.GetHandle(FakeElementSource.Item("a")), tree.GetHandle(FakeElementSource.Item("A")));
        Assert.False(tree.IdComparer.Equals(FakeElementSource.Item("a"), new KumikoSemanticId(KumikoSemanticRole.Button, "a")));
    }

    private sealed class IgnoreCase : IEqualityComparer<object>
    {
        public new bool Equals(object? x, object? y) => StringComparer.OrdinalIgnoreCase.Equals(x, y);
        public int GetHashCode(object obj) => StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
    }

    // ── Handles ───────────────────────────────────────────────────

    [Fact]
    public void Handles_StayWithTheirElement_AndAreNeverReused()
    {
        var (tree, source, _, _) = Listening("a", "b", "c");
        int a = tree.GetHandle(FakeElementSource.Item("a"));
        int b = tree.GetHandle(FakeElementSource.Item("b"));
        Assert.True(a > 0 && b > 0 && a != b);

        source.Items.Remove("b");
        source.Items.Reverse();
        source.Raise(KumikoSemanticsChangeKind.Structure);
        tree.Flush();

        Assert.Equal(a, tree.GetHandle(FakeElementSource.Item("a")));
        Assert.False(tree.TryGetId(b, out _));
        source.Items.Add("b");
        Assert.NotEqual(b, tree.GetHandle(FakeElementSource.Item("b")));
        Assert.True(tree.TryGetId(a, out var id));
        Assert.Equal(FakeElementSource.Item("a"), id);
    }

    [Fact]
    public void Handles_OfVanishedElements_AreReleased_WithoutListenersToo()
    {
        var source = new FakeElementSource();
        source.Items.Add("a");
        using var tree = new KumikoSemanticTree(source);
        int a = tree.GetHandle(FakeElementSource.Item("a"));
        source.Items.Clear();
        source.Raise(KumikoSemanticsChangeKind.Structure);
        tree.Flush();
        Assert.False(tree.TryGetId(a, out _));
        Assert.Equal(0, source.Polls);
    }

    [Fact]
    public void GetHandle_OfAnEmptyId_IsZero()
    {
        var (tree, _, _, _) = Listening();
        Assert.Equal(0, tree.GetHandle(default));
        Assert.False(tree.TryGetId(0, out _));
    }

    // ── Publishing ────────────────────────────────────────────────

    [Fact]
    public void WithoutListeners_NothingIsRecordedPolledOrPublished()
    {
        var source = new FakeElementSource();
        using var tree = new KumikoSemanticTree(source);
        int published = 0;
        tree.Changed += (KumikoSemanticTree _, in KumikoSemanticsChange _) => published++;
        source.Raise(KumikoSemanticsChangeKind.Value);
        tree.Flush();
        Assert.Equal((0, 0), (published, source.Polls));
        Assert.Null(tree.PendingFlushDelay);

        tree.HasListeners = true; // what was missed is covered by one change of everything
        Assert.Equal(TimeSpan.Zero, tree.PendingFlushDelay);
        tree.Flush();
        Assert.Equal(1, published);
    }

    [Fact]
    public void Changes_OfOneElement_AreMerged_AndOriginsStayApart()
    {
        var (tree, source, published, _) = Listening("a", "b");
        var a = FakeElementSource.Item("a");
        source.Raise(KumikoSemanticsChangeKind.State, a);
        source.Raise(KumikoSemanticsChangeKind.Value, a);
        source.Raise(KumikoSemanticsChangeKind.State, a, KumikoChangeOrigin.Keyboard);
        source.Raise(KumikoSemanticsChangeKind.Value, FakeElementSource.Item("b"));
        tree.Flush();

        Assert.Equal(3, published.Count);
        Assert.Contains(published, c => c.Node == a && c.Kind == (KumikoSemanticsChangeKind.State | KumikoSemanticsChangeKind.Value) &&
                                        c.Origin == KumikoChangeOrigin.Data);
        published.Clear();
        tree.Flush();
        Assert.Empty(published);
    }

    [Fact]
    public void Structure_IsPublishedFirst_AndFocusLast()
    {
        var (tree, source, published, _) = Listening("a", "b");
        source.Raise(KumikoSemanticsChangeKind.Focus, FakeElementSource.Item("b"), KumikoChangeOrigin.Keyboard);
        source.Raise(KumikoSemanticsChangeKind.Value, FakeElementSource.Item("a"));
        source.Raise(KumikoSemanticsChangeKind.Structure);
        int version = tree.Version;
        tree.Flush();
        Assert.Equal([KumikoSemanticsChangeKind.Structure, KumikoSemanticsChangeKind.Value, KumikoSemanticsChangeKind.Focus],
            published.Select(c => c.Kind));
        Assert.Equal(version + 1, tree.Version);
    }

    [Fact]
    public void ManyChanges_BecomeOneOfTheWholeControl_AndTheFocusKeepsItsOrigin()
    {
        var (tree, source, published, _) = Listening();
        source.Raise(KumikoSemanticsChangeKind.Focus, FakeElementSource.Item("0"), KumikoChangeOrigin.Keyboard);
        for (int i = 0; i < 100; i++) source.Raise(KumikoSemanticsChangeKind.Value, FakeElementSource.Item($"{i}"));
        tree.Flush();
        Assert.True(published.Count <= 34);
        Assert.Contains(published, c => c.Node.IsEmpty && (c.Kind & KumikoSemanticsChangeKind.Value) != 0);
        Assert.Equal(KumikoChangeOrigin.Keyboard, Assert.Single(published, c => (c.Kind & KumikoSemanticsChangeKind.Focus) != 0).Origin);
    }

    [Fact]
    public void ViewportChanges_ArePublishedAtMostEvery100Milliseconds_AndTheLastOneArrives()
    {
        var (tree, source, published, clock) = Listening();
        const KumikoSemanticsChangeKind scroll = KumikoSemanticsChangeKind.Structure | KumikoSemanticsChangeKind.Bounds;
        source.Raise(scroll, origin: KumikoChangeOrigin.Viewport);
        tree.Flush();
        Assert.Single(published);

        for (int i = 0; i < 5; i++)
        {
            clock.Advance(16);
            source.Raise(scroll, origin: KumikoChangeOrigin.Viewport);
            source.Raise(KumikoSemanticsChangeKind.State, FakeElementSource.Item("a"));
            tree.Flush();
        }
        Assert.Equal(6, published.Count); // the state changes were not held back
        Assert.Equal(TimeSpan.FromMilliseconds(20), tree.PendingFlushDelay);

        clock.Advance(20);
        tree.Flush();
        Assert.Equal(scroll, published[^1].Kind);
        Assert.Null(tree.PendingFlushDelay);
    }

    [Fact]
    public void Perform_RefusesWhatTheElementDoesNotOffer()
    {
        var (tree, source, _, _) = Listening("a");
        Assert.True(tree.Perform(FakeElementSource.Item("a"), KumikoSemanticActions.Activate));
        Assert.False(tree.Perform(FakeElementSource.Item("a"), KumikoSemanticActions.Remove));
        Assert.False(tree.Perform(FakeElementSource.Item("a"), KumikoSemanticActions.Activate | KumikoSemanticActions.Remove));
        Assert.False(tree.Perform(FakeElementSource.Item("gone"), KumikoSemanticActions.Activate));
        Assert.Single(source.Performed);
    }

    [Fact]
    public void GetSelection_FindsTheSelectedItems_AlsoInAComposite_AndStopsAtTheMaximum()
    {
        var list = new FakeElementSource();
        list.Items.AddRange(["a", "b", "c", "d"]);
        using var tree = new KumikoSemanticTree(new KumikoCompositeElementSource(list));
        var found = new List<KumikoSemanticId>();

        tree.GetSelection(tree.Root, 10, found);
        Assert.Empty(found);

        list.Selected.UnionWith(["b", "c", "d"]);
        tree.GetSelection(tree.Root, 10, found);
        Assert.Equal(["b", "c", "d"], found.Select(id => (string)id.Key!));

        found.Clear();
        tree.GetSelection(tree.Root, 2, found);
        Assert.Equal(["b", "c"], found.Select(id => (string)id.Key!));
    }

    [Fact]
    public void Dispose_DetachesTheSource_AndAnswersNothing()
    {
        var (tree, source, published, _) = Listening("a");
        var a = FakeElementSource.Item("a");
        int handle = tree.GetHandle(a);
        tree.Dispose();
        tree.Flush();
        Assert.Null(source.Sink);
        Assert.Empty(published);
        Assert.False(tree.TryGetNode(a, out _));
        Assert.False(tree.TryGetId(handle, out _));
        Assert.True(tree.HitTest(0, 0).IsEmpty);
    }

    [Fact]
    public void AHandlerThatStopsListening_GetsNoFurtherChanges()
    {
        var (tree, source, published, _) = Listening("a", "b");
        tree.Changed += (KumikoSemanticTree t, in KumikoSemanticsChange _) => t.HasListeners = false;
        source.Raise(KumikoSemanticsChangeKind.State, FakeElementSource.Item("a"));
        source.Raise(KumikoSemanticsChangeKind.State, FakeElementSource.Item("b"));
        tree.Flush();
        Assert.Single(published);
    }

    [Fact]
    public void Announcements_AreForwarded()
    {
        var (tree, source, _, _) = Listening();
        var said = new List<string>();
        tree.Announcement += (_, message, priority) => said.Add($"{priority}: {message}");
        source.Sink!.Announce("Saved", KumikoAnnouncementPriority.Polite);
        source.Sink!.Announce("", KumikoAnnouncementPriority.Polite);
        Assert.Equal(["Polite: Saved"], said);
    }

    // ── Composition ───────────────────────────────────────────────

    [Fact]
    public void Composite_KeepsEqualIdsOfTwoSourcesApart()
    {
        var pane = new FakeElementSource(KumikoSemanticRole.Pane);
        var left = new FakeElementSource { Area = new KumikoRect(0, 0, 50, 50) };
        var right = new FakeElementSource { Area = new KumikoRect(50, 0, 50, 50) };
        left.Items.Add("same");
        right.Items.Add("same");
        var all = new KumikoCompositeElementSource(pane);
        all.Mount(pane.Root, left);
        all.Mount(pane.Root, right);
        using var tree = new KumikoSemanticTree(all);

        var lists = new List<KumikoSemanticId>();
        tree.GetChildren(tree.Root, lists);
        Assert.Equal(2, lists.Count);
        var items = new List<KumikoSemanticId>();
        foreach (var list in lists) tree.GetChildren(list, items);
        Assert.Equal(2, items.Count);
        Assert.False(tree.IdComparer.Equals(items[0], items[1]));
        Assert.NotEqual(tree.GetHandle(items[0]), tree.GetHandle(items[1]));

        Assert.True(tree.TryGetNode(items[1], out var node));
        Assert.True(tree.IdComparer.Equals(lists[1], node.Parent));
        Assert.True(tree.TryGetNode(lists[1], out var listNode));
        Assert.True(tree.IdComparer.Equals(tree.Root, listNode.Parent));
        Assert.True(tree.Perform(items[1], KumikoSemanticActions.Activate));
        Assert.Empty(left.Performed);
        Assert.Equal(FakeElementSource.Item("same"), Assert.Single(right.Performed).Id);
        Assert.True(tree.IdComparer.Equals(lists[1], tree.HitTest(60, 10)));
    }

    [Fact]
    public void Composite_Nested_ReachesTheInnermostSource_AndForwardsItsChanges()
    {
        var pane = new FakeElementSource(KumikoSemanticRole.Pane);
        var innerPane = new FakeElementSource(KumikoSemanticRole.Pane);
        var list = new FakeElementSource();
        list.Items.Add("x");
        var inner = new KumikoCompositeElementSource(innerPane);
        inner.Mount(innerPane.Root, list);
        var outer = new KumikoCompositeElementSource(pane);
        outer.Mount(pane.Root, inner);
        using var tree = new KumikoSemanticTree(outer);
        var published = new List<KumikoSemanticsChange>();
        tree.Changed += (KumikoSemanticTree _, in KumikoSemanticsChange change) => published.Add(change);
        tree.HasListeners = true;
        tree.Flush();
        published.Clear();

        var id = tree.Root;
        for (int i = 0; i < 3; i++)
        {
            var children = new List<KumikoSemanticId>();
            tree.GetChildren(id, children);
            id = Assert.Single(children);
        }
        Assert.True(tree.TryGetNode(id, out var node));
        Assert.Equal("x", node.Name);

        list.Raise(KumikoSemanticsChangeKind.Value, FakeElementSource.Item("x"));
        tree.Flush();
        Assert.True(tree.IdComparer.Equals(id, Assert.Single(published).Node));
    }

    [Fact]
    public void Composite_Unmount_RemovesTheElements_AndTheirHandles()
    {
        var pane = new FakeElementSource(KumikoSemanticRole.Pane);
        var list = new FakeElementSource();
        list.Items.Add("x");
        var all = new KumikoCompositeElementSource(pane);
        using var tree = new KumikoSemanticTree(all);
        tree.HasListeners = true;
        all.Mount(pane.Root, list);
        var lists = new List<KumikoSemanticId>();
        tree.GetChildren(tree.Root, lists);
        int handle = tree.GetHandle(lists[0]);
        Assert.NotNull(list.Sink);
        Assert.Throws<ArgumentException>(() => all.Mount(pane.Root, list));

        Assert.True(all.Unmount(list));
        Assert.False(all.Unmount(list));
        tree.Flush();
        Assert.Null(list.Sink);
        Assert.False(tree.TryGetNode(lists[0], out _));
        Assert.False(tree.TryGetId(handle, out _));
    }

    [Fact]
    public void Composite_FocusIsTheChilds_WhileTheParentsFocusIsWhereItIsMounted()
    {
        var pane = new FakeElementSource(KumikoSemanticRole.Pane);
        pane.Items.Add("slot");
        var list = new FakeElementSource();
        list.Items.Add("x");
        list.Focused = FakeElementSource.Item("x");
        var all = new KumikoCompositeElementSource(pane);
        all.Mount(FakeElementSource.Item("slot"), list);
        using var tree = new KumikoSemanticTree(all);

        pane.Focused = FakeElementSource.Item("slot");
        Assert.Equal("x", tree.Focused.Key);
        pane.Focused = pane.Root;
        Assert.Equal(KumikoSemanticRole.Pane, tree.Focused.Role);
    }
}
