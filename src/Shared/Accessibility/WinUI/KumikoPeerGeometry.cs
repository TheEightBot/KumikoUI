#if WINDOWS || HAS_UNO
using KumikoUI.Core.Rendering;
using Microsoft.UI.Xaml;
using Point = Windows.Foundation.Point;
using Rect = Windows.Foundation.Rect;

namespace KumikoUI.Hosting.Accessibility;

/// <summary>Places what a control draws in the coordinates automation peers use.</summary>
internal static class KumikoPeerGeometry
{
    /// <summary>The bounds of something a control draws, in the space the control's own peer reports its bounds in.</summary>
    /// <param name="control">The control.</param>
    /// <param name="reported">What the control's peer answers for its bounding rectangle.</param>
    /// <param name="bounds">The bounds in the control.</param>
    public static Rect ToPeerSpace(UIElement control, Rect reported, in KumikoRect bounds)
    {
        var rect = new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        if (control.XamlRoot is not { } root) return rect;
        var transform = control.TransformToVisual(null);
        var inWindow = transform.TransformBounds(rect);
#if HAS_UNO
        return inWindow; // the bridges place the window and scale
#else
        // WinUI's peers answer in pixels of the screen or of the window, or in the window's own units; what the control's peer
        // says tells which, so nothing depends on it
        var size = control.RenderSize;
        var whole = transform.TransformBounds(new Rect(0, 0, size.Width, size.Height));
        return FromReported(inWindow, whole, reported, root.RasterizationScale, root.Size);
#endif
    }

    /// <summary>
    /// Maps a rectangle from the window's units to the space a peer reported <paramref name="reported"/> in.
    /// <paramref name="whole"/> is the same control in the window's units, not clipped.
    /// </summary>
    internal static Rect FromReported(Rect rect, Rect whole, Rect reported, double scale, Windows.Foundation.Size window)
    {
        if (reported is not { Width: > 0, Height: > 0 }) return rect;

        // A peer reports the part of the control inside the window
        double left = Math.Max(whole.X, 0), top = Math.Max(whole.Y, 0);
        double width = Math.Min(whole.X + whole.Width, window.Width) - left;
        double factor = width > 0 && Math.Abs(reported.Width - width) <= Math.Abs(reported.Width - width * scale) ? 1 : scale;
        return new Rect(reported.X + (rect.X - left) * factor, reported.Y + (rect.Y - top) * factor, rect.Width * factor, rect.Height * factor);
    }

    /// <summary>A point of the window as a point of the control.</summary>
    public static Point FromWindow(UIElement control, Point point) =>
        control.XamlRoot is null ? point : control.TransformToVisual(null).Inverse?.TransformPoint(point) ?? point;
}
#endif
