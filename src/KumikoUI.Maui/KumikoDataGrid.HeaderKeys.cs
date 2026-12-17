using KumikoUI.Core.Input;

namespace KumikoUI.Maui;

/// <summary>Keyboard access to the column headers and the grouping panel (#370). The focus and its keys live in Core.</summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="AllowHeaderKeyboardNavigation"/> bindable property.</summary>
    public static readonly BindableProperty AllowHeaderKeyboardNavigationProperty = BindableProperty.Create(
        nameof(AllowHeaderKeyboardNavigation), typeof(bool), typeof(KumikoDataGrid), false,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._inputController.AllowHeaderKeyboardNavigation = (bool)n;
            if (!(bool)n) view._inputController.LeaveHeaders();
        });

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
