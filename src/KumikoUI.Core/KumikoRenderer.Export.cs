using KumikoUI.Core.Models;

namespace KumikoUI.Core;

/// <summary>What an image export (#402) needs of a renderer of its own: the settings of the grid's, and a frame that only looks.</summary>
public sealed partial class KumikoRenderer
{
    private bool _isBusyElsewhere;

    /// <summary>
    /// Whether the frames are drawn for an export rather than a screen: they do not tell the source which rows are
    /// visible, which would make it load some.
    /// </summary>
    internal bool IsExport { get; init; }

    /// <summary>
    /// Takes over what the app set on <paramref name="other"/>: its cell, header, group header, summary and empty view
    /// renderers, and what the column headers show. While that grid is busy, this renderer draws no empty view either.
    /// </summary>
    internal void CopySettingsFrom(KumikoRenderer other)
    {
        foreach (var (type, renderer) in other._cellRenderers)
        {
            // These two belong to one renderer; its own are set up for each frame
            if (ReferenceEquals(renderer, other._selectionRenderer) || ReferenceEquals(renderer, other._detailsToggleRenderer)) continue;
            _cellRenderers[type] = renderer;
        }
        HeaderCellRenderer = other.HeaderCellRenderer;
        GroupHeaderRenderer = other.GroupHeaderRenderer;
        SummaryCellRenderer = other.SummaryCellRenderer;
        EmptyViewRenderer = other.EmptyViewRenderer;
        EmptyViewText = other.EmptyViewText;
        AllowFiltering = other.AllowFiltering;
        ShowColumnMenuButton = other.ShowColumnMenuButton;
        _isBusyElsewhere = other.IsBusy;
    }
}
