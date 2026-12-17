#if WINDOWS || HAS_UNO
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Point = Windows.Foundation.Point;
using Rect = Windows.Foundation.Rect;

namespace KumikoUI.Hosting.Accessibility;

/// <summary>
/// What <see cref="KumikoSemanticPeers"/> needs from the control whose tree it shows. The control's own automation peer, the
/// only one with an element behind it, implements it.
/// </summary>
internal interface IKumikoPeerHost
{
    /// <summary>The control's own peer: the parent of all others.</summary>
    AutomationPeer RootPeer { get; }

    /// <summary>The control's texts.</summary>
    KumikoStrings Strings { get; }

    /// <summary>The scroll state of the control's main table, or null when it does not scroll.</summary>
    ScrollState? Scroll { get; }

    /// <summary>Whether the control, or the hidden text box that types for it, has the keyboard focus.</summary>
    bool HasKeyboardFocus { get; }

    /// <summary>Gives the control the keyboard focus.</summary>
    void TakeKeyboardFocus();

    /// <summary>Asks for a frame.</summary>
    void RequestRedraw();

    /// <summary>The bounds of an element in the space <see cref="AutomationPeer.GetBoundingRectangle"/> answers in.</summary>
    /// <param name="bounds">The bounds in the control.</param>
    Rect ToPeerSpace(in KumikoRect bounds);

    /// <summary>A point of the window as a point of the control.</summary>
    /// <param name="point">The point in the window.</param>
    Point FromWindow(Point point);

    /// <summary>A name for UI tests that does not change with the language, or null.</summary>
    /// <param name="id">The element.</param>
    string? GetAutomationId(in KumikoSemanticId id);

    /// <summary><see cref="AutomationPeer.ProviderFromPeer"/>, which only a peer may call.</summary>
    /// <param name="peer">The peer.</param>
    IRawElementProviderSimple ToProvider(AutomationPeer peer);
}
#endif
