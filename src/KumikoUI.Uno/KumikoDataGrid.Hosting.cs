using KumikoUI.Core.Models;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace KumikoUI.Uno;

/// <summary>
/// The grid's side of the host kit (#452): <see cref="KumikoControlHost"/> asks it what depends on the grid's content,
/// and the grid answers here.
/// </summary>
public partial class KumikoDataGrid : IKumikoControlHostOwner
{
    /// <summary>The host kit's base control the grid draws and takes pointer input through.</summary>
    internal KumikoControlHost Host => _host;

    UserControl IKumikoControlHostOwner.View => this;

    bool IKumikoControlHostOwner.HapticsEnabled => EnableHaptics; // KumikoDataGrid.Haptics.cs

    // An editor or a filter popup's search box has the caret
    bool IKumikoControlHostOwner.CaretShouldBlink => _editSession.IsEditing || _filterPopupActive;

    // A long press starts a row drag on touch, or holds a header or a cell; the release that follows drops the row or asks
    // for the menu rather than canceling the press
    bool IKumikoControlHostOwner.IsDragging => _inputController.DragRowIndex >= 0 ||
        _inputController.DragColumnIndex >= 0 || _inputController.DragChip != null ||
        _inputController.FrozenDividerDrag != ColumnFreezeMode.None || _inputController.HoldsLongPress;

    // Read while the press is handled: an edit it starts decides from it whether to show the soft keyboard
    void IKumikoControlHostOwner.OnPointerPressing(bool isTouch) => _lastPointerWasTouch = isTouch;

    // Route the keyboard to the hidden TextBox proxy for a mouse or pen, after the press was handled so it wins over a
    // focus change made meanwhile (CellEndEdit). Never for touch: it would summon the soft keyboard on every tap;
    // editing focuses the proxy on CellBeginEdit instead.
    void IKumikoControlHostOwner.OnPointerPressed(bool isTouch)
    {
        if (!isTouch) FocusKeyboardInput();
    }

    void IKumikoControlHostOwner.FocusKeyboardInput() => FocusKeyboardInput();

    // The grid follows its edit and popup events for the caret and the text-input proxy
    void IKumikoControlHostOwner.OnTextInputChanged() { }

    void IKumikoControlHostOwner.ApplyCursor(InputCursor cursor) => ProtectedCursor = cursor;

    void IKumikoControlHostOwner.OnActiveRenderModeChanged() { }

    void IKumikoControlHostOwner.OnFrameRendered() => OnGridFrameRendered();
}
