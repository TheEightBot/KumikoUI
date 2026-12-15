#if BROWSERWASM
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
#endif
using KumikoUI.Core.Input;

namespace KumikoUI.Uno;

/// <summary>
/// Uno lets the browser zoom the page with Ctrl and the wheel, also when a control has handled the event: the grid and the page
/// around it would both zoom (#412).
/// </summary>
internal sealed partial class KumikoControlHost
{
    /// <summary>
    /// Whether Ctrl and the wheel zoom the control. While false they scroll it, and the browser zooms the page as it does
    /// everywhere else.
    /// </summary>
    internal bool ZoomsWithWheel { get; set; }

    /// <summary>Keeps the browser from zooming the page for a wheel event that zoomed the control. Does nothing on the other heads.</summary>
    partial void KeepBrowserZoom(KumikoPointerEventArgs evt);

#if BROWSERWASM
    partial void KeepBrowserZoom(KumikoPointerEventArgs evt)
    {
        if (!ZoomsWithWheel || !OperatingSystem.IsBrowser() || evt.Action != InputAction.Scroll || !evt.Handled ||
            (evt.Modifiers & (InputModifiers.Control | InputModifiers.Meta)) == 0)
            return;
        // Uno raises the pointer event from within the listener of the DOM event, which the page names while it lasts
        using var domEvent = JSHost.GlobalThis.GetPropertyAsJSObject("event");
        if (domEvent?.GetPropertyAsString("type") == "wheel") PreventDefault(domEvent);
    }

    [JSImport("globalThis.Event.prototype.preventDefault.call")]
    [SupportedOSPlatform("browser")]
    private static partial void PreventDefault(JSObject e);
#endif
}
