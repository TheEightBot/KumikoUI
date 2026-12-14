namespace KumikoUI.Core.Models;

// Row details (#341): the source owns which rows show a panel, and tells its row layout when one opens or closes.
public partial class KumikoSource
{
    private KumikoRowDetails? _rowDetails;

    /// <summary>
    /// The details panels of the rows: set <see cref="KumikoRowDetails.Renderer"/> to turn them on. It belongs to this
    /// source and keeps its options when the items are replaced.
    /// </summary>
    public KumikoRowDetails RowDetails => _rowDetails ??= new KumikoRowDetails(this);

    /// <summary><see cref="RowDetails"/> when something asked for it before, else null: a grid without details creates none.</summary>
    internal KumikoRowDetails? RowDetailsOrNull => _rowDetails;

    /// <summary>The details of <paramref name="item"/> opened or closed. <paramref name="row"/> is its row, or -1 when unknown.</summary>
    internal void OnRowDetailsChanged(object item, int row)
    {
        // Before anything asked for geometry there is nothing to update
        _rowLayout?.OnItemHeightChanged(item, row >= 0 ? row : IndexOfItem(item));
        NotifyRedraw();
    }

    /// <summary>Several panels opened or closed, or what their heights depend on changed.</summary>
    internal void OnRowDetailsHeightsChanged()
    {
        _rowLayout?.OnHeightsReset();
        NotifyRedraw();
    }

    internal void NotifyRowDetailsRedraw() => NotifyRedraw();

    internal void VerifyRowDetailsAccess() => VerifyAccess();

    /// <summary>The items of the source, filtered ones included, in a copy that later changes do not touch.</summary>
    internal object[] SnapshotItems()
    {
        var items = ReadItems;
        var copy = new List<object>(items.Count);
        for (int i = 0; i < items.Count; i++)
            if (items[i] is { } item) copy.Add(item);
        return copy.ToArray();
    }
}
