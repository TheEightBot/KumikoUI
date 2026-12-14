using System.ComponentModel;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

// The filter panel (#374): its Clear All button, and the shortcut that does the same.
public partial class KumikoInputController
{
    /// <summary>
    /// Raised before the filter panel clears the filters, by its button or Ctrl/Cmd+Shift+L. Set
    /// <see cref="CancelEventArgs.Cancel"/> to keep them. <see cref="KumikoSource.FilterChanging"/> follows for each
    /// filtered column; <see cref="KumikoSource.ClearAllFilters"/> called from code does not raise this event.
    /// </summary>
    public event EventHandler<CancelEventArgs>? FilterPanelClearRequested;

    /// <summary>
    /// Clears every filter as the panel's button does: commits an open edit (an invalid one stops it), asks
    /// <see cref="FilterPanelClearRequested"/>, then clears the filters and a search that hides rows, and announces it.
    /// </summary>
    private void ClearFiltersFromPanel(KumikoSelectionModel selection, KumikoSource dataSource)
    {
        if (!CommitEditBeforeViewChange(dataSource, selection)) return;
        var args = new CancelEventArgs();
        FilterPanelClearRequested?.Invoke(this, args);
        if (args.Cancel) return;

        LeaveFilterRow(dataSource, apply: false); // typing that has not filtered yet is dropped with the rest
        dataSource.ClearAllFilters();
        if (dataSource.SearchFiltersRows) dataSource.SearchText = string.Empty;
        if (!dataSource.IsFiltered) Announce(dataSource.Strings.AnnounceFiltersCleared);
        Redraw();
    }

    /// <summary>A tap released on the panel; on its button when it was pressed there too.</summary>
    private bool TryHandleFilterPanelRelease(KumikoPointerEventArgs e, HitRegion region, KumikoSelectionModel selection,
        KumikoSource dataSource)
    {
        if (region is not (HitRegion.FilterPanel or HitRegion.FilterPanelClearAll)) return false;
        e.Handled = true;
        if (region == HitRegion.FilterPanelClearAll && _pressRegion == region && AllowFiltering && dataSource.IsFiltered)
            ClearFiltersFromPanel(selection, dataSource);
        return true;
    }

    /// <summary>Ctrl/Cmd+Shift+L while the panel is shown and something is filtered; otherwise left to the page.</summary>
    private bool TryHandleFilterPanelKey(KumikoKeyEventArgs e, KumikoSelectionModel selection, KumikoStyle style,
        KumikoSource dataSource)
    {
        if (e.Key != KumikoKey.L || !e.HasCommand || !e.HasShift || e.HasAlt || !CanClearFromPanel(style, dataSource))
            return false;
        ClearFiltersFromPanel(selection, dataSource);
        e.Handled = true;
        return true;
    }

    /// <summary>Whether the panel is shown with something to clear.</summary>
    internal bool CanClearFromPanel(KumikoStyle style, KumikoSource dataSource) =>
        AllowFiltering && dataSource.IsFiltered && KumikoGridGeometry.FilterPanelHeight(style, dataSource) > 0;
}
