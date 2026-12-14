#if IOS || MACCATALYST
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using CoreGraphics;
using Foundation;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Rendering;
using UIKit;

namespace KumikoUI.Maui.Accessibility;

/// <summary>
/// Shows a drawn control to VoiceOver and Switch Control (#456). The canvas gets one accessibility element, a data table that
/// is not read itself and answers with an element for each thing on screen.
/// </summary>
/// <remarks>
/// It is attached to the platform view as it is, software or GPU; no view is subclassed. The view retains the table, so the
/// table and its elements hold this adapter, and through it the control, weakly.
/// </remarks>
internal sealed class KumikoAccessibilityContainer : KumikoSemanticsAdapter
{
    // Elements kept for rows that scrolled away, so VoiceOver finds the same one when it steps back
    private const int MaxElements = 512;

    // Every view has this property; the binding offers it only for types that declare the container protocol
    private static readonly NSString s_elementsKey = new("accessibilityElements");

    private readonly Table _table;
    private Dictionary<KumikoSemanticId, Element>? _pool;
    private KumikoSemanticId _read;

    public KumikoAccessibilityContainer(IKumikoSemanticsOwner owner, UIView view) : base(owner)
    {
        View = view;
        _table = new Table(this, view);
        using var elements = NSArray.FromNSObjects(_table);
        view.SetValueForKey(elements, s_elementsKey);
    }

    private UIView View { get; }

    /// <inheritdoc/>
    protected override bool IsListening => UIAccessibility.IsVoiceOverRunning || UIAccessibility.IsSwitchControlRunning;

    /// <inheritdoc/>
    protected override bool IsReaderInside => !_read.IsEmpty;

    /// <inheritdoc/>
    protected override bool MoveReader(in KumikoSemanticId id)
    {
        if (Elements is not { } elements || elements.IndexOf(id) < 0) return false;
        UIAccessibility.PostNotification(UIAccessibilityPostNotification.LayoutChanged, GetElement(id));
        return true;
    }

    /// <inheritdoc/>
    protected override void Publish(in KumikoSemanticsChange change)
    {
        // Values and states are read when VoiceOver comes to them; only a new layout has to be told
        if ((change.Kind & (KumikoSemanticsChangeKind.Structure | KumikoSemanticsChangeKind.Bounds)) == 0) return;
        Trim();
        UIAccessibility.PostNotification(UIAccessibilityPostNotification.LayoutChanged, null!);
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        using var none = new NSArray(); // the binding takes no null
        View.SetValueForKey(none, s_elementsKey);
        _pool = null;
        _read = default;
        base.Dispose();
    }

    private Element GetElement(in KumikoSemanticId id)
    {
        _pool ??= new Dictionary<KumikoSemanticId, Element>(Tree!.IdComparer);
        if (!_pool.TryGetValue(id, out var element)) _pool.Add(id, element = new Element(this, _table, id));
        return element;
    }

    private void Trim()
    {
        if (_pool is not { Count: > MaxElements } || Elements is not { } elements) return;
        foreach (var id in _pool.Keys) // removing while enumerating is allowed
            if (elements.IndexOf(id) < 0 && !Tree!.IdComparer.Equals(id, _read)) _pool.Remove(id);
    }

    private CGRect ToScreen(in KumikoRect bounds) =>
        UIAccessibility.ConvertFrameToScreenCoordinates(new CGRect(bounds.X, bounds.Y, bounds.Width, bounds.Height), View);

    /// <summary>A three-finger swipe: one page of rows, and which rows are on screen then.</summary>
    private bool Scroll(UIAccessibilityScrollDirection direction)
    {
        if (Elements is not { } elements || Tree is not { } tree) return false;
        var action = direction switch
        {
            UIAccessibilityScrollDirection.Down or UIAccessibilityScrollDirection.Next => KumikoSemanticActions.ScrollForward,
            UIAccessibilityScrollDirection.Up or UIAccessibilityScrollDirection.Previous => KumikoSemanticActions.ScrollBackward,
            _ => KumikoSemanticActions.None,
        };
        if (action == KumikoSemanticActions.None || !elements.Perform(tree.Root, action)) return false;

        elements.Invalidate();
        using var status = new NSString(ScrollStatus(elements, tree));
        UIAccessibility.PostNotification(UIAccessibilityPostNotification.PageScrolled, status);
        return true;
    }

    private string ScrollStatus(KumikoSpokenElements elements, KumikoSemanticTree tree)
    {
        if (!tree.TryGetCollection(tree.Root, out var info)) return string.Empty;
        int first = int.MaxValue, last = 0;
        foreach (var id in elements.Elements)
        {
            if (id.Role != KumikoSemanticRole.Cell || !tree.TryGetNode(id, out var node)) continue;
            int row = node.RowIndex - info.HeaderRowCount + 1;
            first = Math.Min(first, row);
            last = Math.Max(last, row);
        }
        return last == 0 ? string.Empty : string.Format(CultureInfo.CurrentCulture, Owner.Strings.AccessibleScrollStatus,
            first, last, info.RowCount - info.HeaderRowCount);
    }

    /// <summary>The container of the elements. Rows are numbered with the header row, columns as on screen.</summary>
    [Register("KumikoAccessibilityTable")]
    private sealed class Table : UIAccessibilityElement, IUIAccessibilityContainerDataTable
    {
        private readonly WeakReference<KumikoAccessibilityContainer> _owner;

        private KumikoAccessibilityContainer? Owner => _owner.TryGetTarget(out var owner) ? owner : null;

        public Table(KumikoAccessibilityContainer owner, UIView view) : base(view) => _owner = new(owner);

        public override bool IsAccessibilityElement
        {
            get => false;
            set { }
        }

        public override CGRect AccessibilityFrame
        {
            get => Owner is { } owner ? UIAccessibility.ConvertFrameToScreenCoordinates(owner.View.Bounds, owner.View) : default;
            set { }
        }

        [Export("accessibilityContainerType")]
        [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Called from Objective-C.")]
        public UIAccessibilityContainerType ContainerType => UIAccessibilityContainerType.DataTable;

        [Export("accessibilityElementCount")]
        public nint ElementCount() => Owner?.Elements?.Elements.Count ?? 0;

        [Export("accessibilityElementAtIndex:")]
        public Element? ElementAt(nint index) =>
            Owner?.Elements?.Elements is { } ids && index >= 0 && index < ids.Count ? Owner!.GetElement(ids[(int)index]) : null;

        [Export("indexOfAccessibilityElement:")]
        public nint IndexOf(NSObject element) =>
            element is Element { Id: var id } && Owner?.Elements is { } elements && elements.IndexOf(id) is >= 0 and var index
                ? index
                : NSRange.NotFound;

        [Export("accessibilityScroll:")]
        public bool OnScroll(UIAccessibilityScrollDirection direction) => Owner?.Scroll(direction) == true;

        public nuint AccessibilityRowCount => Count(static info => info.RowCount);

        public nuint AccessibilityColumnCount => Count(static info => info.ColumnCount);

        public IUIAccessibilityContainerDataTableCell? GetAccessibilityDataTableCellElement(nuint row, nuint column) =>
            Owner?.Elements is not null && Owner?.Tree is { } tree && tree.GetItem(tree.Root, (int)row, (int)column) is { IsEmpty: false } id
                ? Owner!.GetElement(id)
                : null;

        [Export("accessibilityHeaderElementsForColumn:")]
        public IUIAccessibilityContainerDataTableCell[]? GetAccessibilityHeaderElementsForColumn(nuint column) =>
            Owner?.Elements is not null && Owner?.Tree is { } tree && tree.TryGetCollection(tree.Root, out var info) &&
            info.HeaderRowCount > 0 && tree.GetItem(tree.Root, 0, (int)column) is { IsEmpty: false } id
                ? [Owner!.GetElement(id)]
                : null;

        private nuint Count(Func<KumikoCollectionInfo, int> count) =>
            Owner?.Elements is not null && Owner?.Tree is { } tree && tree.TryGetCollection(tree.Root, out var info)
                ? (nuint)count(info)
                : 0;
    }

    /// <summary>One element. It keeps the id only and asks the tree when VoiceOver asks it.</summary>
    [Register("KumikoAccessibilityElement")]
    private sealed class Element : UIAccessibilityElement, IUIAccessibilityContainerDataTableCell
    {
        private readonly WeakReference<KumikoAccessibilityContainer> _owner;

        private KumikoAccessibilityContainer? Owner => _owner.TryGetTarget(out var owner) ? owner : null;

        public Element(KumikoAccessibilityContainer owner, NSObject table, in KumikoSemanticId id) : base(table)
        {
            _owner = new(owner);
            Id = id;
        }

        public KumikoSemanticId Id { get; }

        private bool TryDescribe(out KumikoSpokenElement element)
        {
            if (Owner?.Elements is { } elements) return elements.TryDescribe(Id, out element);
            element = default;
            return false;
        }

        private KumikoSemanticNode Node => TryDescribe(out var element) ? element.Node : new KumikoSemanticNode();

        public override bool IsAccessibilityElement
        {
            get => TryDescribe(out _);
            set { }
        }

        public override CGRect AccessibilityFrame
        {
            get => Owner?.ToScreen(Node.Bounds) ?? default;
            set { }
        }

        public override string? AccessibilityLabel
        {
            get => !TryDescribe(out var element) ? null
                : element.Node.RoleDescription is { Length: > 0 } role ? $"{element.Label}, {role}" : element.Label;
            set { }
        }

        public override string? AccessibilityValue
        {
            get => !TryDescribe(out var element) ? null
                : element.Value is null ? element.State
                : element.State is null ? element.Value : $"{element.Value}, {element.State}";
            set { }
        }

        public override string? AccessibilityHint
        {
            get => TryDescribe(out var element) ? element.Hint : null;
            set { }
        }

        public override ulong AccessibilityTraits
        {
            get => (ulong)TraitsOf(Node);
            set { }
        }

        private static UIAccessibilityTrait TraitsOf(in KumikoSemanticNode node)
        {
            var traits = node.Role switch
            {
                KumikoSemanticRole.ColumnHeader or KumikoSemanticRole.RowHeader or KumikoSemanticRole.Heading => UIAccessibilityTrait.Header,
                KumikoSemanticRole.Button or KumikoSemanticRole.ToggleButton or KumikoSemanticRole.CheckBox or
                    KumikoSemanticRole.RadioButton or KumikoSemanticRole.ComboBox or KumikoSemanticRole.MenuItem or
                    KumikoSemanticRole.Tab => UIAccessibilityTrait.Button,
                KumikoSemanticRole.Link => UIAccessibilityTrait.Link,
                KumikoSemanticRole.Image or KumikoSemanticRole.GraphicsSymbol => UIAccessibilityTrait.Image,
                KumikoSemanticRole.Text => UIAccessibilityTrait.StaticText,
                _ => UIAccessibilityTrait.None,
            };
            if (node.Role == KumikoSemanticRole.ColumnHeader && KumikoSpokenElements.IsActivatable(node) ||
                (node.Actions & KumikoSemanticActions.Toggle) != 0) traits |= UIAccessibilityTrait.Button;
            if ((node.Actions & (KumikoSemanticActions.Increment | KumikoSemanticActions.Decrement)) != 0) traits |= UIAccessibilityTrait.Adjustable;
            if ((node.States & (KumikoSemanticStates.Selected | KumikoSemanticStates.Pressed)) != 0) traits |= UIAccessibilityTrait.Selected;
            if ((node.States & KumikoSemanticStates.Disabled) != 0) traits |= UIAccessibilityTrait.NotEnabled;
            return traits;
        }

        public override UIAccessibilityCustomAction[]? AccessibilityCustomActions
        {
            get
            {
                if (Owner?.Elements is not { } elements) return null;
                var actions = new List<KumikoSpokenAction>();
                elements.GetActions(Id, actions);
                return actions.Count == 0 ? null : actions.ConvertAll(action => new UIAccessibilityCustomAction(action.Label,
                    new UIAccessibilityCustomActionHandler(_ =>
                        Owner?.Elements?.Perform(action.Target, action.Action, customId: action.CustomId) == true))).ToArray();
            }
            set { }
        }

        // ── What VoiceOver does ──────────────────────────────────

        [Export("accessibilityActivate")]
        public bool Activate() => Owner?.Elements?.Activate(Id) == true;

        [Export("accessibilityIncrement")]
        public void Increment() => Owner?.Elements?.Perform(Id, KumikoSemanticActions.Increment);

        [Export("accessibilityDecrement")]
        public void Decrement() => Owner?.Elements?.Perform(Id, KumikoSemanticActions.Decrement);

        [Export("accessibilityScroll:")]
        public bool OnScroll(UIAccessibilityScrollDirection direction) => Owner?.Scroll(direction) == true;

        /// <summary>The two-finger scrub: closes the popup the element is in, or cancels the edit.</summary>
        [Export("accessibilityPerformEscape")]
        public bool Escape()
        {
            var id = Id;
            while (!id.IsEmpty && Owner?.Tree is { } tree && tree.TryGetNode(id, out var node))
            {
                if ((node.Actions & KumikoSemanticActions.CancelEdit) != 0)
                    return Owner!.Elements!.Perform(id, KumikoSemanticActions.CancelEdit);
                id = node.Parent;
            }
            return false;
        }

        [Export("accessibilityElementDidBecomeFocused")]
        public void DidBecomeFocused()
        {
            if (Owner is not { } owner) return;
            owner._read = Id;
            // Reading a row that is cut off at the edge brings it into view
            owner.Elements?.Perform(Id, KumikoSemanticActions.ScrollIntoView);
        }

        [Export("accessibilityElementDidLoseFocus")]
        public void DidLoseFocus()
        {
            if (Owner is { Tree: { } tree } owner && tree.IdComparer.Equals(owner._read, Id)) owner._read = default;
        }

        // ── The table cell ───────────────────────────────────────

        public NSRange GetAccessibilityRowRange() => RangeOf(Node.RowIndex, Node.RowSpan);

        public NSRange GetAccessibilityColumnRange() => RangeOf(Node.ColumnIndex, Node.ColumnSpan);

        private static NSRange RangeOf(int index, int span) => index < 0 ? new NSRange(NSRange.NotFound, 0) : new NSRange(index, Math.Max(1, span));
    }
}
#endif
