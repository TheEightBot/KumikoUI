using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Layout;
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

    /// <summary>Whether a filter popup is open, the built-in one or a column's own.</summary>
    internal bool IsFilterPopupOpen => _activeFilterPopup != null || _customFilterPopup != null;

    /// <summary>
    /// Opens the column's own filter popup when it has a <see cref="KumikoColumn.FilterPopupFactory"/> that returns a
    /// component, placed like the built-in popup: below the header, following it as the grid scrolls and kept inside
    /// the viewport. Returns false (nothing is open) when the column has no factory or the factory returned null without
    /// finishing. A factory that calls <see cref="KumikoFilterPopupContext.Apply"/> or
    /// <see cref="KumikoFilterPopupContext.Close"/> itself is done: no popup opens.
    /// </summary>
    private bool TryShowCustomFilterPopup(
        KumikoColumn column, ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        if (column.FilterPopupFactory is not { } factory) return false;

        DrawnComponent? component = null;
        bool finished = false;
        var context = new KumikoFilterPopupContext(column, dataSource, style, () =>
        {
            finished = true;
            if (component != null && ReferenceEquals(component, _customFilterPopup))
            {
                _popupManager.Close(component); // OnPopupClosed clears it and raises FilterPopupClosed
                Redraw();
            }
        });
        component = factory(context);
        if (finished)
        {
            Redraw();
            return true;
        }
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
            return new KumikoRect(x, KumikoGridGeometry.Compute(style, dataSource).ViewportHeaderBottom, column.Width, 0);
        }

        component.RedrawRequested += OnCustomFilterPopupRedraw;
        if (component is DrawnTextBox box)
        {
            box.CopyRequested += OnEditorCopyRequested;
            box.PasteRequested += OnCustomFilterPopupPaste;
        }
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
        // The app may return the same component next time: leave no handler behind
        popup.RedrawRequested -= OnCustomFilterPopupRedraw;
        if (popup is DrawnTextBox box)
        {
            box.CopyRequested -= OnEditorCopyRequested;
            box.PasteRequested -= OnCustomFilterPopupPaste;
        }
        FilterPopupClosed?.Invoke(this, EventArgs.Empty);
    }

    private void OnCustomFilterPopupRedraw(object? sender, EventArgs e) => Redraw();

    private void OnCustomFilterPopupPaste(object? sender, ClipboardRequestEventArgs e)
    {
        if (sender is DrawnTextBox box)
            ReadClipboardForPaste(e, box, static (b, text) => b.PasteText(text), static b => b);
    }

    /// <summary>
    /// A key the open custom popup left alone: Escape closes the popup, and no key reaches the grid behind it, as with the
    /// built-in popup.
    /// </summary>
    private bool TryHandleCustomFilterPopupKey(KumikoKeyEventArgs e)
    {
        if (_customFilterPopup == null) return false;
        if (e.Key == KumikoKey.Escape)
        {
            CloseCustomFilterPopup();
            Redraw();
        }
        e.Handled = true;
        return true;
    }
}
