using KumikoUI.Core.Kernel;
using KumikoUI.Core.Rendering;
using KumikoUI.Maui.Rendering;
using KumikoUI.SkiaSharp;

namespace KumikoUI.Maui;

/// <summary>
/// Rendering for <see cref="KumikoDataGrid"/> (#71): the grid's public surface settings over the host kit's base
/// control, <see cref="KumikoControlHost"/> (#451), which owns the surface, the frame loop that drives redraws and
/// inertial scrolling, and the caret-blink redraws, and draws the grid's <see cref="KumikoGridEngine"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Surface.</b> The grid draws on an internal <see cref="KumikoSurface"/>: SkiaSharp's <c>SKGLView</c>
/// (<see cref="KumikoRenderMode.Hardware"/>) or <c>SKCanvasView</c> (<see cref="KumikoRenderMode.Software"/>). Switching
/// <see cref="RenderMode"/> at run time replaces the view below the native text-input views, and redraws.
/// </para>
/// <para>
/// <b>Frame loop.</b> Every Core "redraw" signal goes through <see cref="RequestRedraw"/>. A fling, a row drag's edge
/// autoscroll, an editor's animation and Core's transitions step from the platform frame callback by the measured time
/// between frames; the callback runs only while there is such work (<see cref="KumikoFrameScheduler"/>).
/// </para>
/// <para>
/// <b>Caret.</b> While an editor or a filter popup's search box has focus, a one-shot timer redraws only at the
/// caret's blink transitions (<see cref="KumikoCaretBlink"/>). On the software surface a blink copies the last full
/// frame back (<see cref="KumikoCaretFrame"/>) and redraws the grid clipped to the editor and popup area
/// (<see cref="TryGetCaretArea"/>).
/// </para>
/// </remarks>
public partial class KumikoDataGrid
{
    // ── RenderMode ────────────────────────────────────────────────

    /// <summary>Identifies the <see cref="RenderMode"/> bindable property.</summary>
    public static readonly BindableProperty RenderModeProperty = BindableProperty.Create(
        nameof(RenderMode), typeof(KumikoRenderMode), typeof(KumikoDataGrid), KumikoRenderMode.Auto,
        propertyChanged: (b, _, n) => ((KumikoDataGrid)b)._host.ApplyRenderMode((KumikoRenderMode)n));

    /// <summary>
    /// Gets or sets the surface the grid draws on. <see cref="KumikoRenderMode.Auto"/> (the default) rasterizes on
    /// the GPU (SkiaSharp's <c>SKGLView</c>) on Android and Mac Catalyst and on the CPU (<c>SKCanvasView</c>) on iOS
    /// and Windows; <see cref="KumikoRenderMode.Hardware"/> and <see cref="KumikoRenderMode.Software"/> ask for one.
    /// Asking for the GPU where SkiaSharp has no GPU view falls back to software; the surface in use is
    /// <see cref="ActiveRenderMode"/>. Changing it at run time replaces the surface and redraws. If a device's GPU
    /// driver draws the grid wrongly, set it to <see cref="KumikoRenderMode.Software"/>.
    /// </summary>
    public KumikoRenderMode RenderMode
    {
        get => (KumikoRenderMode)GetValue(RenderModeProperty);
        set => SetValue(RenderModeProperty, value);
    }

    /// <summary>
    /// Gets the surface the grid draws on now: <see cref="KumikoRenderMode.Hardware"/> or
    /// <see cref="KumikoRenderMode.Software"/>, never <see cref="KumikoRenderMode.Auto"/> (see <see cref="RenderMode"/>).
    /// Raises <see cref="BindableObject.PropertyChanged"/> when it changes.
    /// </summary>
    public KumikoRenderMode ActiveRenderMode => _host.ActiveRenderMode;

    /// <summary>The view of the drawing surface (an SKCanvasView or an SKGLView, see RenderMode); replaced when the mode changes.</summary>
    private View _canvasView => _host.CanvasView;

    /// <summary>The Skia resource cache the grid draws and measures with (the host's).</summary>
    private SkiaResourceCache ResourceCache => _host.ResourceCache;

    /// <summary>Called on the UI thread after each frame is drawn or recorded, whatever the surface.</summary>
    private void OnGridFrameRendered()
    {
        OnFrameRendered();
        UpdateLoadMoreIndicator(); // KumikoDataGrid.LoadMore.cs
        UpdateBusyIndicator(); // KumikoDataGrid.Busy.cs
        AnnounceSkeleton(); // KumikoDataGrid.Skeleton.cs (#390)
        _semanticsAdapter?.OnFrameRendered(); // KumikoDataGrid.AccessibilityTree.cs
    }

    /// <summary>
    /// Called on the UI thread after each frame is drawn or recorded, whatever the surface; the editor is then
    /// placed over its cell. Android's text input checks the soft keyboard against the edited cell from here.
    /// </summary>
    partial void OnFrameRendered();

    /// <summary>
    /// The area a caret can blink in, in the control's logical units: the open editor and every visible popup (a filter
    /// popup's search box, an editor's drop-down), as placed by the last frame. False when there is none on screen.
    /// </summary>
    private bool TryGetCaretArea(out KumikoRect area)
    {
        area = KumikoRect.Empty;
        if (_editSession is { IsEditing: true, ActiveEditor: { IsVisible: true } editor })
            area = editor.Bounds;
        if (_inputController.FilterRowEditor is { IsVisible: true } filterEditor)
            area = KumikoCaretFrame.Union(area, filterEditor.Bounds); // #343
        if (_inputController.PopupManager.TryGetVisibleBounds(out var popups))
            area = KumikoCaretFrame.Union(area, popups);
        area = ToControlUnits(area);
        return area.Width > 0 && area.Height > 0;
    }

    /// <summary>
    /// Requests a redraw of the whole grid; requests coalesce into one paint per frame. UI thread only — see
    /// <see cref="Invalidate"/> for any thread.
    /// </summary>
    private void RequestRedraw() => _host.RequestRedraw();

    /// <summary>Invalidate the canvas surface to trigger a repaint.</summary>
    private void InvalidateSurface() => _host.RequestRedraw();

    /// <summary>Starts stepping the engine's time-based work once per frame (a fling, a held spin button, a transition).</summary>
    private void StartFrameAnimation() => _host.StartFrameAnimation();

    /// <summary>Ends the frame animation; the loop stops on its next idle frame.</summary>
    private void StopFrameAnimation() => _host.StopFrameAnimation();

    /// <summary>Starts redrawing at the caret's blink transitions while an editor or a filter popup's search box has focus.</summary>
    private void StartCursorBlinkTimer() => _host.StartCursorBlinkTimer();

    /// <summary>Restarts the blink schedule after a key, which restarts the caret's blink, while it is running.</summary>
    private void RestartCursorBlinkTimer() => _host.RestartCursorBlinkTimer();

    private void StopCursorBlinkTimer() => _host.StopCursorBlinkTimer();

    /// <summary>The device pixels per DIP the surface last painted at (false before a paint).</summary>
    private bool TryGetTouchScale(out float scale) => _host.TryGetTouchScale(out scale);
}
