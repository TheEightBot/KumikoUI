using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.SkiaSharp;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace KumikoUI.Uno;

/// <summary>
/// The Uno host kit's base control (#452): everything a drawn control needs from Uno, written once and driving any
/// <see cref="IKumikoControlEngine"/>. It owns the Skia surface (<c>SKCanvasElement</c> or <c>SKXamlCanvas</c>, see
/// <see cref="KumikoRenderMode"/>), the <c>CompositionTarget.Rendering</c> frame loop (through
/// <see cref="KumikoFrameScheduler"/>, subscribed only while there is work), the caret blink, DPI tracking, pointer
/// translation (the owner's routed pointer, wheel and holding events, double tap and long press, every pointer
/// forwarded with its id), the cursor, haptics, the clipboard and the reduced-motion setting, and it is the engine's
/// <see cref="IKumikoEngineHost"/>.
/// </summary>
/// <remarks>
/// A control composes one: it adds the host's surface to its layout, calls <see cref="Attach"/> from <c>Loaded</c>
/// and <see cref="Detach"/> from <c>Unloaded</c>, and answers the host's questions through
/// <see cref="IKumikoControlHostOwner"/>. The control keeps its own public API; <see cref="KumikoDataGrid"/> holds a
/// host for a <see cref="KumikoGridEngine"/>, and <see cref="KumikoDrawnView"/> is the minimal control over any engine.
/// The grid's keyboard, text-input proxy, keyboard avoidance and automation peer stay with the grid.
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "Owned by a control, which is not disposed by its owner; Detach releases the native resources when the control unloads.")]
internal sealed partial class KumikoControlHost : IKumikoEngineHost
{
    private readonly IKumikoControlHostOwner _owner;
    private readonly IKumikoControlEngine _engine;
    private readonly Grid _root;

    // Native Skia objects (paints, fonts, typefaces) reused across frames (#62). Created on first use, released by
    // Detach and created again on the next frame.
    private SkiaResourceCache? _resourceCache;

    /// <summary>
    /// Creates the host for <paramref name="engine"/>, with its surface for <paramref name="renderMode"/> inserted at
    /// the bottom of <paramref name="root"/>. The engine is attached on <see cref="Attach"/>.
    /// </summary>
    /// <param name="owner">The control that owns the host.</param>
    /// <param name="root">The control's root layout; the surface fills it, below anything else in it.</param>
    /// <param name="engine">The engine the host drives.</param>
    /// <param name="renderMode">The surface to start with.</param>
    public KumikoControlHost(IKumikoControlHostOwner owner, Grid root, IKumikoControlEngine engine,
        KumikoRenderMode renderMode = KumikoRenderMode.Auto)
    {
        _owner = owner;
        _root = root;
        _engine = engine;
        InitializeSurface(renderMode);
    }

    /// <summary>The engine the host drives.</summary>
    public IKumikoControlEngine Engine => _engine;

    /// <summary>The Skia resource cache the host draws with; the owner measures text with it too.</summary>
    public SkiaResourceCache ResourceCache => _resourceCache ??= new SkiaResourceCache();

    /// <summary>
    /// Connects to the visual tree (the owner's <c>Loaded</c>): attaches the engine, the surface, DPI tracking, the
    /// pointer handlers and any pending frame work, and draws. Idempotent.
    /// </summary>
    public void Attach()
    {
        _engine.Attach(this);
        AttachSurface();
        AttachPointerHandlers();
    }

    /// <summary>
    /// Disconnects from the visual tree (the owner's <c>Unloaded</c>): stops the frame loop (a static
    /// <c>CompositionTarget.Rendering</c> subscription that would root the control), the caret timer and DPI tracking,
    /// removes the pointer handlers, releases the Skia resources and detaches the engine.
    /// </summary>
    public void Detach()
    {
        DetachSurface();
        DetachPointerHandlers();
        _pressedPointerId = null;
        _multiPointer?.CancelAll();
        _resourceCache?.Dispose();
        _resourceCache = null;
        _engine.Detach();
    }

    /// <summary>
    /// Mirrors the owner's enabled state to the engine; a disabled control drops the press in progress, and redraws.
    /// </summary>
    /// <param name="enabled">The owner's <c>IsEnabled</c>.</param>
    public void SyncIsEnabled(bool enabled)
    {
        if (!enabled) _multiPointer?.CancelAll(); // while the engine still listens
        _engine.IsEnabled = enabled;
        if (!enabled)
        {
            _pressedPointerId = null;
            _longPress?.Reset();
        }
        RequestRedraw();
    }

    // ── IKumikoEngineHost ─────────────────────────────────────────

    /// <inheritdoc/>
    public void InvalidateFrame()
    {
        var queue = _owner.View.DispatcherQueue;
        if (queue is null || queue.HasThreadAccess)
            RequestRedraw();
        else
            queue.TryEnqueue(RequestRedraw);
    }

    /// <inheritdoc/>
    public void RequestFrames() => StartInertialScroll();

    /// <inheritdoc/>
    public void SetCursor(KumikoCursor cursor) => _owner.ApplyCursor(ToInputCursor(cursor));

    /// <inheritdoc/>
    public void PerformHaptic(KumikoHapticKind kind)
    {
        if (!_owner.HapticsEnabled) return;
        try
        {
#if IOS
            var style = kind == KumikoHapticKind.Drop ? UIKit.UIImpactFeedbackStyle.Light : UIKit.UIImpactFeedbackStyle.Medium;
            if (OperatingSystem.IsIOSVersionAtLeast(17, 5))
            {
                // iOS 17.5 obsoleted the constructor: the generator belongs to a view (the key window here)
                if (GetHapticWindow() is { } view)
                {
                    using var generator = UIKit.UIImpactFeedbackGenerator.GetFeedbackGenerator(style, view);
                    generator.ImpactOccurred();
                }
            }
            else
            {
                using var generator = new UIKit.UIImpactFeedbackGenerator(style);
                generator.ImpactOccurred();
            }
#elif ANDROID
            if (global::Uno.UI.ContextHelper.Current is Android.App.Activity { Window.DecorView: { } view })
            {
                view.PerformHapticFeedback(kind == KumikoHapticKind.Drop
                    ? Android.Views.FeedbackConstants.VirtualKey
                    : Android.Views.FeedbackConstants.LongPress);
            }
#endif
        }
        catch (Exception)
        {
            // A device without haptics: nothing to give
        }
    }

#if IOS
    /// <summary>The key window of the app's scene, the view an impact generator is created for on iOS 17.5 and later.</summary>
    internal static UIKit.UIWindow? GetHapticWindow()
    {
        foreach (var scene in UIKit.UIApplication.SharedApplication.ConnectedScenes)
        {
            if (scene is UIKit.UIWindowScene windowScene)
                return windowScene.KeyWindow ?? windowScene.Windows.FirstOrDefault();
        }
        return null;
    }
#endif

    /// <inheritdoc/>
    public void RequestKeyboardFocus() => _owner.FocusKeyboardInput();

    /// <inheritdoc/>
    public void TextInputChanged() => _owner.OnTextInputChanged();

    /// <summary>
    /// The clipboard the engine is given while attached: the platform clipboard by default. An owner that manages its
    /// engine's clipboard itself (the grid, whose <c>Clipboard</c> property an app may replace) sets it to null.
    /// </summary>
    public IKumikoClipboard? Clipboard { get; set; } = new UnoKumikoClipboard();

    // ── Platform settings ─────────────────────────────────────────

    /// <summary>
    /// Whether the platform asks apps to reduce motion (the browser's <c>prefers-reduced-motion</c>, or the system's
    /// animation setting). False when the head cannot tell.
    /// </summary>
    public static bool PlatformReducesMotion()
    {
        try
        {
            if (KumikoUI.Uno.Input.BrowserMedia.PrefersReducedMotion) return true; // the browser's prefers-reduced-motion
            return !new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
        }
        catch (Exception)
        {
            return false; // a head that cannot tell plays them
        }
    }

    /// <summary>Opens a hyperlink cell's URI with the platform launcher (#375); a failure reports false.</summary>
    internal sealed class UnoKumikoUriLauncher : IKumikoUriLauncher
    {
        public async Task<bool> LaunchAsync(Uri uri)
        {
            try
            {
                return await Windows.System.Launcher.LaunchUriAsync(uri);
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or TaskCanceledException)
            {
                return false;
            }
        }
    }

    /// <summary>The Uno clipboard behind <see cref="IKumikoClipboard"/>.</summary>
    internal sealed class UnoKumikoClipboard : IKumikoClipboard
    {
        public bool TrySetText(string text)
        {
            try
            {
                var package = new DataPackage();
                package.SetText(text);
                Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
                return true;
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or TaskCanceledException)
            {
                return false;
            }
        }

        public async Task<string?> GetTextAsync()
        {
            try
            {
                var view = Windows.ApplicationModel.DataTransfer.Clipboard.GetContent();
                return view.Contains(StandardDataFormats.Text) ? await view.GetTextAsync() : null;
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or TaskCanceledException)
            {
                return null;
            }
        }
    }
}
