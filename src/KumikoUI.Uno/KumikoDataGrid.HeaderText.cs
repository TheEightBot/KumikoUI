using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>Wrapped column header text, and a header row that grows to fit it (#379). Both are drawn and measured in Core.</summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="HeaderTextWrap"/> dependency property.</summary>
    public static readonly DependencyProperty HeaderTextWrapProperty =
        DependencyProperty.Register(
            nameof(HeaderTextWrap), typeof(KumikoTextWrap?), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._styleOptions.HeaderTextWrap = (KumikoTextWrap?)e.NewValue;
                view.ApplyStyleOptions();
                view.Invalidate();
            }));

    /// <summary>
    /// How column header text wider than its column is laid out: one line cut with an ellipsis, or wrapped onto up to
    /// <see cref="KumikoStyle.HeaderMaxLines"/> lines. Null (the default) keeps the style's value
    /// (<see cref="KumikoStyle.HeaderTextWrap"/>, one line); a value wins over <see cref="GridStyle"/> and
    /// <see cref="Theme"/>, also after either is replaced. <see cref="KumikoColumn.HeaderTextWrap"/> sets one column.
    /// </summary>
    public KumikoTextWrap? HeaderTextWrap
    {
        get => (KumikoTextWrap?)GetValue(HeaderTextWrapProperty);
        set => SetValue(HeaderTextWrapProperty, value);
    }

    /// <summary>Identifies the <see cref="AutoHeaderHeight"/> dependency property.</summary>
    public static readonly DependencyProperty AutoHeaderHeightProperty =
        DependencyProperty.Register(
            nameof(AutoHeaderHeight), typeof(bool?), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._styleOptions.AutoHeaderHeight = (bool?)e.NewValue;
                view.ApplyStyleOptions();
                view.Invalidate();
            }));

    /// <summary>
    /// Whether the column header row grows from <see cref="HeaderHeight"/> to fit its tallest wrapped header, and shrinks
    /// back when the columns get wider. Null (the default) keeps the style's value
    /// (<see cref="KumikoStyle.AutoHeaderHeight"/>, off); a value wins over <see cref="GridStyle"/> and
    /// <see cref="Theme"/>, also after either is replaced.
    /// </summary>
    public bool? AutoHeaderHeight
    {
        get => (bool?)GetValue(AutoHeaderHeightProperty);
        set => SetValue(AutoHeaderHeightProperty, value);
    }
}
