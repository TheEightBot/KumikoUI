using KumikoUI.Core.Input;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>Keyboard access to the column headers and the grouping panel (#370). The focus and its keys live in Core.</summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="AllowHeaderKeyboardNavigation"/> dependency property.</summary>
    public static readonly DependencyProperty AllowHeaderKeyboardNavigationProperty =
        DependencyProperty.Register(
            nameof(AllowHeaderKeyboardNavigation), typeof(bool), typeof(KumikoDataGrid),
            new PropertyMetadata(false, (d, e) =>
            {
                var view = (KumikoDataGrid)d;
                view._inputController.AllowHeaderKeyboardNavigation = (bool)e.NewValue;
                if (!(bool)e.NewValue) view._inputController.LeaveHeaders();
            }));

    /// <summary>
    /// Whether the keyboard can reach the column headers and the grouping panel: Ctrl/Cmd+Up, or Up on the first row, goes
    /// to the current column's header, where the arrow keys move, Enter sorts and Alt+Down opens the filter popup. It also
    /// makes Alt+Down open the current column's filter popup from the rows, and the context-menu key raise
    /// <see cref="ContextMenuRequested"/> with <see cref="KumikoContextTrigger.Keyboard"/>. Default: false.
    /// </summary>
    public bool AllowHeaderKeyboardNavigation
    {
        get => (bool)GetValue(AllowHeaderKeyboardNavigationProperty);
        set => SetValue(AllowHeaderKeyboardNavigationProperty, value);
    }
}
