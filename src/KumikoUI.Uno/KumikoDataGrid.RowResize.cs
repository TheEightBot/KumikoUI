using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Row resizing (#403): the property, the event and the measuring for a double-click. The gesture and the heights live in
/// Core (<see cref="KumikoInputController"/>, <see cref="KumikoSource.SetRowHeight"/>).
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="AllowRowResize"/> dependency property.</summary>
    public static readonly DependencyProperty AllowRowResizeProperty =
        DependencyProperty.Register(
            nameof(AllowRowResize), typeof(bool?), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._styleOptions.AllowRowResize = (bool?)e.NewValue;
                view.ApplyStyleOptions();
                view.Invalidate();
            }));

    /// <summary>
    /// Whether the user can resize a data row by dragging its bottom edge, and fit it to its content with a double-click
    /// there (a finger only in the drag handle column). Null (default) keeps the style's value (off). See the precedence
    /// rules on <see cref="KumikoDataGrid"/>. <see cref="KumikoSource.SetRowHeight"/> sets a height from code.
    /// </summary>
    public bool? AllowRowResize
    {
        get => (bool?)GetValue(AllowRowResizeProperty);
        set => SetValue(AllowRowResizeProperty, value);
    }

    /// <summary>Raised once after the user resized a row or fitted it to its content. Not for a height set from code.</summary>
    public event EventHandler<KumikoRowResizedEventArgs>? RowResized
    {
        add => _inputController.RowResized += value;
        remove => _inputController.RowResized -= value;
    }

    private void OnAutoFitRowRequested(object? sender, KumikoAutoFitRowEventArgs e)
    {
        using var measurer = new AutoFitMeasurer(ResourceCache);
        e.Height = _renderer.MeasureRowContentHeight(e.RowIndex, _dataSource, measurer.Context, _style);
    }
}
