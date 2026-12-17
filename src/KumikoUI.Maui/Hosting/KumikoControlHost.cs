using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.SkiaSharp;
using MauiClipboard = Microsoft.Maui.ApplicationModel.DataTransfer.Clipboard;
#if MACCATALYST || IOS
using UIKit;
#endif

namespace KumikoUI.Maui;

/// <summary>
/// The MAUI host kit's base control (#451): everything a drawn control needs from MAUI, written once and driving any
/// <see cref="IKumikoControlEngine"/>. It owns the Skia surface (<see cref="KumikoRenderMode"/>, software and GPU),
/// the frame loop (platform frame callbacks through <see cref="KumikoFrameScheduler"/>, no timer pump), the caret blink,
/// pointer translation (touch, mouse, pen, wheel and trackpad, hover, secondary click, double tap and long press, every
/// pointer forwarded with its id), the platform cursor, haptics, the clipboard and the reduced-motion setting, and it
/// is the engine's <see cref="IKumikoEngineHost"/>.
/// </summary>
/// <remarks>
/// A control composes one: it adds the host's surface to its layout, calls <see cref="Attach"/> and
/// <see cref="Detach"/> from its handler lifecycle, and answers the host's questions through
/// <see cref="IKumikoControlHostOwner"/>. The control keeps its own public API; <see cref="KumikoDataGrid"/> holds a
/// host for a <see cref="KumikoGridEngine"/>, and <see cref="KumikoDrawnView"/> is the minimal control over any engine.
/// What stays with the control is what depends on its content: the grid's native text input and keyboard avoidance
/// (they place an editor over a cell) and its accessibility semantics.
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "Owned by a control, which is not disposed by its owner; Detach releases the native resources when the control's handler disconnects.")]
internal sealed partial class KumikoControlHost : IKumikoEngineHost
{
    private readonly IKumikoControlHostOwner _owner;
    private readonly IKumikoControlEngine _engine;
    private readonly Grid _root;
    private View _canvasView = null!; // set by ApplyRenderMode from the constructor
    private bool _detached;

    // Double-tap detection (shared by every host, #450)
    private KumikoTapTracker _tapTracker;
    private int _pendingClickCount = 1; // Carries click count from Pressed to Released

    // Long press detection (shared by every host, #450); created on the first press, when the dispatcher exists
    private KumikoLongPressTracker? _longPress;
    private KumikoLongPressTracker LongPress =>
        _longPress ??= new KumikoLongPressTracker(new MauiLongPressTimer(_owner.View.Dispatcher), OnLongPressFired);

    // The pointer (SKTouchEventArgs.Id) whose press is in progress, and when it was last heard from. Every pointer is
    // forwarded to the engine with its id (#448); the host keeps the others out of its click-count and long-press
    // bookkeeping. A press after the pressed pointer has been silent for a second takes over, in case its release was
    // lost.
    private long? _pressedPointerId;
    private long _pressedPointerLastMs;
    private const long StalePointerMs = 1000;

    // The device of the press in progress, for the long press synthesized from it
    private KumikoPointerDeviceType _pressedDeviceType;

    // Native Skia objects (paints, fonts, typefaces) reused across frames (#62). Created on first use, released by
    // Detach and created again on the next frame.
    private SkiaResourceCache? _resourceCache;

#if MACCATALYST || IOS
    private UIPanGestureRecognizer? _nativeScrollGesture;
    private UITapGestureRecognizer? _nativeSecondaryClickGesture;
#endif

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
    /// Connects to the platform when the owner's handler connects: attaches the engine, the surface and the native
    /// pointer hooks, resumes pending frame work and draws.
    /// </summary>
    public void Attach()
    {
        _detached = false;
        _engine.Attach(this);
        AttachRendering();
#if WINDOWS
        AttachNativeWheel();
#elif MACCATALYST || IOS
        SetupNativeScroll();
#endif
    }

    /// <summary>
    /// Disconnects from the platform when the owner's handler disconnects: stops the frame loop and timers, removes
    /// the native hooks, releases the Skia resources and detaches the engine, so nothing platform-side roots the
    /// control.
    /// </summary>
    public void Detach()
    {
        _detached = true;
        DetachRendering();
#if WINDOWS
        DetachNativeWheel();
#elif MACCATALYST || IOS
        var platformView = _owner.View.Handler?.PlatformView as UIView;
        if (_nativeScrollGesture != null)
        {
            platformView?.RemoveGestureRecognizer(_nativeScrollGesture);
            _nativeScrollGesture = null;
        }
        if (_nativeSecondaryClickGesture != null)
        {
            platformView?.RemoveGestureRecognizer(_nativeSecondaryClickGesture);
            _nativeSecondaryClickGesture = null;
        }
        TeardownNativePinch(platformView);
        TeardownNativeHover(platformView);
#endif
        ResetPointer();
        _resourceCache?.Dispose();
        _resourceCache = null;
        _engine.Detach();
    }

    /// <summary>
    /// Mirrors the owner's enabled state to the engine; a disabled control drops the press in progress and its frame
    /// work, and redraws.
    /// </summary>
    /// <param name="enabled">The owner's <c>IsEnabled</c>.</param>
    public void SyncIsEnabled(bool enabled)
    {
        if (!enabled) _multiPointer?.CancelAll(); // while the engine still listens
        _engine.IsEnabled = enabled;
        if (!enabled)
        {
            ResetPointer();
            StopFrameAnimation();
        }
        RequestRedraw();
    }

    /// <summary>Forgets the press in progress and its long press.</summary>
    public void ResetPointer()
    {
        _pressedPointerId = null;
        _longPress?.Reset();
        _multiPointer?.CancelAll();
    }

    // ── IKumikoEngineHost ─────────────────────────────────────────

    /// <inheritdoc/>
    public void InvalidateFrame()
    {
        var dispatcher = _owner.View.Dispatcher;
        if (dispatcher.IsDispatchRequired)
            dispatcher.Dispatch(RequestRedraw);
        else
            RequestRedraw();
    }

    /// <inheritdoc/>
    public void RequestFrames() => StartFrameAnimation();

    /// <inheritdoc/>
    public void SetCursor(KumikoCursor cursor) => ApplyPlatformCursor(cursor);

    /// <inheritdoc/>
    public void PerformHaptic(KumikoHapticKind kind)
    {
        if (!_owner.HapticsEnabled) return;
        try
        {
#if IOS
            var style = kind == KumikoHapticKind.Drop ? UIImpactFeedbackStyle.Light : UIImpactFeedbackStyle.Medium;
            if (OperatingSystem.IsIOSVersionAtLeast(17, 5))
            {
                // iOS 17.5 obsoleted the constructor: the generator belongs to a view (the one the haptic is for)
                if (_canvasView.Handler?.PlatformView is UIView view)
                {
                    using var generator = UIImpactFeedbackGenerator.GetFeedbackGenerator(style, view);
                    generator.ImpactOccurred();
                }
            }
            else
            {
                using var generator = new UIImpactFeedbackGenerator(style);
                generator.ImpactOccurred();
            }
#elif ANDROID
            if (_canvasView.Handler?.PlatformView is Android.Views.View view)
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

    /// <inheritdoc/>
    public void RequestKeyboardFocus() => _owner.FocusKeyboardInput();

    /// <inheritdoc/>
    public void TextInputChanged() => _owner.OnTextInputChanged();

    /// <summary>
    /// The clipboard the engine is given while attached: the MAUI clipboard by default. An owner that manages its
    /// engine's clipboard itself (the grid, whose <c>Clipboard</c> property an app may replace) sets it to null.
    /// </summary>
    public IKumikoClipboard? Clipboard { get; set; } = new MauiKumikoClipboard();

    // ── Platform settings ─────────────────────────────────────────

    /// <summary>
    /// Whether the platform asks apps to reduce motion (iOS and Mac Catalyst "Reduce Motion", Android "Remove
    /// animations", Windows "Animation effects" off). False when the platform cannot tell.
    /// </summary>
    public static bool PlatformReducesMotion()
    {
        try
        {
#if IOS || MACCATALYST
            return UIAccessibility.IsReduceMotionEnabled;
#elif ANDROID
            var resolver = Microsoft.Maui.ApplicationModel.Platform.AppContext?.ContentResolver;
            return resolver != null &&
                   Android.Provider.Settings.Global.GetFloat(resolver, Android.Provider.Settings.Global.AnimatorDurationScale, 1f) == 0f;
#elif WINDOWS
            return !new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
#else
            return false;
#endif
        }
        catch (Exception)
        {
            return false; // a platform that cannot tell plays them
        }
    }

    /// <summary>Opens a hyperlink cell's URI with the MAUI launcher (#375); a failure reports false.</summary>
    internal sealed class MauiKumikoUriLauncher : IKumikoUriLauncher
    {
        /// <inheritdoc/>
        public async Task<bool> LaunchAsync(Uri uri)
        {
            try
            {
                return await Microsoft.Maui.ApplicationModel.Launcher.Default.OpenAsync(uri);
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException or Microsoft.Maui.ApplicationModel.FeatureNotSupportedException or NotSupportedException or TaskCanceledException)
            {
                return false;
            }
        }
    }

    /// <summary>The MAUI clipboard as a Core <see cref="IKumikoClipboard"/>; failures report false or null.</summary>
    internal sealed class MauiKumikoClipboard : IKumikoClipboard
    {
        /// <inheritdoc/>
        public bool TrySetText(string text)
        {
            try
            {
                // The platform implementations place the text before they return the task
                var task = MauiClipboard.Default.SetTextAsync(text);
                return task.IsCompletedSuccessfully;
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException or Microsoft.Maui.ApplicationModel.FeatureNotSupportedException or NotSupportedException or TaskCanceledException)
            {
                return false;
            }
        }

        /// <inheritdoc/>
        public async Task<string?> GetTextAsync()
        {
            try
            {
                return MauiClipboard.Default.HasText ? await MauiClipboard.Default.GetTextAsync() : null;
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException or Microsoft.Maui.ApplicationModel.FeatureNotSupportedException or NotSupportedException or TaskCanceledException)
            {
                return null;
            }
        }
    }
}
