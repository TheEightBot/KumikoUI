#if WINDOWS || HAS_UNO
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using IValueProvider = Microsoft.UI.Xaml.Automation.Provider.IValueProvider; // MAUI has one too
using Point = Windows.Foundation.Point;
using Rect = Windows.Foundation.Rect;

namespace KumikoUI.Hosting.Accessibility;

/// <summary>
/// The automation peer of one element of a <see cref="KumikoSemanticTree"/>. It holds only the element's id and asks the tree
/// for everything else, so it always answers with what the control shows now; an element that is gone answers with empty values
/// and refuses its patterns with <see cref="ElementNotAvailableException"/>.
/// </summary>
/// <remarks>
/// It has every item pattern an element can need and offers, in <see cref="GetPatternCore"/>, those that fit the element's role,
/// states and actions.
/// </remarks>
internal sealed partial class KumikoNodePeer : AutomationPeer, IInvokeProvider, IToggleProvider, IValueProvider, IRangeValueProvider,
    IExpandCollapseProvider, ISelectionItemProvider, IGridItemProvider, ITableItemProvider, IScrollItemProvider, IVirtualizedItemProvider
{
    private const KumikoSemanticStates CheckStates =
        KumikoSemanticStates.Checked | KumikoSemanticStates.Unchecked | KumikoSemanticStates.Indeterminate;

    private readonly KumikoSemanticPeers _peers;
    private Told _told;

    public KumikoNodePeer(KumikoSemanticPeers peers, in KumikoSemanticNode node)
    {
        _peers = peers;
        Id = node.Id;
        _told = Describe(node);
    }

    /// <summary>The element.</summary>
    internal KumikoSemanticId Id { get; }

    /// <summary>When the peer was last asked for, to drop the oldest.</summary>
    internal int LastUsed { get; set; }

    /// <summary>Whether the element was selected at the last <see cref="RaiseChanges"/>.</summary>
    internal bool WasSelected => _told.Selected;

    private KumikoStrings Strings => _peers.Host.Strings;

    private bool TryGetNode(out KumikoSemanticNode node) => _peers.Tree.TryGetNode(Id, out node);

    private KumikoSemanticNode NodeOrThrow() => TryGetNode(out var node) ? node : throw new ElementNotAvailableException();

    private static bool Has(in KumikoSemanticNode node, KumikoSemanticStates any) => (node.States & any) != 0;

    private static bool Offers(in KumikoSemanticNode node, KumikoSemanticActions any) => (node.Actions & any) != 0;

    // ── Tree ─────────────────────────────────────────────────────

    protected override IList<AutomationPeer> GetChildrenCore() => _peers.GetChildren(Id);

    protected override AutomationPeer? GetPeerFromPointCore(Point point) => _peers.HitTest(point) ?? this;

    // ── What it is ───────────────────────────────────────────────

    protected override AutomationControlType GetAutomationControlTypeCore() => ControlType(Id.Role);

    internal static AutomationControlType ControlType(KumikoSemanticRole role) => role switch
    {
        KumikoSemanticRole.Pane or KumikoSemanticRole.TabPanel => AutomationControlType.Pane,
        KumikoSemanticRole.Toolbar => AutomationControlType.ToolBar,
        KumikoSemanticRole.Text or KumikoSemanticRole.Heading => AutomationControlType.Text,
        KumikoSemanticRole.Image or KumikoSemanticRole.GraphicsSymbol => AutomationControlType.Image,
        KumikoSemanticRole.Dialog => AutomationControlType.Window,
        KumikoSemanticRole.Button or KumikoSemanticRole.ToggleButton => AutomationControlType.Button,
        KumikoSemanticRole.Link => AutomationControlType.Hyperlink,
        KumikoSemanticRole.CheckBox => AutomationControlType.CheckBox,
        KumikoSemanticRole.RadioButton => AutomationControlType.RadioButton,
        KumikoSemanticRole.TextBox => AutomationControlType.Edit,
        KumikoSemanticRole.ComboBox => AutomationControlType.ComboBox,
        KumikoSemanticRole.SpinButton => AutomationControlType.Spinner,
        KumikoSemanticRole.List => AutomationControlType.List,
        KumikoSemanticRole.ListItem => AutomationControlType.ListItem,
        KumikoSemanticRole.Menu => AutomationControlType.Menu,
        KumikoSemanticRole.MenuItem => AutomationControlType.MenuItem,
        KumikoSemanticRole.TabList => AutomationControlType.Tab,
        KumikoSemanticRole.Tab => AutomationControlType.TabItem,
        KumikoSemanticRole.Splitter => AutomationControlType.Thumb,
        KumikoSemanticRole.Grid or KumikoSemanticRole.TreeGrid => AutomationControlType.DataGrid,
        KumikoSemanticRole.Calendar => AutomationControlType.Calendar,
        KumikoSemanticRole.HeaderRow => AutomationControlType.Header,
        KumikoSemanticRole.Row => AutomationControlType.DataItem,
        KumikoSemanticRole.ColumnHeader or KumikoSemanticRole.RowHeader => AutomationControlType.HeaderItem,
        KumikoSemanticRole.Cell => AutomationControlType.Custom, // UI Automation has no cell type; the patterns say it is one
        KumikoSemanticRole.GraphicsDocument => AutomationControlType.Document,
        _ => AutomationControlType.Group,
    };

    protected override string GetLocalizedControlTypeCore()
    {
        if (TryGetNode(out var node) && node.RoleDescription is { Length: > 0 } description) return description;
        return Id.Role == KumikoSemanticRole.Cell ? Strings.AccessibleCellRoleName : base.GetLocalizedControlTypeCore() ?? string.Empty;
    }

    protected override string GetClassNameCore() => Id.Role.ToString();

    protected override string GetAutomationIdCore() => _peers.Host.GetAutomationId(Id) ?? string.Empty;

    protected override string GetNameCore() => TryGetNode(out var node) ? NameOf(node) : string.Empty;

    /// <summary>The name; for a cell what it shows, or for a check box, which shows no text, its column.</summary>
    private string NameOf(in KumikoSemanticNode node)
    {
        if (node.Name is { } name) return name;
        if (node.Role is not (KumikoSemanticRole.Cell or KumikoSemanticRole.RowHeader or KumikoSemanticRole.Text or KumikoSemanticRole.ListItem))
            return string.Empty;
        if (node.Value is { } value) return value;
        if (!Has(node, CheckStates)) return string.Empty;
        var headers = new List<KumikoSemanticId>(1);
        _peers.Tree.GetHeaders(Id, KumikoHeaderAxis.Column, headers);
        return headers.Count > 0 && _peers.Tree.TryGetNode(headers[0], out var header) ? header.Name ?? string.Empty : string.Empty;
    }

    protected override string GetHelpTextCore() => TryGetNode(out var node) ? node.Description ?? string.Empty : string.Empty;

    protected override string GetItemStatusCore() => TryGetNode(out var node) ? ItemStatusOf(node) : string.Empty;

    /// <summary>A header's sort and filter, which UI Automation has no property for.</summary>
    private string ItemStatusOf(in KumikoSemanticNode node)
    {
        string? sort = node.SortDirection switch
        {
            KumikoSortDirection.Ascending => Strings.AccessibleSortedAscending,
            KumikoSortDirection.Descending => Strings.AccessibleSortedDescending,
            _ => null,
        };
        string? filter = Has(node, KumikoSemanticStates.Filtered) ? Strings.AccessibleFiltered : null;
        return sort is not null && filter is not null ? $"{sort}, {filter}" : sort ?? filter ?? string.Empty;
    }

    protected override int GetLevelCore() => TryGetNode(out var node) && node.Level > 0 ? node.Level : base.GetLevelCore();

    protected override int GetPositionInSetCore() =>
        TryGetNode(out var node) && node.PositionInSet > 0 ? node.PositionInSet : base.GetPositionInSetCore();

    protected override int GetSizeOfSetCore() => TryGetNode(out var node) && node.SetSize > 0 ? node.SetSize : base.GetSizeOfSetCore();

    protected override AutomationHeadingLevel GetHeadingLevelCore() =>
        Id.Role == KumikoSemanticRole.Heading && TryGetNode(out var node) && node.Level is >= 1 and <= 9
            ? (AutomationHeadingLevel)node.Level
            : AutomationHeadingLevel.None;

    protected override AutomationOrientation GetOrientationCore() => TryGetNode(out var node)
        ? node.Orientation switch
        {
            KumikoOrientation.Horizontal => AutomationOrientation.Horizontal,
            KumikoOrientation.Vertical => AutomationOrientation.Vertical,
            _ => AutomationOrientation.None,
        }
        : AutomationOrientation.None;

    protected override AutomationPeer? GetLabeledByCore() =>
        TryGetNode(out var node) && !node.LabeledBy.IsEmpty ? _peers.GetPeer(node.LabeledBy) : null;

    protected override IReadOnlyList<AutomationPeer>? GetControlledPeersCore() =>
        TryGetNode(out var node) && _peers.GetPeer(node.Controls) is { } peer ? [peer] : null;

    // ── States ───────────────────────────────────────────────────

    protected override Rect GetBoundingRectangleCore() =>
        TryGetNode(out var node) && node.Bounds is { Width: > 0, Height: > 0 } bounds ? _peers.Host.ToPeerSpace(bounds) : default;

    protected override Point GetClickablePointCore()
    {
        var bounds = GetBoundingRectangleCore();
        return new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    }

    protected override bool IsOffscreenCore() =>
        !TryGetNode(out var node) || Has(node, KumikoSemanticStates.Offscreen) || node.Bounds is not { Width: > 0, Height: > 0 };

    protected override bool IsEnabledCore() => TryGetNode(out var node) && !Has(node, KumikoSemanticStates.Disabled);

    protected override bool IsControlElementCore() => true;

    protected override bool IsContentElementCore() => true;

    protected override bool IsPasswordCore() => false;

    protected override bool IsDataValidForFormCore() => !TryGetNode(out var node) || !Has(node, KumikoSemanticStates.Invalid);

    protected override bool IsRequiredForFormCore() => TryGetNode(out var node) && Has(node, KumikoSemanticStates.Required);

    protected override bool IsDialogCore() => Id.Role == KumikoSemanticRole.Dialog;

    protected override bool IsKeyboardFocusableCore() =>
        TryGetNode(out var node) && (Has(node, KumikoSemanticStates.Focusable) || Offers(node, KumikoSemanticActions.Focus));

    protected override bool HasKeyboardFocusCore() =>
        _peers.Host.HasKeyboardFocus && _peers.Tree.IdComparer.Equals(Id, _peers.Tree.Focused);

    protected override void SetFocusCore()
    {
        if (Offers(NodeOrThrow(), KumikoSemanticActions.Focus)) Perform(KumikoSemanticActions.Focus);
        _peers.Host.TakeKeyboardFocus();
    }

    protected override void ShowContextMenuCore() => Perform(KumikoSemanticActions.ShowMenu);

    // ── Patterns ─────────────────────────────────────────────────

    protected override object? GetPatternCore(PatternInterface patternInterface)
    {
        if (_peers.GetTablePattern(Id, patternInterface) is { } table) return table;
        return TryGetNode(out var node) && Supports(node, patternInterface) ? this : base.GetPatternCore(patternInterface);
    }

    private static bool Supports(in KumikoSemanticNode node, PatternInterface pattern) => pattern switch
    {
        PatternInterface.Invoke => Offers(node, KumikoSemanticActions.Activate) && node.Role != KumikoSemanticRole.CheckBox,
        PatternInterface.Toggle => Has(node, CheckStates | KumikoSemanticStates.Pressed) || node.Role == KumikoSemanticRole.ToggleButton,
        PatternInterface.RangeValue => HasRange(node),
        PatternInterface.Value => !HasRange(node) &&
            (Offers(node, KumikoSemanticActions.SetValue) || node.Value is not null ||
             node.Role is KumikoSemanticRole.TextBox or KumikoSemanticRole.ComboBox),
        PatternInterface.ExpandCollapse => Has(node, KumikoSemanticStates.Expanded | KumikoSemanticStates.Collapsed) ||
            Offers(node, KumikoSemanticActions.Expand | KumikoSemanticActions.Collapse),
        PatternInterface.SelectionItem => Has(node, KumikoSemanticStates.Selectable),
        PatternInterface.GridItem or PatternInterface.TableItem =>
            node.Role == KumikoSemanticRole.Cell && node is { RowIndex: >= 0, ColumnIndex: >= 0 },
        PatternInterface.ScrollItem => Offers(node, KumikoSemanticActions.ScrollIntoView),
        PatternInterface.VirtualizedItem => Offers(node, KumikoSemanticActions.ScrollIntoView) &&
            node.Role is KumikoSemanticRole.Row or KumikoSemanticRole.Cell or KumikoSemanticRole.ListItem,
        _ => false,
    };

    private static bool HasRange(in KumikoSemanticNode node) => node.Range.Maximum > node.Range.Minimum;

    /// <summary>Runs an action and reports the failures the way UI Automation expects.</summary>
    private void Perform(KumikoSemanticActions action, string? text = null, double number = 0)
    {
        if (Has(NodeOrThrow(), KumikoSemanticStates.Disabled)) throw new ElementNotEnabledException();
        var args = new KumikoSemanticActionArgs { Text = text, Number = number, Origin = KumikoChangeOrigin.AssistiveTechnology };
        if (!_peers.Tree.Perform(Id, action, args))
            throw new InvalidOperationException($"The element cannot do this now: {action}.");
    }

    void IInvokeProvider.Invoke() => Perform(KumikoSemanticActions.Activate);

    ToggleState IToggleProvider.ToggleState => ToggleOf(NodeOrThrow());

    void IToggleProvider.Toggle() =>
        Perform(Offers(NodeOrThrow(), KumikoSemanticActions.Toggle) ? KumikoSemanticActions.Toggle : KumikoSemanticActions.Activate);

    private static ToggleState ToggleOf(in KumikoSemanticNode node) =>
        Has(node, KumikoSemanticStates.Checked | KumikoSemanticStates.Pressed) ? ToggleState.On
        : Has(node, KumikoSemanticStates.Indeterminate) ? ToggleState.Indeterminate
        : ToggleState.Off;

    bool IValueProvider.IsReadOnly => IsReadOnly(NodeOrThrow());

    string IValueProvider.Value => NodeOrThrow().Value ?? string.Empty;

    void IValueProvider.SetValue(string value) => Perform(KumikoSemanticActions.SetValue, value ?? string.Empty);

    private static bool IsReadOnly(in KumikoSemanticNode node) => !Offers(node, KumikoSemanticActions.SetValue);

    bool IRangeValueProvider.IsReadOnly => IsReadOnly(NodeOrThrow());

    double IRangeValueProvider.Value => NodeOrThrow().Range.Value;

    double IRangeValueProvider.Minimum => NodeOrThrow().Range.Minimum;

    double IRangeValueProvider.Maximum => NodeOrThrow().Range.Maximum;

    double IRangeValueProvider.SmallChange => NodeOrThrow().Range.SmallChange;

    double IRangeValueProvider.LargeChange => NodeOrThrow().Range.SmallChange;

    void IRangeValueProvider.SetValue(double value) => Perform(KumikoSemanticActions.SetValue, number: value);

    ExpandCollapseState IExpandCollapseProvider.ExpandCollapseState => ExpansionOf(NodeOrThrow());

    void IExpandCollapseProvider.Expand() => Perform(KumikoSemanticActions.Expand);

    void IExpandCollapseProvider.Collapse() => Perform(KumikoSemanticActions.Collapse);

    private static ExpandCollapseState ExpansionOf(in KumikoSemanticNode node) =>
        Has(node, KumikoSemanticStates.Expanded) || Offers(node, KumikoSemanticActions.Collapse) ? ExpandCollapseState.Expanded
        : Has(node, KumikoSemanticStates.Collapsed) || Offers(node, KumikoSemanticActions.Expand) ? ExpandCollapseState.Collapsed
        : ExpandCollapseState.LeafNode;

    bool ISelectionItemProvider.IsSelected => IsSelected(NodeOrThrow());

    IRawElementProviderSimple? ISelectionItemProvider.SelectionContainer => TableProvider();

    void ISelectionItemProvider.Select() => Perform(KumikoSemanticActions.Select);

    void ISelectionItemProvider.AddToSelection()
    {
        if (!IsSelected(NodeOrThrow())) Perform(KumikoSemanticActions.AddToSelection);
    }

    void ISelectionItemProvider.RemoveFromSelection()
    {
        if (IsSelected(NodeOrThrow())) Perform(KumikoSemanticActions.RemoveFromSelection);
    }

    private static bool IsSelected(in KumikoSemanticNode node) => Has(node, KumikoSemanticStates.Selected);

    int IGridItemProvider.Row
    {
        get
        {
            var node = NodeOrThrow();
            return _peers.Tree.TryGetCollection(_peers.GetTable(node), out var info) ? node.RowIndex - info.HeaderRowCount : node.RowIndex;
        }
    }

    int IGridItemProvider.Column => NodeOrThrow().ColumnIndex;

    int IGridItemProvider.RowSpan => Math.Max(1, NodeOrThrow().RowSpan);

    int IGridItemProvider.ColumnSpan => Math.Max(1, NodeOrThrow().ColumnSpan);

    IRawElementProviderSimple? IGridItemProvider.ContainingGrid => TableProvider();

    private IRawElementProviderSimple? TableProvider() =>
        _peers.GetPeer(_peers.GetTable(NodeOrThrow())) is { } peer ? _peers.Host.ToProvider(peer) : null;

    IRawElementProviderSimple[] ITableItemProvider.GetColumnHeaderItems() => Headers(KumikoHeaderAxis.Column);

    IRawElementProviderSimple[] ITableItemProvider.GetRowHeaderItems() => Headers(KumikoHeaderAxis.Row);

    private IRawElementProviderSimple[] Headers(KumikoHeaderAxis axis)
    {
        var ids = new List<KumikoSemanticId>(1);
        _peers.Tree.GetHeaders(Id, axis, ids);
        return _peers.GetProviders(ids);
    }

    void IScrollItemProvider.ScrollIntoView() => Perform(KumikoSemanticActions.ScrollIntoView);

    void IVirtualizedItemProvider.Realize() => Perform(KumikoSemanticActions.ScrollIntoView);

    // ── Events ───────────────────────────────────────────────────

    /// <summary>What a client was last told.</summary>
    private readonly record struct Told(
        string Name, string Help, string Status, string Value, bool ReadOnly, bool Selected, double Range,
        ToggleState Toggle, ExpandCollapseState Expansion, bool Enabled);

    private Told Describe(in KumikoSemanticNode node) => new(
        NameOf(node), node.Description ?? string.Empty, ItemStatusOf(node), node.Value ?? string.Empty,
        IsReadOnly(node), IsSelected(node) && Has(node, KumikoSemanticStates.Selectable), node.Range.Value, ToggleOf(node), ExpansionOf(node),
        !Has(node, KumikoSemanticStates.Disabled));

    /// <summary>Raises an event for every property that differs from what clients were told. True when its selection changed.</summary>
    internal bool RaiseChanges()
    {
        if (!TryGetNode(out var node)) return false;
        var was = _told;
        var now = _told = Describe(node);
        if (was == now) return false;

        if (was.Name != now.Name) RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, was.Name, now.Name);
        if (was.Help != now.Help) RaisePropertyChangedEvent(AutomationElementIdentifiers.HelpTextProperty, was.Help, now.Help);
        if (was.Status != now.Status) RaisePropertyChangedEvent(AutomationElementIdentifiers.ItemStatusProperty, was.Status, now.Status);
        if (was.Enabled != now.Enabled) RaisePropertyChangedEvent(AutomationElementIdentifiers.IsEnabledProperty, was.Enabled, now.Enabled);
        if (was.Value != now.Value && Supports(node, PatternInterface.Value))
            RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, was.Value, now.Value);
        if (was.ReadOnly != now.ReadOnly && Supports(node, PatternInterface.Value))
            RaisePropertyChangedEvent(ValuePatternIdentifiers.IsReadOnlyProperty, was.ReadOnly, now.ReadOnly);
        if (was.Range != now.Range && HasRange(node))
            RaisePropertyChangedEvent(RangeValuePatternIdentifiers.ValueProperty, was.Range, now.Range);
        if (was.Toggle != now.Toggle && Supports(node, PatternInterface.Toggle))
            RaisePropertyChangedEvent(TogglePatternIdentifiers.ToggleStateProperty, was.Toggle, now.Toggle);
        if (was.Expansion != now.Expansion && Supports(node, PatternInterface.ExpandCollapse))
            RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty, was.Expansion, now.Expansion);
        if (was.Selected != now.Selected)
            RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, was.Selected, now.Selected);
        return was.Selected != now.Selected;
    }
}
#endif
