using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>The saved layout of the tree grid, with the expansion of its nodes (#468).</summary>
public partial class KumikoTreeGrid
{
    /// <summary>
    /// The current layout: column order, width, visibility and freeze mode, the sort and the filters. Save it with
    /// <see cref="KumikoLayoutState.ToJson"/>.
    /// </summary>
    /// <returns>A new <see cref="KumikoLayoutState"/>, independent of the control.</returns>
    public KumikoLayoutState GetLayoutState() => GetLayoutState(null);

    /// <summary>
    /// The current layout with the parts that <paramref name="options"/> picks. <see cref="KumikoLayoutParts.GroupExpansion"/>
    /// holds which nodes are expanded, named by <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>.
    /// </summary>
    /// <param name="options">The parts to take; null takes the columns only.</param>
    /// <returns>A new <see cref="KumikoLayoutState"/>, independent of the control.</returns>
    public KumikoLayoutState GetLayoutState(KumikoLayoutCaptureOptions? options) => _grid.GetLayoutState(options);

    /// <summary>Restores the columns, the sort and the filters of a layout, as one change.</summary>
    /// <param name="state">The layout to apply.</param>
    public void ApplyLayoutState(KumikoLayoutState state) => ApplyLayoutState(state, null);

    /// <summary>
    /// Restores the parts of a layout that <paramref name="options"/> picks, as one change. Nodes and items are looked up by
    /// <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/> among the items that are bound now; the others are ignored.
    /// The expansion changes without node events. Groups in a layout of a data grid are left out.
    /// </summary>
    /// <param name="state">The layout to apply.</param>
    /// <param name="options">The parts to apply and the item key selector; null applies the columns only.</param>
    public void ApplyLayoutState(KumikoLayoutState state, KumikoLayoutCaptureOptions? options) => _grid.ApplyLayoutState(state, options);

    /// <summary>
    /// Saves the layout under <see cref="LayoutStateKey"/> now, instead of waiting for <see cref="LayoutSaveDelay"/>.
    /// </summary>
    /// <returns>A task that completes when the store has written it; a completed one when there is nothing to save.</returns>
    public Task SaveLayoutStateAsync(CancellationToken cancellationToken = default) => _grid.SaveLayoutStateAsync(cancellationToken);

    /// <summary>Raised when saving or restoring a layout by itself failed.</summary>
    public event EventHandler<KumikoLayoutStateErrorEventArgs>? LayoutStateError;

    private void InitializeLayoutEvents() => _grid.LayoutStateError += (_, e) => LayoutStateError?.Invoke(this, e);
}
