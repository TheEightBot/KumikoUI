using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>Freezing and unfreezing columns by the user (#381). The menu items and the drag live in Core.</summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="AllowColumnFreezing"/> dependency property.</summary>
    public static readonly DependencyProperty AllowColumnFreezingProperty =
        DependencyProperty.Register(
            nameof(AllowColumnFreezing), typeof(bool), typeof(KumikoDataGrid),
            new PropertyMetadata(false, (d, e) =>
                ((KumikoDataGrid)d)._inputController.AllowColumnFreezing = (bool)e.NewValue));

    /// <summary>
    /// Whether the user can freeze and unfreeze columns: the column menu (<see cref="IsColumnMenuEnabled"/>) gets items for
    /// it, and the line beside the frozen columns can be dragged over the rows, to the edge of the last column that should
    /// be frozen. <see cref="KumikoColumn.AllowFreezing"/> leaves a column out. Default: false.
    /// </summary>
    public bool AllowColumnFreezing
    {
        get => (bool)GetValue(AllowColumnFreezingProperty);
        set => SetValue(AllowColumnFreezingProperty, value);
    }

    /// <summary>
    /// Raised after the user froze or unfroze a column, once for each column that changed. Not raised when code changes
    /// <see cref="KumikoColumn.FreezeMode"/>.
    /// </summary>
    public event EventHandler<KumikoColumnFreezeChangedEventArgs>? ColumnFreezeChanged
    {
        add => _inputController.ColumnFreezeChanged += value;
        remove => _inputController.ColumnFreezeChanged -= value;
    }
}
