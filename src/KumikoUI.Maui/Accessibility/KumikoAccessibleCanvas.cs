#if WINDOWS
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Hosting.Accessibility;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using SkiaSharp.Views.Maui.Controls;
using SkiaSharp.Views.Maui.Handlers;
using SkiaSharp.Views.Windows;
using Point = Windows.Foundation.Point;
using Rect = Windows.Foundation.Rect;

namespace KumikoUI.Maui.Accessibility;

/// <summary>The canvas view of a drawn control, so that only its own canvas gets <see cref="KumikoCanvasViewHandler"/>.</summary>
internal sealed partial class KumikoCanvasView : SKCanvasView;

/// <summary>Makes a <see cref="KumikoAccessibleCanvas"/> in place of SkiaSharp's own canvas.</summary>
internal sealed partial class KumikoCanvasViewHandler : SKCanvasViewHandler
{
    /// <inheritdoc/>
    protected override SKXamlCanvas CreatePlatformView() => new KumikoAccessibleCanvas();
}

/// <summary>A Skia canvas whose automation peer shows what is drawn on it.</summary>
internal sealed partial class KumikoAccessibleCanvas : SKXamlCanvas
{
    /// <summary>The control that draws on the canvas, or null when the canvas has nothing to show.</summary>
    internal KumikoCanvasSemantics? Semantics { get; set; }

    /// <inheritdoc/>
    protected override AutomationPeer? OnCreateAutomationPeer() =>
        Semantics is null ? base.OnCreateAutomationPeer() : new KumikoCanvasAutomationPeer(this);
}

/// <summary>Shows a grid to UI Automation through the peers shared with KumikoUI.Uno (#456).</summary>
internal sealed class KumikoCanvasSemantics : IKumikoSemanticsAdapter
{
    private readonly KumikoDataGrid _grid;
    private readonly KumikoAccessibleCanvas _canvas;
    private KumikoSemanticPeers? _peers;
    private bool _disposed;

    public KumikoCanvasSemantics(KumikoDataGrid grid, KumikoAccessibleCanvas canvas)
    {
        _grid = grid;
        _canvas = canvas;
        canvas.Semantics = this;
    }

    /// <summary>The control.</summary>
    public IKumikoSemanticsOwner Owner => _grid;

    /// <inheritdoc/>
    public KumikoSemanticTree? Tree => _peers?.Tree;

    /// <inheritdoc/>
    public bool SpeaksCurrentCell => _peers is { IsActive: true };

    /// <summary>Whether the grid's native view has the keyboard.</summary>
    public bool HasKeyboardFocus => _grid.HasNativeKeyboardFocus;

    /// <summary>Gives the grid's native view the keyboard.</summary>
    public void TakeKeyboardFocus() => _grid.TakeNativeKeyboardFocus();

    /// <summary>Asks for a frame.</summary>
    public void RequestRedraw() => _grid.Invalidate();

    /// <summary>The peers of the grid's elements, made on first use. Null once disposed.</summary>
    public KumikoSemanticPeers? GetPeers(IKumikoPeerHost host) =>
        _peers ?? (_disposed ? null : _peers = new KumikoSemanticPeers(Owner.CreateSemanticTree(), host));

    /// <inheritdoc/>
    public void OnFrameRendered() => _peers?.OnFrameRendered(_canvas.DispatcherQueue);

    /// <inheritdoc/>
    public void Dispose()
    {
        _disposed = true;
        if (ReferenceEquals(_canvas.Semantics, this)) _canvas.Semantics = null;
        _peers?.Dispose();
        _peers = null;
    }
}

/// <summary>The canvas as the parent of its elements' peers, with the patterns a table has.</summary>
internal sealed partial class KumikoCanvasAutomationPeer : FrameworkElementAutomationPeer, IKumikoPeerHost
{
    private readonly KumikoAccessibleCanvas _canvas;

    public KumikoCanvasAutomationPeer(KumikoAccessibleCanvas canvas) : base(canvas) => _canvas = canvas;

    private KumikoCanvasSemantics? Semantics => _canvas.Semantics;

    private KumikoSemanticPeers? Peers => Semantics?.GetPeers(this);

    private KumikoSemanticNode Root => Peers is { } peers && peers.Tree.TryGetNode(peers.Tree.Root, out var node) ? node : default;

    protected override string GetClassNameCore() => nameof(KumikoDataGrid);

    protected override AutomationControlType GetAutomationControlTypeCore() => KumikoNodePeer.ControlType(KumikoSemanticRole.Grid);

    protected override string GetNameCore() => Root.Name ?? string.Empty;

    protected override string GetHelpTextCore() => Root.Description ?? string.Empty;

    protected override IList<AutomationPeer>? GetChildrenCore() =>
        Peers is { } peers ? peers.GetChildren(peers.Tree.Root) : base.GetChildrenCore();

    protected override object? GetPatternCore(PatternInterface patternInterface) =>
        (patternInterface is PatternInterface.Grid or PatternInterface.Table or PatternInterface.Selection or PatternInterface.Scroll
            && Peers is { } peers ? peers.GetTablePattern(peers.Tree.Root, patternInterface) : null)
        ?? base.GetPatternCore(patternInterface);

    protected override AutomationPeer? GetPeerFromPointCore(Point point) => Peers?.HitTest(point) ?? this;

    protected override string GetItemStatusCore() => Peers?.GetSelectionStatus() ?? string.Empty;

    AutomationPeer IKumikoPeerHost.RootPeer => this;

    KumikoStrings IKumikoPeerHost.Strings => Semantics?.Owner.Strings ?? KumikoStrings.Default;

    ScrollState? IKumikoPeerHost.Scroll => Semantics?.Owner.Scroll;

    bool IKumikoPeerHost.HasKeyboardFocus => Semantics is { HasKeyboardFocus: true };

    void IKumikoPeerHost.TakeKeyboardFocus() => Semantics?.TakeKeyboardFocus();

    void IKumikoPeerHost.RequestRedraw() => Semantics?.RequestRedraw();

    Rect IKumikoPeerHost.ToPeerSpace(in KumikoRect bounds) =>
        KumikoPeerGeometry.ToPeerSpace(_canvas, GetBoundingRectangle(), bounds);

    Point IKumikoPeerHost.FromWindow(Point point) => KumikoPeerGeometry.FromWindow(_canvas, point);

    string? IKumikoPeerHost.GetAutomationId(in KumikoSemanticId id) =>
        id is { Role: KumikoSemanticRole.ColumnHeader, SubKey: KumikoColumn column } ? column.ValueName : null;

    IRawElementProviderSimple IKumikoPeerHost.ToProvider(AutomationPeer peer) => ProviderFromPeer(peer);
}
#endif
