using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

public sealed partial class KumikoInputController
{
    // The component a column's FilterPopupFactory returned, while it is open (#353). The built-in popup is
    // _activeFilterPopup; at most one of the two is open.
    private DrawnComponent? _customFilterPopup;

    /// <summary>
    /// Raised each time a column's filter popup has opened, after <see cref="FilterPopupOpened"/>: for the built-in
    /// <see cref="DrawnFilterPopup"/> and for the component a column's <see cref="KumikoColumn.FilterPopupFactory"/>
    /// returned. <see cref="KumikoFilterPopupEventArgs.Popup"/> is the popup, so a handler can read or adjust it.
    /// <see cref="FilterPopupOpened"/> stays a plain <see cref="EventHandler"/>.
    /// </summary>
    public event EventHandler<KumikoFilterPopupEventArgs>? FilterPopupShown;

    private void RaiseFilterPopupShown(KumikoColumn column, DrawnComponent popup) =>
        FilterPopupShown?.Invoke(this, new KumikoFilterPopupEventArgs(column, popup));

    /// <summary>The text-input surface of the open custom filter popup, when the component is one (a text box).</summary>
    private ITextInputSession? CustomFilterPopupTextInput => _customFilterPopup as ITextInputSession;

    /// <summary>
    /// Opens the column's own filter popup when it has a <see cref="KumikoColumn.FilterPopupFactory"/> that returns a
    /// component, placed like the built-in popup: below the header, following it as the grid scrolls and kept inside
    /// the viewport. Returns false (nothing is open) when the column has no factory or the factory returned null.
    /// </summary>
    private bool TryShowCustomFilterPopup(
        KumikoColumn column, ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        if (column.FilterPopupFactory is not { } factory) return false;

        DrawnComponent? component = null;
        var context = new KumikoFilterPopupContext(column, dataSource, style, () =>
        {
            if (component != null && ReferenceEquals(component, _customFilterPopup))
            {
                _popupManager.Close(component); // OnPopupClosed clears it and raises FilterPopupClosed
                Redraw();
            }
        });
        component = factory(context);
        if (component == null) return false;

        CellEditorFactory.ApplyThemeToEditor(component, style);

        KumikoRect Anchor()
        {
            _popupManager.Viewport = new KumikoRect(0, 0, scroll.ViewportWidth, scroll.ViewportHeight);
            component.PopupViewport = _popupManager.Viewport; // its own drop-downs stay on screen
            float x = HeaderScreenX(column, scroll, dataSource, style);
            float popupWidth = component.Bounds.Width;
            if (x + popupWidth > scroll.ViewportWidth)
                x = scroll.ViewportWidth - popupWidth - 4;
            if (x < 0) x = 4;
            return new KumikoRect(x, style.HeaderHeight, column.Width, 0);
        }

        component.RedrawRequested += (_, _) => Redraw();
        _popupManager.Show(component, Anchor, PopupPlacement.Below);
        _customFilterPopup = component;
        component.IsFocused = true;

        KeyboardFocusRequested?.Invoke(this, EventArgs.Empty);
        FilterPopupOpened?.Invoke(this, EventArgs.Empty);
        RaiseFilterPopupShown(column, component);
        Redraw();
        return true;
    }

    /// <summary>Closes the custom filter popup, if one is open.</summary>
    private void CloseCustomFilterPopup()
    {
        if (_customFilterPopup != null)
            _popupManager.Close(_customFilterPopup);
    }

    /// <summary>The custom filter popup closed, however it closed (its own Close, Escape, a press outside, another popup).</summary>
    private void OnCustomFilterPopupClosed(DrawnComponent popup)
    {
        _customFilterPopup = null;
        popup.IsFocused = false;
        FilterPopupClosed?.Invoke(this, EventArgs.Empty);
    }
}
