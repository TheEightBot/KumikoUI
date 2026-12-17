#if MACCATALYST || IOS
using CoreGraphics;
using KumikoUI.Core.Input;
using UIKit;
#endif

namespace KumikoUI.Maui;

/// <summary>
/// Text input on iOS and Mac Catalyst (#40): <c>KeyInputResponder</c> implements <c>UITextInput</c> and
/// <c>AppleTextInputBridge</c> applies it to the open editor's text session (see docs/TEXT-INPUT.md). Android
/// has its own input view (KumikoDataGrid.TextInput.Android.cs, #41) and Windows the grid's platform view
/// (KumikoDataGrid.TextInput.Windows.cs, #42).
/// </summary>
public partial class KumikoDataGrid
{
    // Tells the native text input that an editor may have opened or closed, or that Core changed its text. Called
    // after a key, on a redraw request and when the keyboard focus changes; it does nothing on other platforms.
    partial void SyncNativeTextInput();

#if MACCATALYST || IOS
    private AppleTextInputBridge? _textInputBridge;

    private KeyInputResponder CreateNativeTextInput()
    {
        _textInputBridge = new AppleTextInputBridge(
            () => _inputController.ActiveTextInput,
            () => (_inputController.FilterRowEditor ?? _editSession.ActiveEditor)?.Bounds,
            SendKeyEvent);
        var responder = new KeyInputResponder(
            _textInputBridge,
            (key, modifiers) =>
            {
                var e = new KumikoKeyEventArgs { Key = key, Modifiers = modifiers };
                SendKeyEvent(e);
                return e.Handled;
            },
            () => _canvasView.Handler?.PlatformView as UIView)
        {
            Frame = new CGRect(0, 0, 0, 0),
            Alpha = 0f,
            GetZoom = () => _inputController.ZoomFactor, // the bridge measures in the drawn grid's units (#412)
            // Tab past the last (first) tab stop is left to UIKit so focus can leave the grid.
            CanHandleTab = backwards => _inputController.WouldHandleTab(_selection, _dataSource, backwards),
            // Command+F opens the search panel only when the grid allows it (#317)
            CanHandleFind = () => _inputController.AllowSearchPanel || _inputController.IsSearchPanelOpen,
            // Command+Shift+F moves to the filter row only when the grid shows it (#343)
            CanHandleFilterRow = () => _style.ShowFilterRow,
            // Command+Shift+L clears the filters only while the filter panel is shown with something to clear (#374)
            CanHandleClearFilters = () => _inputController.CanClearFromPanel(_style, _dataSource),
            // The arrows with Command or Option act on the column headers (#370), the cells (#336) and the details panels
            // (#341) only when the grid uses one of them and nothing edits text
            CanHandleArrowCommands = () => _inputController.ActiveTextInput == null &&
                (_inputController.AllowHeaderKeyboardNavigation || _selection.SelectsCells || _dataSource.RowDetailsOrNull is { IsEnabled: true }),
            // Command+Backspace deletes the selected rows only when the grid allows it and no editor is open (#328)
            CanHandleDelete = () => _inputController.CanDeleteByKey(_selection) && !_editSession.IsEditing,
            // Command+Y redoes in a text editor, or in the grid once undo is on (#363)
            CanHandleRedo = () => _inputController.ActiveTextInput != null || _editSession.UndoStack.IsEnabled,
        };
        return responder;
    }

    partial void SyncNativeTextInput()
    {
        if (_nativeKeyInput != null) _textInputBridge?.Sync();
        ReleaseKeyboardInsetAfterEdit(); // KumikoDataGrid.Keyboard.Apple.cs
    }
#endif
}
