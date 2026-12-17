using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// The filter row (#343): a row of filter cells under the column headers, in which the user types (or picks) a value to
/// filter a column by. The row, its editors and its keys live in Core; this file binds its settings to the control. The
/// style carries its height and colors (<see cref="KumikoStyle.FilterRowHeight"/>,
/// <see cref="KumikoStyle.FilterRowBackgroundColor"/>), and <see cref="KumikoColumn.ShowInFilterRow"/> leaves a column out.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="ShowFilterRow"/> dependency property.</summary>
    public static readonly DependencyProperty ShowFilterRowProperty =
        DependencyProperty.Register(
            nameof(ShowFilterRow), typeof(bool?), typeof(KumikoDataGrid),
            new PropertyMetadata(null, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._styleOptions.ShowFilterRow = (bool?)e.NewValue;
                view.ApplyStyleOptions();
                if (!view._style.ShowFilterRow) view._inputController.LeaveFilterRow(view._dataSource, apply: false);
                view.Invalidate();
            }));

    /// <summary>
    /// Whether the grid shows the filter row under its column headers. Each cell filters its column by what the user
    /// types, with the operator on its left and a clear button on its right; Ctrl/Cmd+Shift+F, or Up on the first row,
    /// moves the keyboard there. Null (the default) keeps the style's value (<see cref="KumikoStyle.ShowFilterRow"/>,
    /// off); a value wins over <see cref="GridStyle"/> and <see cref="Theme"/>, also after either is replaced.
    /// </summary>
    public bool? ShowFilterRow
    {
        get => (bool?)GetValue(ShowFilterRowProperty);
        set => SetValue(ShowFilterRowProperty, value);
    }

    /// <summary>Identifies the <see cref="FilterRowDelay"/> dependency property.</summary>
    public static readonly DependencyProperty FilterRowDelayProperty =
        DependencyProperty.Register(
            nameof(FilterRowDelay), typeof(TimeSpan), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoInputController.DefaultFilterRowDelay,
                (d, e) => ((KumikoDataGrid)d)._inputController.FilterRowDelay = (TimeSpan)e.NewValue));

    /// <summary>
    /// How long the filter row waits after the last keystroke before it filters the rows; Enter filters at once.
    /// <see cref="TimeSpan.Zero"/> filters on every keystroke. Default: 300 ms. In XAML: <c>0:0:0.3</c>.
    /// </summary>
    public TimeSpan FilterRowDelay
    {
        get => (TimeSpan)GetValue(FilterRowDelayProperty);
        set => SetValue(FilterRowDelayProperty, value);
    }
}
