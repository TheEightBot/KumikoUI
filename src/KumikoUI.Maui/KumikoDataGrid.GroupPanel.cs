using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// Grouping by the user (#347): a grouping panel that is always shown, to which the user drags column headers. The panel
/// and its drags live in Core; this file binds their settings to the control. The grouping the user makes is mirrored in
/// <see cref="GroupDescriptions"/>, and <see cref="KumikoColumn.AllowGrouping"/> leaves a column out.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="ShowGroupPanel"/> bindable property.</summary>
    public static readonly BindableProperty ShowGroupPanelProperty = BindableProperty.Create(
        nameof(ShowGroupPanel), typeof(bool?), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._styleOptions.ShowGroupPanel = (bool?)n;
            view.ApplyStyleOptions();
            view.InvalidateSurface();
        });

    /// <summary>
    /// Whether the grouping panel is always shown above the header, with a hint while nothing is grouped, so the user can
    /// drag a column header to it to group the rows. Null (the default) keeps the style's value
    /// (<see cref="KumikoStyle.ShowGroupPanel"/>, off: the panel is shown only while the grid is grouped); a value wins
    /// over <see cref="GridStyle"/> and <see cref="Theme"/>, also after either is replaced.
    /// </summary>
    public bool? ShowGroupPanel
    {
        get => (bool?)GetValue(ShowGroupPanelProperty);
        set => SetValue(ShowGroupPanelProperty, value);
    }

    /// <summary>Identifies the <see cref="AllowGroupingByDrag"/> bindable property.</summary>
    public static readonly BindableProperty AllowGroupingByDragProperty = BindableProperty.Create(
        nameof(AllowGroupingByDrag), typeof(bool), typeof(KumikoDataGrid), true,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._inputController.AllowGroupingByDrag = (bool)n;
            view.InvalidateSurface();
        });

    /// <summary>
    /// Whether the user can group by dragging while <see cref="ShowGroupPanel"/> is on: drop a column header on the
    /// grouping panel to group by the column, drag a chip within the panel to change the order of the levels, or out of it
    /// to remove the level. Default: true.
    /// </summary>
    public bool AllowGroupingByDrag
    {
        get => (bool)GetValue(AllowGroupingByDragProperty);
        set => SetValue(AllowGroupingByDragProperty, value);
    }

    /// <summary>
    /// Raised when the user drops a column header on the grouping panel, before the grid groups by the column. A handler
    /// may complete the new grouping level (a <see cref="GroupDescription.KeySelector"/>, say), or cancel the drop.
    /// </summary>
    public event EventHandler<KumikoGroupDroppingEventArgs>? GroupDropping
    {
        add => _inputController.GroupDropping += value;
        remove => _inputController.GroupDropping -= value;
    }
}
