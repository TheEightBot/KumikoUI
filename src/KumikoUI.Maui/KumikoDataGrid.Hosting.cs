using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui;

/// <summary>
/// The grid's side of the host kit (#451): <see cref="KumikoControlHost"/> asks it what depends on the grid's content,
/// and the grid answers here. Hosting setup (<c>UseKumikoUI</c>) is checked on handler connection.
/// </summary>
public partial class KumikoDataGrid : IKumikoControlHostOwner
{
    /// <summary>The host kit's base control the grid draws and takes pointer input through.</summary>
    internal KumikoControlHost Host => _host;

    private void EnsureHostingConfigured()
    {
        if (Handler is not null)
            KumikoUIHostingExtensions.EnsureConfigured(Handler.MauiContext?.Services);
    }

    ContentView IKumikoControlHostOwner.View => this;

    bool IKumikoControlHostOwner.HapticsEnabled => EnableHaptics; // KumikoDataGrid.Haptics.cs

    // An editor or a filter popup's search box has the caret
    bool IKumikoControlHostOwner.CaretShouldBlink => _editSession.IsEditing || _filterPopupActive;

    // The frame-time overlay must stay current, so a blink redraws everything
    bool IKumikoControlHostOwner.CaretRedrawsWholeFrame => _renderer.ShowFrameStats;

    // A long press starts a row drag on touch, or holds a header or a cell; the release that follows drops the row or asks
    // for the menu rather than canceling the press
    bool IKumikoControlHostOwner.IsDragging => _inputController.DragRowIndex >= 0 ||
        _inputController.DragColumnIndex >= 0 || _inputController.DragChip != null ||
        _inputController.FrozenDividerDrag != ColumnFreezeMode.None || _inputController.HoldsLongPress;

    bool IKumikoControlHostOwner.TryGetCaretArea(out KumikoRect area) => TryGetCaretArea(out area);

    // On desktop platforms a press takes keyboard focus, so arrow keys and Tab reach the grid. On Android and iOS a hardware
    // keyboard gets there too, but the software keyboard comes only with an edit (OnEditSessionCellBeginEdit).
    void IKumikoControlHostOwner.OnPointerPressed(float x, float y)
    {
#if WINDOWS || MACCATALYST
        FocusKeyboardInput();
#elif ANDROID
        FocusAndroidTextInputForKeys(x, y); // focus for a hardware keyboard; no soft keyboard
#elif IOS
        BeginKeyboardTap(x, y); // KumikoDataGrid.Keyboard.Apple.cs
#endif
    }

    void IKumikoControlHostOwner.OnPointerReleased(float x, float y)
    {
#if IOS
        EndKeyboardTap(x, y);
#elif ANDROID
        ReshowAndroidSoftInput(); // a tap during an edit brings back a dismissed soft keyboard
#endif
    }

    void IKumikoControlHostOwner.FocusKeyboardInput() => FocusKeyboardInput();

    // The grid follows its edit and popup events for the caret and the native text input (KumikoDataGrid.cs)
    void IKumikoControlHostOwner.OnTextInputChanged() { }

    void IKumikoControlHostOwner.OnActiveRenderModeChanged() => OnPropertyChanged(nameof(ActiveRenderMode));

    void IKumikoControlHostOwner.OnFrameRendered() => OnGridFrameRendered();
}
