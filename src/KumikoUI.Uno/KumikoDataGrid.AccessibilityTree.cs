using System.Diagnostics.CodeAnalysis;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Hosting.Accessibility;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Point = Windows.Foundation.Point;
using Rect = Windows.Foundation.Rect;

namespace KumikoUI.Uno;

/// <summary>
/// The rows, cells and headers of <see cref="KumikoDataGrid"/> for assistive technologies (#456, #338). The tree is made when a
/// client first asks the grid's automation peer for its children, and dropped when the grid is unloaded.
/// </summary>
/// <remarks>
/// WinUI and Uno's Windows, Android and iOS heads show peers that have no element behind them. Uno's macOS, Linux and
/// WebAssembly heads build their accessibility tree from the visual tree alone and never ask for such peers, so there the grid
/// stays one element with announcements.
/// </remarks>
public partial class KumikoDataGrid
{
    private KumikoSemanticPeers? _semanticPeers;

    /// <summary>Identifies the <see cref="AccessibilityTreeMode"/> dependency property.</summary>
    public static readonly DependencyProperty AccessibilityTreeModeProperty =
        DependencyProperty.Register(
            nameof(AccessibilityTreeMode), typeof(KumikoAccessibilityTreeMode), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoAccessibilityTreeMode.Auto, static (d, e) =>
            {
                if ((KumikoAccessibilityTreeMode)e.NewValue == KumikoAccessibilityTreeMode.Off)
                    ((KumikoDataGrid)d).DropSemanticTree();
            }));

    /// <summary>
    /// Whether screen readers can move through the grid's headers, rows and cells. By default they can, on the platforms that
    /// support it; with <see cref="KumikoAccessibilityTreeMode.Off"/> the grid is one element with a name, a hint and
    /// announcements everywhere.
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
    public KumikoSemanticTree? GetSemanticTree() => _semanticPeers?.Tree;

    /// <summary>Whether a client reads the grid cell by cell, so the grid does not announce the current cell as well.</summary>
    private bool IsSemanticTreeActive => _semanticPeers is { IsActive: true };

    /// <summary>Whether the platform shows automation peers that have no element behind them (checked against Uno 7.0).</summary>
    /// <remarks>Tests set it; they run on heads that do not.</remarks>
    internal static bool ShowsVirtualPeers { get; set; } =
        !OperatingSystem.IsBrowser() && !OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS();

    /// <summary>The peers made so far, for tests.</summary>
    internal KumikoSemanticPeers? SemanticPeers => _semanticPeers;

    /// <summary>The peers of the grid's elements, made on first use; null when the grid is to stay one element.</summary>
    internal KumikoSemanticPeers? GetSemanticPeers(IKumikoPeerHost host)
    {
        if (_semanticPeers is not null) return _semanticPeers;
        if (_isUnloaded || AccessibilityTreeMode == KumikoAccessibilityTreeMode.Off || !ShowsVirtualPeers) return null;
        var source = new KumikoGridElementSource(_engine) { Name = GridDescription, Description = GridHint ?? GetEmptyViewHint() };
        return _semanticPeers = new KumikoSemanticPeers(new KumikoSemanticTree(source), host);
    }

    private void UpdateSemanticTreeTexts()
    {
        if (_semanticPeers?.Tree.Source is not KumikoGridElementSource source) return;
        source.Name = GridDescription;
        source.Description = GridHint ?? GetEmptyViewHint();
    }

    private void DropSemanticTree()
    {
        _semanticPeers?.Dispose();
        _semanticPeers = null;
    }

    /// <summary>After each frame. Costs a null check until a client asked for the tree.</summary>
    private void UpdateSemanticTree() => _semanticPeers?.OnFrameRendered(DispatcherQueue);

    internal ScrollState SemanticScroll => _scroll;

    internal bool HasSemanticFocus => FocusState != FocusState.Unfocused || _inputProxy.FocusState != FocusState.Unfocused;

    internal void TakeSemanticFocus() => FocusKeyboardInput();

    internal void RequestSemanticRedraw() => RequestRedraw();
}

/// <summary>The grid's peer as the parent of its elements' peers, and the patterns a table has.</summary>
internal sealed partial class KumikoDataGridAutomationPeer : IKumikoPeerHost
{
    private KumikoSemanticPeers? Peers => _grid.GetSemanticPeers(this);

    protected override IList<AutomationPeer>? GetChildrenCore() =>
        Peers is { } peers ? peers.GetChildren(peers.Tree.Root) : base.GetChildrenCore();

    protected override object? GetPatternCore(PatternInterface patternInterface) =>
        (patternInterface is PatternInterface.Grid or PatternInterface.Table or PatternInterface.Selection or PatternInterface.Scroll
            && Peers is { } peers ? peers.GetTablePattern(peers.Tree.Root, patternInterface) : null)
        ?? base.GetPatternCore(patternInterface);

    protected override AutomationPeer? GetPeerFromPointCore(Point point) => Peers?.HitTest(point) ?? this;

    protected override string GetItemStatusCore()
    {
        string status = base.GetItemStatusCore(); // an app-supplied AutomationProperties.ItemStatus
        if (!string.IsNullOrEmpty(status) || Peers is not { } peers) return status;
        return peers.GetSelectionStatus();
    }

    AutomationPeer IKumikoPeerHost.RootPeer => this;

    KumikoStrings IKumikoPeerHost.Strings => _grid.DataSource.Strings;

    ScrollState? IKumikoPeerHost.Scroll => _grid.SemanticScroll;

    bool IKumikoPeerHost.HasKeyboardFocus => _grid.HasSemanticFocus;

    void IKumikoPeerHost.TakeKeyboardFocus() => _grid.TakeSemanticFocus();

    void IKumikoPeerHost.RequestRedraw() => _grid.RequestSemanticRedraw();

    Rect IKumikoPeerHost.ToPeerSpace(in KumikoRect bounds) =>
        KumikoPeerGeometry.ToPeerSpace(_grid, GetBoundingRectangle(), bounds);

    Point IKumikoPeerHost.FromWindow(Point point) => KumikoPeerGeometry.FromWindow(_grid, point);

    string? IKumikoPeerHost.GetAutomationId(in KumikoSemanticId id) =>
        id is { Role: KumikoSemanticRole.ColumnHeader, SubKey: KumikoColumn column } ? column.ValueName : null;

    IRawElementProviderSimple IKumikoPeerHost.ToProvider(AutomationPeer peer) => ProviderFromPeer(peer);
}
