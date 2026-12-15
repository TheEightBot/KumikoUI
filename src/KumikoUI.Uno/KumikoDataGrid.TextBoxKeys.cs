using KumikoUI.Core.Input;
using KumikoUI.Uno.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace KumikoUI.Uno;

/// <summary>
/// The keys that the proxy <c>TextBox</c> keeps for itself (#328, #363, #387, #350). It marks Delete, Ctrl/Cmd+A, Y and Z handled
/// before its <c>KeyDown</c> reaches the grid, and on the Uno heads it still pastes after the grid has handled Ctrl/Cmd+V, and
/// types keys that have no character on Android.
/// </summary>
public partial class KumikoDataGrid
{
    // Core has handled the paste key, and the text box is about to paste the same text.
    private bool _textBoxPasteExpected;

    private void AttachTextBoxKeys()
    {
        _inputProxy.PreviewKeyDown += OnProxyPreviewKeyDown;
        _inputProxy.BeforeTextChanging += OnProxyBeforeTextChanging;
    }

    private void DetachTextBoxKeys()
    {
        _inputProxy.PreviewKeyDown -= OnProxyPreviewKeyDown;
        _inputProxy.BeforeTextChanging -= OnProxyBeforeTextChanging;
        _textBoxPasteExpected = false;
    }

    /// <summary>
    /// With no text being edited, the keys the text box would keep go to Core first. In an editor they are left to the text box,
    /// which works on the mirrored text: its change reaches the editor as any other.
    /// </summary>
    private void OnProxyPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        _textBoxPasteExpected = false; // a new keystroke: an earlier paste has come, or the clipboard had no text
        var modifiers = InputMapping.GetLiveModifiers();
        var key = InputMapping.ToGridKey(e.Key, modifiers);
        if (_inputController.ActiveTextInput != null || !InputMapping.IsKeptByTextBox(key, modifiers)) return;
        if (_textInput.OnKeyDown(key) is { Outcome: InputMapping.ProxyKeyOutcome.Handled }) e.Handled = true;
    }

    /// <summary>Core handled <paramref name="key"/>: the text box must not paste the text a second time.</summary>
    private void ExpectTextBoxPaste(KumikoKey key)
    {
#if HAS_UNO
        _textBoxPasteExpected = key == KumikoKey.V; // WinUI's text box pastes only when the key is left unhandled
#endif
    }

    private void OnProxyBeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs e)
    {
        if (_textInput.IsWritingProxy) return;
        // Uno types a key without a character (F2, Page Down) as '\0' on Android, over the text that is selected
        bool typedNothing = e.NewText.Contains('\0');
        if (!_textBoxPasteExpected && !typedNothing) return;
        _textBoxPasteExpected = false;
        e.Cancel = true;
        QueueTextInputSync(); // the text box moves its caret to where the text would have ended
    }
}
