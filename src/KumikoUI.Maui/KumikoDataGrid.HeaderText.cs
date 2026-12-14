using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui;

/// <summary>Wrapped column header text, and a header row that grows to fit it (#379). Both are drawn and measured in Core.</summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="HeaderTextWrap"/> bindable property.</summary>
    public static readonly BindableProperty HeaderTextWrapProperty = BindableProperty.Create(
        nameof(HeaderTextWrap), typeof(KumikoTextWrap?), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._styleOptions.HeaderTextWrap = (KumikoTextWrap?)n;
            view.ApplyStyleOptions();
            view.InvalidateSurface();
        });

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

    /// <summary>Identifies the <see cref="AutoHeaderHeight"/> bindable property.</summary>
    public static readonly BindableProperty AutoHeaderHeightProperty = BindableProperty.Create(
        nameof(AutoHeaderHeight), typeof(bool?), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._styleOptions.AutoHeaderHeight = (bool?)n;
            view.ApplyStyleOptions();
            view.InvalidateSurface();
        });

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
