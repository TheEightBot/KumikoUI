using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Accessibility;

/// <summary>A list of keyed items: the smallest control that fills a tree, with nothing of a grid in it.</summary>
internal sealed class FakeElementSource(KumikoSemanticRole rootRole = KumikoSemanticRole.List) : IKumikoElementSource
{
    public List<string> Items { get; } = [];
    public HashSet<string> Selected { get; } = [];
    public IKumikoSemanticSink? Sink { get; private set; }
    public int Polls { get; private set; }
    public List<(KumikoSemanticId Id, KumikoSemanticActions Action)> Performed { get; } = [];
    public KumikoSemanticId Focused { get; set; }
    public KumikoSemanticId Root => new(rootRole);
    public IEqualityComparer<object>? KeyComparer { get; init; }
    public KumikoRect Area { get; set; }
    public Action? Polling { get; set; }

    public static KumikoSemanticId Item(string key) => new(KumikoSemanticRole.ListItem, key);

    public void Attach(IKumikoSemanticSink? sink) => Sink = sink;

    public void Poll()
    {
        Polls++;
        Polling?.Invoke();
    }

    public bool TryGetNode(in KumikoSemanticId id, out KumikoSemanticNode node)
    {
        node = default;
        if (id.Role == rootRole)
        {
            node = new KumikoSemanticNode { Id = id, Role = rootRole };
            return true;
        }
        int index = Items.IndexOf((string)id.Key!);
        if (index < 0) return false;
        node = new KumikoSemanticNode
        {
            Id = id, Parent = Root, Role = id.Role, Name = Items[index], Actions = KumikoSemanticActions.Activate,
            Level = 2, PositionInSet = index + 1, SetSize = Items.Count,
            States = KumikoSemanticStates.Collapsed | (Selected.Contains(Items[index]) ? KumikoSemanticStates.Selected : 0),
        };
        return true;
    }

    public void GetChildren(in KumikoSemanticId parent, List<KumikoSemanticId> buffer)
    {
        if (parent.Role != rootRole) return;
        foreach (string item in Items) buffer.Add(Item(item));
    }

    public bool TryGetCollection(in KumikoSemanticId container, out KumikoCollectionInfo info)
    {
        info = new KumikoCollectionInfo
        {
            RowCount = Items.Count, ColumnCount = 1, SelectedCount = Selected.Count,
            Selection = Selected.Count > 0 ? KumikoSelectionKind.Multiple : KumikoSelectionKind.None,
        };
        return container.Role == rootRole;
    }

    public KumikoSemanticId GetItem(in KumikoSemanticId container, int row, int column) =>
        row >= 0 && row < Items.Count ? Item(Items[row]) : default;

    public void GetHeaders(in KumikoSemanticId item, KumikoHeaderAxis axis, List<KumikoSemanticId> buffer)
    {
    }

    public void GetCustomActions(in KumikoSemanticId id, List<KumikoCustomAction> buffer)
    {
    }

    public KumikoSemanticId HitTest(float x, float y) => Area.Contains(x, y) ? Root : default;

    public bool Perform(in KumikoSemanticId id, KumikoSemanticActions action, in KumikoSemanticActionArgs args)
    {
        Performed.Add((id, action));
        return true;
    }

    public void Raise(KumikoSemanticsChangeKind kind, KumikoSemanticId node = default, KumikoChangeOrigin origin = KumikoChangeOrigin.Data) =>
        Sink!.Invalidate(new KumikoSemanticsChange(kind, node, origin));
}
