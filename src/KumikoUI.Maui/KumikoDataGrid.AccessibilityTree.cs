using System.Diagnostics.CodeAnalysis;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Maui.Accessibility;

namespace KumikoUI.Maui;

/// <summary>
/// The rows, cells and headers of <see cref="KumikoDataGrid"/> for assistive technologies (#456, #338). Each platform has an
/// adapter on the drawing surface's native view: <c>KumikoExploreByTouchAdapter</c> (Android),
/// <c>KumikoAccessibilityContainer</c> (iOS and Mac Catalyst) and <c>KumikoAccessibleCanvas</c> (Windows). The tree is made when
/// an assistive technology first asks.
/// </summary>
public partial class KumikoDataGrid : IKumikoSemanticsOwner
{
    private IKumikoSemanticsAdapter? _semanticsAdapter;

    /// <summary>Identifies the <see cref="AccessibilityTreeMode"/> bindable property.</summary>
    public static readonly BindableProperty AccessibilityTreeModeProperty = BindableProperty.Create(
        nameof(AccessibilityTreeMode), typeof(KumikoAccessibilityTreeMode), typeof(KumikoDataGrid), KumikoAccessibilityTreeMode.Auto,
        propertyChanged: (b, _, _) => ((KumikoDataGrid)b).AttachSemantics());

    /// <summary>
    /// Whether screen readers can move through the grid's headers, rows and cells. By default they can; with
    /// <see cref="KumikoAccessibilityTreeMode.Off"/> the grid is one element with a name, a hint and announcements.
    /// </summary>
    public KumikoAccessibilityTreeMode AccessibilityTreeMode
    {
        get => (KumikoAccessibilityTreeMode)GetValue(AccessibilityTreeModeProperty);
        set => SetValue(AccessibilityTreeModeProperty, value);
    }

    /// <summary>
    /// The grid's elements as an assistive technology sees them, or null until one has asked for them. For tests and for apps
    /// with their own automation.
    /// </summary>
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public KumikoSemanticTree? GetSemanticTree() => _semanticsAdapter?.Tree;

    KumikoSemanticTree IKumikoSemanticsOwner.CreateSemanticTree() =>
        new(new KumikoGridElementSource(_engine) { Name = GridDescription, Description = GridHint ?? GetEmptyViewHint() });

    KumikoStrings IKumikoSemanticsOwner.Strings => _dataSource.Strings;

    ScrollState? IKumikoSemanticsOwner.Scroll => _scroll;

    /// <summary>The surface's native view was connected, replaced or taken away.</summary>
    void IKumikoControlHostOwner.OnCanvasPlatformViewChanged(object? platformView) => AttachSemantics(platformView);

#if WINDOWS
    internal bool HasNativeKeyboardFocus => _keyboardElementFocused;

    internal void TakeNativeKeyboardFocus() => FocusKeyboardInput();
#endif

    private void AttachSemantics() => AttachSemantics(Handler is null ? null : _canvasView.Handler?.PlatformView);

    private void AttachSemantics(object? platformView)
    {
#if ANDROID
        _host.HoverInterceptor = null;
#endif
        SetSemanticsAdapter(() => AccessibilityTreeMode == KumikoAccessibilityTreeMode.Off ? null : CreateSemanticsAdapter(platformView));
    }

    /// <summary>
    /// Puts an adapter in place of the current one, which lets go of its native view first: the new one may be made for the
    /// same view. Tests give their own.
    /// </summary>
    internal void SetSemanticsAdapter(Func<IKumikoSemanticsAdapter?> create)
    {
        bool had = _semanticsAdapter is not null;
        _semanticsAdapter?.Dispose();
        _semanticsAdapter = null;
        var adapter = create();
        _semanticsAdapter = adapter;
        if (had || adapter is not null) SyncSemanticsElement(adapter is not null);
    }

    [SuppressMessage("Performance", "CA1859:Use concrete types when possible", Justification = "The type differs per platform.")]
    private IKumikoSemanticsAdapter? CreateSemanticsAdapter(object? platformView)
    {
#if ANDROID
        if (platformView is not Android.Views.View view) return null;
        var adapter = new KumikoExploreByTouchAdapter(this, view);
        _host.HoverInterceptor = adapter.DispatchHoverEvent;
        return adapter;
#elif IOS || MACCATALYST
        return platformView is UIKit.UIView view ? new KumikoAccessibilityContainer(this, view) : null;
#elif WINDOWS
        // SkiaSharp's GPU view has no automation peer to extend, so there the grid stays one element
        return platformView is KumikoAccessibleCanvas canvas ? new KumikoCanvasSemantics(this, canvas) : null;
#else
        return null;
#endif
    }

    /// <summary>
    /// MAUI makes the grid's own native view one element, because it has a description. On iOS and Mac Catalyst that hides
    /// what is inside it, so it is no element while the surface shows its own. Android and Windows read both: the grid with its
    /// name and hint, then what is in it.
    /// </summary>
    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "It uses the handler on iOS and Mac Catalyst.")]
    private void SyncSemanticsElement(bool hasElements)
    {
#if IOS || MACCATALYST
        if (Handler?.PlatformView is UIKit.UIView view) view.IsAccessibilityElement = !hasElements;
#endif
    }

    /// <summary>After the grid's description or hint: keeps the tree's words the same, and undoes what MAUI did to the view.</summary>
    private void UpdateSemanticTreeTexts()
    {
        if (_semanticsAdapter is null) return;
        if (_semanticsAdapter.Tree?.Source is KumikoGridElementSource source)
        {
            source.Name = GridDescription;
            source.Description = GridHint ?? GetEmptyViewHint();
        }
        SyncSemanticsElement(true);
    }
}
