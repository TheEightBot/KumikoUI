#if ANDROID
using Android.OS;
using Android.Views.Accessibility;
using AndroidX.Core.View;
using AndroidX.Core.View.Accessibility;
using AndroidX.CustomView.Widget;
using KumikoUI.Core.Accessibility;
using AccessibilityAction = AndroidX.Core.View.Accessibility.AccessibilityNodeInfoCompat.AccessibilityActionCompat;
using Rect = Android.Graphics.Rect;
using View = Android.Views.View;

namespace KumikoUI.Maui.Accessibility;

/// <summary>
/// Shows a drawn control to TalkBack and other Android accessibility services (#456): each element on screen is a virtual view
/// of the canvas, whose number is the element's handle in the tree.
/// </summary>
/// <remarks>It is attached to the platform view as it is, software or GPU; no view is subclassed.</remarks>
internal sealed class KumikoExploreByTouchAdapter : KumikoSemanticsAdapter
{
    private readonly View _view;
    private readonly Helper _helper;
    private readonly AccessibilityManager? _manager;
    private readonly float _density;
    private readonly Android.Views.ImportantForAccessibility _importance;
    private float _scrolledTo;

    public KumikoExploreByTouchAdapter(IKumikoSemanticsOwner owner, View view) : base(owner)
    {
        _view = view;
        _manager = view.Context?.GetSystemService(Android.Content.Context.AccessibilityService) as AccessibilityManager;
        _density = view.Resources?.DisplayMetrics?.Density ?? 1;

        // The helper makes its view focusable. The canvas is not a keyboard stop: the control's hidden input view has the keyboard.
        bool focusable = view.Focusable;
        _importance = view.ImportantForAccessibility;
        _helper = new Helper(this, view);
        view.Focusable = focusable;
        ViewCompat.SetAccessibilityDelegate(view, _helper);
    }

    /// <summary>Gives the helper a finger that explores the screen. True when it used the event.</summary>
    public bool DispatchHoverEvent(Android.Views.MotionEvent motion) => _helper.DispatchHoverEvent(motion);

    /// <inheritdoc/>
    protected override bool IsListening => _manager is { IsEnabled: true };

    /// <inheritdoc/>
    protected override bool IsReaderInside => _helper.AccessibilityFocusedVirtualViewId != ExploreByTouchHelper.InvalidId;

    /// <inheritdoc/>
    protected override bool MoveReader(in KumikoSemanticId id) =>
        _manager is { IsTouchExplorationEnabled: true } && Elements is { } elements && elements.IndexOf(id) >= 0 &&
        Tree!.GetHandle(id) is var handle && (handle == _helper.AccessibilityFocusedVirtualViewId ||
            _helper.GetAccessibilityNodeProvider(_view)?.PerformAction(
                handle, AccessibilityNodeInfoCompat.ActionAccessibilityFocus, null) == true);

    /// <inheritdoc/>
    protected override void Publish(in KumikoSemanticsChange change)
    {
        const KumikoSemanticsChangeKind Layout =
            KumikoSemanticsChangeKind.Structure | KumikoSemanticsChangeKind.Bounds | KumikoSemanticsChangeKind.Collection;
        if ((change.Kind & Layout) == 0 && Elements is { } elements && elements.IndexOf(change.Node) >= 0)
            _helper.InvalidateVirtualView(Tree!.GetHandle(change.Node));
        else
            _helper.InvalidateRoot();

        if ((change.Kind & KumikoSemanticsChangeKind.Selection) != 0) SendSelected();
        if (change.Origin == KumikoChangeOrigin.Viewport) SendScrolled();
    }

    /// <summary>The element being read became selected.</summary>
    private void SendSelected()
    {
        int handle = _helper.AccessibilityFocusedVirtualViewId;
        if (Tree!.TryGetId(handle, out var id) && Tree.TryGetNode(id, out var node) && (node.States & KumikoSemanticStates.Selected) != 0)
            _helper.SendEventForVirtualView(handle, (int)EventTypes.ViewSelected);
    }

    /// <summary>The rows moved: TalkBack says which ones are on screen.</summary>
    private void SendScrolled()
    {
        if (Owner.Scroll is not { } scroll || scroll.OffsetY == _scrolledTo || _view.Parent is not { } parent) return;
        _scrolledTo = scroll.OffsetY;
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            Send(new AccessibilityEvent((int)EventTypes.ViewScrolled));
        }
        else
        {
#pragma warning disable CA1422 // its replacement is new in API 30
            if (AccessibilityEvent.Obtain(EventTypes.ViewScrolled) is { } old) Send(old);
#pragma warning restore CA1422
        }

        void Send(AccessibilityEvent e)
        {
            _view.OnInitializeAccessibilityEvent(e);
            e.SetSource(_view);
            parent.RequestSendAccessibilityEvent(_view, e);
        }
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        ViewCompat.SetAccessibilityDelegate(_view, null);
        _view.ImportantForAccessibility = _importance;
        base.Dispose();
    }

    private KumikoSemanticId IdOf(int handle) => Tree is { } tree && tree.TryGetId(handle, out var id) ? id : default;

    private sealed class Helper(KumikoExploreByTouchAdapter adapter, View host) : ExploreByTouchHelper(host)
    {
        private readonly List<KumikoSpokenAction> _actions = [];
        private readonly Rect _bounds = new();

        // ── Where ────────────────────────────────────────────────

        protected override int GetVirtualViewAt(float x, float y)
        {
            var id = adapter.Elements is { } elements ? elements.HitTest(x / adapter._density, y / adapter._density) : default;
            return id.IsEmpty ? InvalidId : adapter.Tree!.GetHandle(id);
        }

        protected override void GetVisibleVirtualViews(IList<Java.Lang.Integer>? virtualViewIds)
        {
            if (virtualViewIds is null || adapter.Elements is not { } elements) return;
            foreach (var id in elements.Elements)
                virtualViewIds.Add(Java.Lang.Integer.ValueOf(adapter.Tree!.GetHandle(id)));
        }

        // ── The canvas ───────────────────────────────────────────

        protected override void OnPopulateNodeForHost(AccessibilityNodeInfoCompat? node)
        {
            if (node is null || adapter.Elements is null || adapter.Tree is not { } tree) return;
            if (tree.TryGetCollection(tree.Root, out var info))
            {
                int mode = info.Selection switch
                {
                    KumikoSelectionKind.Single => AccessibilityNodeInfoCompat.CollectionInfoCompat.SelectionModeSingle,
                    KumikoSelectionKind.Multiple => AccessibilityNodeInfoCompat.CollectionInfoCompat.SelectionModeMultiple,
                    _ => AccessibilityNodeInfoCompat.CollectionInfoCompat.SelectionModeNone,
                };
                node.SetCollectionInfo(AccessibilityNodeInfoCompat.CollectionInfoCompat.Obtain(
                    info.RowCount, info.ColumnCount, info.IsHierarchical, mode));
                node.ClassName = "android.widget.GridView";
            }
            if (!tree.TryGetNode(tree.Root, out var root)) return;
            bool forward = (root.Actions & KumikoSemanticActions.ScrollForward) != 0;
            bool backward = (root.Actions & KumikoSemanticActions.ScrollBackward) != 0;
            node.Scrollable = forward || backward;
            if (forward) node.AddAction(AccessibilityAction.ActionScrollForward);
            if (backward) node.AddAction(AccessibilityAction.ActionScrollBackward);
        }

        public override bool PerformAccessibilityAction(View? host, int action, Bundle? args)
        {
            var scroll = action == AccessibilityNodeInfoCompat.ActionScrollForward ? KumikoSemanticActions.ScrollForward
                : action == AccessibilityNodeInfoCompat.ActionScrollBackward ? KumikoSemanticActions.ScrollBackward
                : KumikoSemanticActions.None;
            return scroll != KumikoSemanticActions.None && adapter.Elements is { } elements
                ? elements.Perform(adapter.Tree!.Root, scroll)
                : base.PerformAccessibilityAction(host, action, args);
        }

        protected override void OnPopulateEventForHost(AccessibilityEvent? e)
        {
            if (e is null || adapter.Elements is not { } elements || adapter.Tree is not { } tree) return;
            e.ClassName = "android.widget.GridView";
            if (e.EventType != EventTypes.ViewScrolled || !tree.TryGetCollection(tree.Root, out var info)) return;
            int first = int.MaxValue, last = -1;
            foreach (var id in elements.Elements)
            {
                if (id.Role != KumikoSemanticRole.Cell || !tree.TryGetNode(id, out var node)) continue;
                first = Math.Min(first, node.RowIndex);
                last = Math.Max(last, node.RowIndex);
            }
            if (last < 0) return;
            e.Scrollable = true;
            e.FromIndex = first;
            e.ToIndex = last;
            e.ItemCount = info.RowCount;
        }

        // ── The elements ─────────────────────────────────────────

        protected override void OnPopulateNodeForVirtualView(int virtualViewId, AccessibilityNodeInfoCompat? info)
        {
            if (info is null) return;
            if (adapter.Elements is not { } elements || !elements.TryDescribe(adapter.IdOf(virtualViewId), out var element))
            {
                // A row that went away between two calls. The helper throws when an element has no text or no size.
                info.ContentDescription = string.Empty;
                _bounds.Set(0, 0, 1, 1);
                SetBounds(info);
                info.VisibleToUser = false;
                return;
            }

            var node = element.Node;
            var states = node.States;
            float density = adapter._density;
            _bounds.Set((int)(node.Bounds.X * density), (int)(node.Bounds.Y * density),
                (int)MathF.Ceiling(node.Bounds.Right * density), (int)MathF.Ceiling(node.Bounds.Bottom * density));
            if (_bounds.IsEmpty) _bounds.Set(_bounds.Left, _bounds.Top, _bounds.Left + 1, _bounds.Top + 1);
            SetBounds(info);

            info.ClassName = ClassName(node);
            if (node.RoleDescription is { Length: > 0 } role) info.RoleDescription = role;
            bool isText = node.Role is KumikoSemanticRole.TextBox or KumikoSemanticRole.ComboBox or KumikoSemanticRole.SpinButton;
            info.Text = isText ? element.Value ?? string.Empty : element.Label;
            if (isText) info.HintText = element.Label;
            info.StateDescription = isText || element.Value is null ? element.State
                : element.State is null ? element.Value : $"{element.Value}, {element.State}";

            info.Enabled = (states & KumikoSemanticStates.Disabled) == 0;
            info.Selected = (states & KumikoSemanticStates.Selected) != 0;
            info.Heading = node.Role is KumikoSemanticRole.ColumnHeader or KumikoSemanticRole.RowHeader or KumikoSemanticRole.Heading;
            info.Editable = isText && (node.Actions & KumikoSemanticActions.SetValue) != 0;
            if ((states & KumikoSemanticStates.Invalid) != 0)
            {
                info.ContentInvalid = true;
                info.Error = node.Description;
            }
            if (node is { RowIndex: >= 0, ColumnIndex: >= 0 })
                info.SetCollectionItemInfo(ItemInfo(elements, node));
            AddActions(info, elements, element);
        }

        private void SetBounds(AccessibilityNodeInfoCompat info)
        {
#pragma warning disable CS0618, CA1422 // the helper reads the bounds in the parent and works out those on the screen
            info.SetBoundsInParent(_bounds);
#pragma warning restore CS0618, CA1422
        }

        private static AccessibilityNodeInfoCompat.CollectionItemInfoCompat? ItemInfo(KumikoSpokenElements elements, in KumikoSemanticNode node)
        {
            using var builder = new AccessibilityNodeInfoCompat.CollectionItemInfoCompat.Builder();
            builder.SetRowIndex(node.RowIndex);
            builder.SetRowSpan(Math.Max(1, node.RowSpan));
            builder.SetColumnIndex(node.ColumnIndex);
            builder.SetColumnSpan(Math.Max(1, node.ColumnSpan));
            builder.SetHeading(node.Role is KumikoSemanticRole.ColumnHeader or KumikoSemanticRole.RowHeader);
            builder.SetSelected((node.States & KumikoSemanticStates.Selected) != 0);
            if (node.Role == KumikoSemanticRole.Cell && elements.HeaderOf(node) is { Length: > 0 } title) builder.SetColumnTitle(title);
            return builder.Build();
        }

        private void AddActions(AccessibilityNodeInfoCompat info, KumikoSpokenElements elements, in KumikoSpokenElement element)
        {
            var node = element.Node;
            if (KumikoSpokenElements.IsActivatable(node))
            {
                // A label replaces "activate" in what TalkBack says about the double tap
                string? label = element.Hint is { Length: > 0 } && node.Description is null ? adapter.Owner.Strings.AccessibleActionEdit : null;
                info.AddAction(new AccessibilityAction(AccessibilityNodeInfoCompat.ActionClick, label));
                info.Clickable = true;
            }
            const KumikoSemanticStates Checks =
                KumikoSemanticStates.Checked | KumikoSemanticStates.Unchecked | KumikoSemanticStates.Indeterminate;
            if ((node.States & Checks) != 0)
            {
                // The state says which, so "partially checked" is heard too
                info.Checkable = true;
                info.Checked = (node.States & KumikoSemanticStates.Checked) != 0;
            }
            if ((node.Actions & KumikoSemanticActions.ScrollIntoView) != 0) info.AddAction(AccessibilityAction.ActionShowOnScreen);
            if ((node.Actions & KumikoSemanticActions.SetValue) != 0) info.AddAction(AccessibilityAction.ActionSetText);
            if ((node.Actions & KumikoSemanticActions.Increment) != 0) info.AddAction(AccessibilityAction.ActionScrollForward);
            if ((node.Actions & KumikoSemanticActions.Decrement) != 0) info.AddAction(AccessibilityAction.ActionScrollBackward);
            if ((node.Actions & KumikoSemanticActions.CancelEdit) != 0)
            {
                info.Dismissable = true;
                info.AddAction(AccessibilityAction.ActionDismiss);
            }
            if (node.Role == KumikoSemanticRole.Cell && adapter.Tree!.TryGetNode(node.Parent, out var row) &&
                (row.States & KumikoSemanticStates.Selectable) != 0)
            {
                info.AddAction((row.States & KumikoSemanticStates.Selected) != 0
                    ? AccessibilityAction.ActionClearSelection
                    : AccessibilityAction.ActionSelect);
            }

            _actions.Clear();
            elements.GetActions(node.Id, _actions);
            foreach (var action in _actions)
            {
                if (action.Action == KumikoSemanticActions.Expand) info.AddAction(AccessibilityAction.ActionExpand);
                else if (action.Action == KumikoSemanticActions.Collapse) info.AddAction(AccessibilityAction.ActionCollapse);
                else info.AddAction(new AccessibilityAction(ToActionId(action), action.Label));
            }
        }

        protected override bool OnPerformActionForVirtualView(int virtualViewId, int action, Bundle? arguments)
        {
            var id = adapter.IdOf(virtualViewId);
            if (id.IsEmpty || adapter.Elements is not { } elements) return false;
            if (TryGetAction(action, out var own, out int customId)) return elements.Perform(id, own, customId: customId);

            if (action == AccessibilityNodeInfoCompat.ActionClick) return elements.Activate(id);
            if (action == AccessibilityNodeInfoCompat.ActionSelect)
                return elements.Perform(id, KumikoSemanticActions.AddToSelection) || elements.Perform(id, KumikoSemanticActions.Select);
            if (action == AccessibilityNodeInfoCompat.ActionClearSelection)
                return elements.Perform(id, KumikoSemanticActions.RemoveFromSelection);
            if (action == AccessibilityNodeInfoCompat.ActionExpand) return elements.Perform(id, KumikoSemanticActions.Expand);
            if (action == AccessibilityNodeInfoCompat.ActionCollapse) return elements.Perform(id, KumikoSemanticActions.Collapse);
            if (action == AccessibilityNodeInfoCompat.ActionDismiss) return elements.Perform(id, KumikoSemanticActions.CancelEdit);
            if (action == AccessibilityNodeInfoCompat.ActionScrollForward) return elements.Perform(id, KumikoSemanticActions.Increment);
            if (action == AccessibilityNodeInfoCompat.ActionScrollBackward) return elements.Perform(id, KumikoSemanticActions.Decrement);
            if (action == AccessibilityNodeInfoCompat.ActionSetText)
            {
                string text = arguments?.GetCharSequence(AccessibilityNodeInfoCompat.ActionArgumentSetTextCharsequence) ?? string.Empty;
                return elements.Perform(id, KumikoSemanticActions.SetValue, text);
            }
            return action == AccessibilityAction.ActionShowOnScreen?.Id && elements.Perform(id, KumikoSemanticActions.ScrollIntoView);
        }

        protected override void OnPopulateEventForVirtualView(int virtualViewId, AccessibilityEvent? e)
        {
            if (e is null) return;
            if (adapter.Elements is not { } elements || !elements.TryDescribe(adapter.IdOf(virtualViewId), out var element))
            {
                e.ContentDescription = string.Empty;
                return;
            }
            e.ContentDescription = element.Label;
            e.ClassName = ClassName(element.Node);
            // Reading a row that is cut off at the edge brings it into view. Not from inside the event.
            if (e.EventType == EventTypes.ViewAccessibilityFocused && (element.Node.Actions & KumikoSemanticActions.ScrollIntoView) != 0)
            {
                var id = element.Node.Id;
                adapter.Owner.Dispatcher.Dispatch(() => adapter.Elements?.Perform(id, KumikoSemanticActions.ScrollIntoView));
            }
        }

        // ── Android's names ──────────────────────────────────────

        // Ids of an app's own actions must not look like a resource of the system's (0x01......)
        private const int FirstActionId = 0x7F4B0000;
        private const int FirstCustomId = FirstActionId + 0x100;

        private static int ToActionId(in KumikoSpokenAction action) => action.Action == KumikoSemanticActions.Custom
            ? FirstCustomId + action.CustomId
            : FirstActionId + System.Numerics.BitOperations.TrailingZeroCount((uint)action.Action);

        private static bool TryGetAction(int actionId, out KumikoSemanticActions action, out int customId)
        {
            customId = 0;
            action = KumikoSemanticActions.None;
            if (actionId < FirstActionId) return false;
            if (actionId >= FirstCustomId)
            {
                action = KumikoSemanticActions.Custom;
                customId = actionId - FirstCustomId;
            }
            else
            {
                action = (KumikoSemanticActions)(1u << (actionId - FirstActionId));
            }
            return true;
        }

        private static string ClassName(in KumikoSemanticNode node) => node.Role switch
        {
            KumikoSemanticRole.Button or KumikoSemanticRole.MenuItem or KumikoSemanticRole.Link => "android.widget.Button",
            KumikoSemanticRole.ColumnHeader when KumikoSpokenElements.IsActivatable(node) => "android.widget.Button",
            KumikoSemanticRole.ToggleButton => "android.widget.ToggleButton",
            KumikoSemanticRole.CheckBox => "android.widget.CheckBox",
            KumikoSemanticRole.RadioButton => "android.widget.RadioButton",
            KumikoSemanticRole.TextBox => "android.widget.EditText",
            KumikoSemanticRole.ComboBox => "android.widget.Spinner",
            KumikoSemanticRole.SpinButton => "android.widget.NumberPicker",
            KumikoSemanticRole.Splitter => "android.widget.SeekBar",
            KumikoSemanticRole.Image or KumikoSemanticRole.GraphicsSymbol => "android.widget.ImageView",
            KumikoSemanticRole.Cell when (node.States & (KumikoSemanticStates.Checked | KumikoSemanticStates.Unchecked |
                KumikoSemanticStates.Indeterminate)) != 0 => "android.widget.CheckBox",
            KumikoSemanticRole.Text or KumikoSemanticRole.Heading or KumikoSemanticRole.Cell or KumikoSemanticRole.ListItem or
                KumikoSemanticRole.ColumnHeader or KumikoSemanticRole.RowHeader => "android.widget.TextView",
            _ => "android.view.View",
        };
    }
}
#endif
