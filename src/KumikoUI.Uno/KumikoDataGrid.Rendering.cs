using KumikoUI.Core.Kernel;
using KumikoUI.SkiaSharp;
using KumikoUI.Uno.Rendering;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Rendering for <see cref="KumikoDataGrid"/> (#65): the grid's public surface settings over the host kit's base
/// control, <see cref="KumikoControlHost"/> (#452), which owns the surface (<c>SKCanvasElement</c> or
/// <c>SKXamlCanvas</c>), the <c>CompositionTarget.Rendering</c> frame loop (<see cref="KumikoFrameScheduler"/>), the
/// caret blink (<see cref="KumikoCaretBlink"/>) and DPI tracking, and draws the grid's <see cref="KumikoGridEngine"/>.
/// </summary>
public partial class KumikoDataGrid
{
    // A filter popup is open (its search box's caret blinks)
    private bool _filterPopupActive;

    // ── RenderMode ────────────────────────────────────────────────

    /// <summary>Identifies the <see cref="RenderMode"/> dependency property.</summary>
    public static readonly DependencyProperty RenderModeProperty =
        DependencyProperty.Register(
            nameof(RenderMode), typeof(KumikoRenderMode), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoRenderMode.Auto, OnRenderModeChanged));

    /// <summary>
    /// Gets or sets the surface the grid draws on. <see cref="KumikoRenderMode.Auto"/> (the default) uses
    /// <see cref="KumikoRenderMode.Hardware"/> (Uno's <c>SKCanvasElement</c>: drawn straight into the window's
    /// canvas, GPU-accelerated where the window is) on the Skia-rendered heads and <see cref="KumikoRenderMode.Software"/>
    /// (<c>SKXamlCanvas</c>: a bitmap copied to the screen) elsewhere, including WinAppSDK. Asking for
    /// <see cref="KumikoRenderMode.Hardware"/> where it is unavailable falls back to software; the surface in use is
    /// <see cref="ActiveRenderMode"/>. Changing it at run time swaps the surface and redraws.
    /// </summary>
    public KumikoRenderMode RenderMode
    {
        get => (KumikoRenderMode)GetValue(RenderModeProperty);
        set => SetValue(RenderModeProperty, value);
    }

    /// <summary>
    /// Gets the surface the grid draws on now: <see cref="KumikoRenderMode.Hardware"/> or
    /// <see cref="KumikoRenderMode.Software"/>, never <see cref="KumikoRenderMode.Auto"/> (see <see cref="RenderMode"/>).
    /// </summary>
    public KumikoRenderMode ActiveRenderMode => _host.ActiveRenderMode;

    private static void OnRenderModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((KumikoDataGrid)d)._host.ApplyRenderMode((KumikoRenderMode)e.NewValue);

    /// <summary>The Skia resource cache the grid draws and measures with (the host's).</summary>
    private SkiaResourceCache ResourceCache => _host.ResourceCache;

    /// <summary>Called on the UI thread after each frame is drawn.</summary>
    private void OnGridFrameRendered()
    {
        OnKeyboardFrameRendered(); // KumikoDataGrid.KeyboardAvoidance.cs
        UpdateLoadMoreIndicator(); // KumikoDataGrid.LoadMore.cs
        UpdateBusyIndicator(); // KumikoDataGrid.Busy.cs
        AnnounceSkeleton(); // KumikoDataGrid.Skeleton.cs (#390)
        UpdateSemanticTree(); // KumikoDataGrid.AccessibilityTree.cs
    }

    /// <summary>Requests a redraw; requests coalesce into one paint per frame. UI thread only (see <see cref="Invalidate"/>).</summary>
    private void RequestRedraw() => _host.RequestRedraw();

    private void InvalidateSurface() => _host.RequestRedraw();

    /// <summary>Starts stepping the engine's time-based work once per frame (a fling, a held spin button, a transition).</summary>
    private void StartInertialScroll() => _host.StartInertialScroll();

    /// <summary>Starts redrawing at the caret's blink transitions while an editor or a filter popup's search box has focus.</summary>
    private void StartCursorBlinkTimer() => _host.StartCursorBlinkTimer();

    private void StopCursorBlinkTimer() => _host.StopCursorBlinkTimer();

    // ── Core redraw signal handlers ───────────────────────────────
    // Named handlers (not lambdas) so they unsubscribe cleanly.

    private void OnDataSourceViewChanged(object? sender, KumikoUI.Core.Models.KumikoViewChangedEventArgs e) => RequestRedraw();

    // A background rebuild's view was swapped in (#254): draw it. The scroll offset is kept and clamped to the new
    // content on the next frame, so a re-sort shows the same scroll position in the new order.
    private void OnDataSourceViewUpdated(object? sender, EventArgs e) => RequestRedraw();

    private void OnInputControllerNeedsRedraw(object? sender, EventArgs e) => RequestRedraw();

    private void OnEditSessionNeedsRedraw(object? sender, EventArgs e) => RequestRedraw();

}
