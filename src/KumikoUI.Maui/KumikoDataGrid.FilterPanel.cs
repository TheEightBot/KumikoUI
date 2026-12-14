using System.ComponentModel;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// The filter panel (#374): a bar at the bottom of the grid that says what is filtered, with a button that clears every
/// filter. The panel, its text (<see cref="KumikoSource.GetFilterSummary"/>) and its shortcut live in Core; this file
/// binds its settings to the control. The style carries its height, colors and font
/// (<see cref="KumikoStyle.FilterPanelHeight"/>, <see cref="KumikoStyle.FilterPanelBackgroundColor"/>).
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="FilterPanelVisibility"/> bindable property.</summary>
    public static readonly BindableProperty FilterPanelVisibilityProperty = BindableProperty.Create(
        nameof(FilterPanelVisibility), typeof(KumikoFilterPanelVisibility?), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._styleOptions.FilterPanelVisibility = (KumikoFilterPanelVisibility?)n;
            view.ApplyStyleOptions();
            view.InvalidateSurface();
        });

    /// <summary>
    /// When the grid shows the filter panel: the active filters in words at its bottom, with a Clear All button;
    /// Ctrl/Cmd+Shift+L does the same while the panel is shown. Null (the default) keeps the style's value
    /// (<see cref="KumikoStyle.FilterPanelVisibility"/>, <see cref="KumikoFilterPanelVisibility.Never"/>); a value wins
    /// over <see cref="GridStyle"/> and <see cref="Theme"/>, also after either is replaced.
    /// </summary>
    public KumikoFilterPanelVisibility? FilterPanelVisibility
    {
        get => (KumikoFilterPanelVisibility?)GetValue(FilterPanelVisibilityProperty);
        set => SetValue(FilterPanelVisibilityProperty, value);
    }

    /// <summary>
    /// Raised before the filter panel clears the filters, by its button or Ctrl/Cmd+Shift+L. Set
    /// <see cref="CancelEventArgs.Cancel"/> to keep them. <see cref="FilterChanging"/> follows for each filtered column.
    /// It re-surfaces <see cref="KumikoInputController.FilterPanelClearRequested"/>.
    /// </summary>
    public event EventHandler<CancelEventArgs>? FilterPanelClearRequested
    {
        add => _inputController.FilterPanelClearRequested += value;
        remove => _inputController.FilterPanelClearRequested -= value;
    }
}
