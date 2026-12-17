#if BROWSERWASM
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using KumikoUI.Core.Input;
using KumikoUI.Uno.Input;
using Windows.System;
#endif

namespace KumikoUI.Uno;

/// <summary>
/// Copy, cut and paste keys in the browser (#44, #350, #387). A focused <c>TextBox</c> is an HTML input there, and Uno leaves
/// Ctrl/Cmd+C, X and V to it: the browser copies, cuts and pastes the input's own text and no <c>KeyDown</c> is raised. The grid's
/// text box is empty while no editor is open, so the selected cells could not be copied and nothing could be pasted into them.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Starts taking the keys of the proxy while the grid is loaded. Does nothing outside the browser.</summary>
    partial void AttachBrowserClipboardKeys();

    /// <summary>Stops what <see cref="AttachBrowserClipboardKeys"/> started.</summary>
    partial void DetachBrowserClipboardKeys();

#if BROWSERWASM
    // The loaded grids. One listener for the page serves them all, so nothing is left in the page for a grid that is gone.
    private static readonly List<KumikoDataGrid> s_clipboardGrids = [];
    private static bool s_clipboardListening;

    partial void AttachBrowserClipboardKeys()
    {
        if (!OperatingSystem.IsBrowser() || s_clipboardGrids.Contains(this)) return;
        s_clipboardGrids.Add(this);
        if (s_clipboardListening) return;
        s_clipboardListening = true;
        // The capturing phase comes before the input's own listener, where Uno stops these keys.
        ListenToDocument("keydown", OnDocumentKeyDown, true);
        ListenToDocument("paste", OnDocumentPaste, true);
    }

    partial void DetachBrowserClipboardKeys() => s_clipboardGrids.Remove(this);

    private static KumikoDataGrid? FocusedClipboardGrid => s_clipboardGrids.Find(g => g._inputProxy.FocusState != FocusState.Unfocused);

    /// <summary>
    /// The browser answers Ctrl/Cmd+V, and its own menu's Paste, with this event. With no text being edited Core pastes into the
    /// cells. An editor is left to the browser, which needs no permission for it, and so is a paste that Core does
    /// not take (<c>AllowPasting</c> is false).
    /// </summary>
    [SupportedOSPlatform("browser")]
    private static void OnDocumentPaste(JSObject e)
    {
        using (e)
        {
            if (FocusedClipboardGrid is not { } grid || grid._inputController.ActiveTextInput != null) return;
            if (!grid.HandleClipboardKey(KumikoKey.V, InputModifiers.Control)) return;
            PreventDefault(e);
            StopPropagation(e);
        }
    }

    /// <summary>Ctrl/Cmd+C and X go to Core before the browser has them, and are kept from it when Core took them.</summary>
    [SupportedOSPlatform("browser")]
    private static void OnDocumentKeyDown(JSObject e)
    {
        using (e)
        {
            bool control = e.GetPropertyAsBoolean("ctrlKey"), meta = e.GetPropertyAsBoolean("metaKey");
            // With Shift or Alt the keys are the browser's own: Ctrl+Shift+C opens its developer tools
            if ((!control && !meta) || e.GetPropertyAsBoolean("shiftKey") || e.GetPropertyAsBoolean("altKey") || e.GetPropertyAsBoolean("isComposing")) return;
            var key = e.GetPropertyAsString("key") switch
            {
                "c" or "C" => KumikoKey.C,
                "x" or "X" => KumikoKey.X,
                _ => KumikoKey.None,
            };
            if (key == KumikoKey.None) return;
            if (FocusedClipboardGrid is not { } grid) return;

            var modifiers = VirtualKeyModifiers.None;
            if (control) modifiers |= VirtualKeyModifiers.Control;
            if (meta) modifiers |= VirtualKeyModifiers.Windows;
            if (!grid.HandleClipboardKey(key, InputMapping.ToInputModifiers(modifiers))) return;
            PreventDefault(e);
            StopPropagation(e);
        }
    }

    private bool HandleClipboardKey(KumikoKey key, InputModifiers modifiers) =>
        _textInput.OnKeyDown(key, modifiers) is { Outcome: InputMapping.ProxyKeyOutcome.Handled };

    [JSImport("globalThis.document.addEventListener")]
    [SupportedOSPlatform("browser")]
    private static partial void ListenToDocument(
        string type, [JSMarshalAs<JSType.Function<JSType.Object>>] Action<JSObject> listener, bool capture);

    [JSImport("globalThis.Event.prototype.preventDefault.call")]
    [SupportedOSPlatform("browser")]
    private static partial void PreventDefault(JSObject e);

    [JSImport("globalThis.Event.prototype.stopPropagation.call")]
    [SupportedOSPlatform("browser")]
    private static partial void StopPropagation(JSObject e);
#endif
}
