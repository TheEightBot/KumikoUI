using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using static Windows.Win32.UI.Accessibility.UIA_PATTERN_ID;
using static Windows.Win32.UI.Accessibility.UIA_PROPERTY_ID;

namespace KumikoDriver;

/// <summary>A client of UI Automation, the interface Narrator and other assistive technology read and act through.</summary>
internal static class Uia
{
    private static readonly IUIAutomation6 s_uia = (IUIAutomation6)new CUIAutomation8();

    private static readonly (UIA_PROPERTY_ID Id, string Name)[] s_patterns =
    [
        (UIA_IsInvokePatternAvailablePropertyId, "Invoke"), (UIA_IsTogglePatternAvailablePropertyId, "Toggle"),
        (UIA_IsValuePatternAvailablePropertyId, "Value"), (UIA_IsSelectionItemPatternAvailablePropertyId, "SelectionItem"),
        (UIA_IsExpandCollapsePatternAvailablePropertyId, "ExpandCollapse"), (UIA_IsScrollItemPatternAvailablePropertyId, "ScrollItem"),
        (UIA_IsGridItemPatternAvailablePropertyId, "GridItem"), (UIA_IsTableItemPatternAvailablePropertyId, "TableItem"),
        (UIA_IsGridPatternAvailablePropertyId, "Grid"), (UIA_IsTablePatternAvailablePropertyId, "Table"),
        (UIA_IsSelectionPatternAvailablePropertyId, "Selection"), (UIA_IsScrollPatternAvailablePropertyId, "Scroll"),
        (UIA_IsTransformPatternAvailablePropertyId, "Transform"), (UIA_IsVirtualizedItemPatternAvailablePropertyId, "VirtualizedItem"),
        (UIA_IsRangeValuePatternAvailablePropertyId, "RangeValue"), (UIA_IsTextPatternAvailablePropertyId, "Text"),
    ];

    private static readonly UIA_PROPERTY_ID[] s_properties =
    [
        UIA_RuntimeIdPropertyId, UIA_NamePropertyId, UIA_ControlTypePropertyId, UIA_LocalizedControlTypePropertyId, UIA_AutomationIdPropertyId,
        UIA_ClassNamePropertyId, UIA_HelpTextPropertyId, UIA_ItemStatusPropertyId, UIA_BoundingRectanglePropertyId, UIA_IsOffscreenPropertyId,
        UIA_HasKeyboardFocusPropertyId, UIA_IsKeyboardFocusablePropertyId, UIA_IsEnabledPropertyId, UIA_ValueValuePropertyId, UIA_ValueIsReadOnlyPropertyId,
        UIA_ToggleToggleStatePropertyId, UIA_SelectionItemIsSelectedPropertyId, UIA_ExpandCollapseExpandCollapseStatePropertyId,
        UIA_LevelPropertyId, UIA_PositionInSetPropertyId, UIA_SizeOfSetPropertyId, UIA_GridItemRowPropertyId, UIA_GridItemColumnPropertyId,
        UIA_GridRowCountPropertyId, UIA_GridColumnCountPropertyId, UIA_IsControlElementPropertyId, UIA_IsContentElementPropertyId,
    ];

    private static readonly Dictionary<string, IUIAutomationElement> s_seen = [];

    private static IUIAutomationCacheRequest Request()
    {
        var request = s_uia.CreateCacheRequest();
        foreach (var id in s_properties) request.AddProperty(id);
        foreach (var (id, _) in s_patterns) request.AddProperty(id);
        return request;
    }

    // ── Reading ──

    /// <summary>Every element of the app's window, in reading order, as a screen reader's control view lists them.</summary>
    /// <param name="inside">The automation id, class name or name of an element: only what is inside it.</param>
    public static JsonArray Tree(string? inside)
    {
        var request = Request();
        var root = s_uia.ElementFromHandle(AppWindow.Handle);
        s_seen.Clear();
        var result = new JsonArray();
        if (inside is not null)
        {
            var all = root.FindAllBuildCache(TreeScope.TreeScope_Subtree, s_uia.ControlViewCondition, request);
            root = null;
            for (int i = 0; i < all.Length && root is null; i++)
            {
                var e = all.GetElement(i);
                if (Text(e, UIA_AutomationIdPropertyId) == inside || Text(e, UIA_ClassNamePropertyId) == inside || Text(e, UIA_NamePropertyId) == inside) root = e;
            }
            if (root is null) return result;
        }
        var found = root.FindAllBuildCache(inside is null ? TreeScope.TreeScope_Subtree : TreeScope.TreeScope_Descendants, s_uia.ControlViewCondition, request);
        for (int i = 0; i < found.Length; i++) result.Add((JsonNode)Describe(found.GetElement(i)));
        return result;
    }

    public static JsonNode? Focused()
    {
        var element = s_uia.GetFocusedElementBuildCache(Request());
        return element is null ? null : Describe(element);
    }

    /// <summary>The element at a point of the app's client area, in DIPs, as a touch or the pointer finds it for a screen reader.</summary>
    public static JsonNode? At(double x, double y)
    {
        var origin = AppWindow.Origin;
        double scale = PInvoke.GetDpiForWindow(AppWindow.Handle) / 96.0;
        var element = s_uia.ElementFromPointBuildCache(new System.Drawing.Point((int)(origin.X + x * scale), (int)(origin.Y + y * scale)), Request());
        return element is null ? null : Describe(element);
    }

    private static string Text(IUIAutomationElement element, UIA_PROPERTY_ID id) => element.GetCachedPropertyValue(id) as string ?? "";

    private static string IdOf(IUIAutomationElement element) =>
        element.GetCachedPropertyValue(UIA_RuntimeIdPropertyId) is int[] id ? string.Join('.', id) : "";

    private static JsonObject Describe(IUIAutomationElement element)
    {
        int Number(UIA_PROPERTY_ID id) => element.GetCachedPropertyValue(id) is int n ? n : 0;
        bool Flag(UIA_PROPERTY_ID id) => element.GetCachedPropertyValue(id) is true;
        string id = IdOf(element);
        s_seen[id] = element;
        var patterns = s_patterns.Where(p => Flag(p.Id)).Select(p => p.Name).ToArray();
        var bounds = element.GetCachedPropertyValue(UIA_BoundingRectanglePropertyId) as double[] ?? [0, 0, 0, 0];
        var origin = AppWindow.Origin;
        double scale = PInvoke.GetDpiForWindow(AppWindow.Handle) / 96.0;
        var node = new JsonObject
        {
            ["id"] = id, ["name"] = Text(element, UIA_NamePropertyId),
            ["role"] = ((UIA_CONTROLTYPE_ID)Number(UIA_ControlTypePropertyId)).ToString().Replace("UIA_", "").Replace("ControlTypeId", ""),
            ["roleText"] = Text(element, UIA_LocalizedControlTypePropertyId), ["automationId"] = Text(element, UIA_AutomationIdPropertyId),
            ["class"] = Text(element, UIA_ClassNamePropertyId), ["help"] = Text(element, UIA_HelpTextPropertyId), ["status"] = Text(element, UIA_ItemStatusPropertyId),
            // DIPs of the client area, as the app counts them; what UI Automation says is pixels of the screen
            ["x"] = (bounds[0] - origin.X) / scale, ["y"] = (bounds[1] - origin.Y) / scale, ["width"] = bounds[2] / scale, ["height"] = bounds[3] / scale,
            ["screen"] = new JsonArray(bounds[0], bounds[1], bounds[2], bounds[3]),
            ["offscreen"] = Flag(UIA_IsOffscreenPropertyId), ["focused"] = Flag(UIA_HasKeyboardFocusPropertyId), ["focusable"] = Flag(UIA_IsKeyboardFocusablePropertyId),
            ["enabled"] = Flag(UIA_IsEnabledPropertyId), ["content"] = Flag(UIA_IsContentElementPropertyId),
            ["patterns"] = new JsonArray([.. patterns.Select(p => (JsonNode)p)]),
        };
        if (Number(UIA_LevelPropertyId) is > 0 and var level) node["level"] = level;
        if (Number(UIA_PositionInSetPropertyId) is > 0 and var position) node["position"] = position;
        if (Number(UIA_SizeOfSetPropertyId) is > 0 and var size) node["setSize"] = size;
        if (patterns.Contains("Value")) { node["value"] = Text(element, UIA_ValueValuePropertyId); node["readOnly"] = Flag(UIA_ValueIsReadOnlyPropertyId); }
        if (patterns.Contains("Toggle")) node["checked"] = Number(UIA_ToggleToggleStatePropertyId) == 1;
        if (patterns.Contains("SelectionItem")) node["selected"] = Flag(UIA_SelectionItemIsSelectedPropertyId);
        if (patterns.Contains("ExpandCollapse")) node["expanded"] = ((ExpandCollapseState)Number(UIA_ExpandCollapseExpandCollapseStatePropertyId)).ToString().Replace("ExpandCollapseState_", "");
        if (patterns.Contains("GridItem")) { node["row"] = Number(UIA_GridItemRowPropertyId); node["column"] = Number(UIA_GridItemColumnPropertyId); }
        if (patterns.Contains("Grid")) { node["rows"] = Number(UIA_GridRowCountPropertyId); node["columns"] = Number(UIA_GridColumnCountPropertyId); }
        return node;
    }

    // ── Acting ──

    private static T Pattern<T>(IUIAutomationElement element, UIA_PATTERN_ID id) where T : class =>
        element.GetCurrentPattern(id) as T ?? throw new DriverException($"the element does not have the pattern {id.ToString().Replace("UIA_", "").Replace("PatternId", "")}");

    /// <summary>What assistive technology does with an element that the last tree, focus or point listed.</summary>
    public static unsafe JsonNode? Act(string id, string action, string? text, JsonObject request)
    {
        if (!s_seen.TryGetValue(id, out var element)) throw new DriverException($"no element {id} in what was read last");
        try
        {
            switch (action)
            {
                case "invoke": Pattern<IUIAutomationInvokePattern>(element, UIA_InvokePatternId).Invoke(); break;
                case "toggle": Pattern<IUIAutomationTogglePattern>(element, UIA_TogglePatternId).Toggle(); break;
                case "select": Pattern<IUIAutomationSelectionItemPattern>(element, UIA_SelectionItemPatternId).Select(); break;
                case "add-to-selection": Pattern<IUIAutomationSelectionItemPattern>(element, UIA_SelectionItemPatternId).AddToSelection(); break;
                case "expand": Pattern<IUIAutomationExpandCollapsePattern>(element, UIA_ExpandCollapsePatternId).Expand(); break;
                case "collapse": Pattern<IUIAutomationExpandCollapsePattern>(element, UIA_ExpandCollapsePatternId).Collapse(); break;
                case "scroll-into-view": Pattern<IUIAutomationScrollItemPattern>(element, UIA_ScrollItemPatternId).ScrollIntoView(); break;
                case "realize": Pattern<IUIAutomationVirtualizedItemPattern>(element, UIA_VirtualizedItemPatternId).Realize(); break;
                case "page-down" or "page-up":
                    Pattern<IUIAutomationScrollPattern>(element, UIA_ScrollPatternId).Scroll(ScrollAmount.ScrollAmount_NoAmount,
                        action == "page-down" ? ScrollAmount.ScrollAmount_LargeIncrement : ScrollAmount.ScrollAmount_LargeDecrement);
                    break;
                case "set-value":
                    var value = (BSTR)Marshal.StringToBSTR(text ?? "");
                    try { Pattern<IUIAutomationValuePattern>(element, UIA_ValuePatternId).SetValue(value); }
                    finally { Marshal.FreeBSTR((nint)value.Value); }
                    break;
                case "focus": element.SetFocus(); break;
                case "menu": ((IUIAutomationElement3)element).ShowContextMenu(); break;
                case "item": // a cell by its position, also one that is not on screen
                    var cell = Pattern<IUIAutomationGridPattern>(element, UIA_GridPatternId).GetItem((int)request["row"]!, (int)request["column"]!);
                    return Describe(cell.BuildUpdatedCache(Request()));
                case "headers":
                    var headers = Pattern<IUIAutomationTableItemPattern>(element, UIA_TableItemPatternId).GetCurrentColumnHeaderItems();
                    return new JsonArray([.. Enumerable.Range(0, headers.Length).Select(i => (JsonNode)Describe(headers.GetElement(i).BuildUpdatedCache(Request())))]);
                case "again": return Describe(element.BuildUpdatedCache(Request())); // the same element, as it is now
                default: throw new DriverException($"no action '{action}'");
            }
            return true;
        }
        catch (COMException ex) { throw new DriverException($"UI Automation refused {action}: 0x{ex.HResult:X8} {ex.Message}"); }
        catch (InvalidOperationException ex) { throw new DriverException($"UI Automation refused {action}: {ex.Message}"); }
    }

    // ── Events ──

    private static readonly List<JsonObject> s_events = [];
    private static Listener? s_listener;

    /// <summary>
    /// Follows the app's events. "announcements" are the notifications alone; "all" is what a screen reader follows, and the app sees
    /// the difference: for such a client the grid raises focus events in place of announcing the current cell. "off" ends it.
    /// </summary>
    public static unsafe void Listen(string what)
    {
        if (s_listener is not null)
        {
            s_uia.RemoveAllEventHandlers();
            s_listener = null;
        }
        if (what == "off") return;
        s_listener = new Listener(AppWindow.Owner(AppWindow.Handle));
        var request = Request();
        var root = s_uia.ElementFromHandle(AppWindow.Handle);
        s_uia.AddNotificationEventHandler(root, TreeScope.TreeScope_Subtree, request, s_listener);
        if (what == "announcements") return;
        s_uia.AddFocusChangedEventHandler(request, s_listener);
        foreach (var id in new[] { UIA_EVENT_ID.UIA_LiveRegionChangedEventId, UIA_EVENT_ID.UIA_SelectionItem_ElementSelectedEventId, UIA_EVENT_ID.UIA_LayoutInvalidatedEventId })
            s_uia.AddAutomationEventHandler(id, root, TreeScope.TreeScope_Subtree, request, s_listener);
        UIA_PROPERTY_ID[] properties = [UIA_NamePropertyId, UIA_ValueValuePropertyId, UIA_ItemStatusPropertyId, UIA_ToggleToggleStatePropertyId, UIA_ExpandCollapseExpandCollapseStatePropertyId];
        fixed (UIA_PROPERTY_ID* p = properties)
            s_uia.AddPropertyChangedEventHandlerNativeArray(root, TreeScope.TreeScope_Subtree, request, s_listener, p, properties.Length);
    }

    public static JsonArray Events(bool clear)
    {
        lock (s_events)
        {
            var copy = new JsonArray([.. s_events.Select(e => e.DeepClone())]);
            if (clear) s_events.Clear();
            return copy;
        }
    }

    /// <summary>Called on threads of UI Automation.</summary>
    [ComVisible(true)]
    private sealed class Listener(int pid) : IUIAutomationFocusChangedEventHandler, IUIAutomationNotificationEventHandler, IUIAutomationEventHandler,
        IUIAutomationPropertyChangedEventHandler
    {
        private static void Add(string type, IUIAutomationElement? sender, string? text = null, string? more = null)
        {
            var entry = new JsonObject { ["type"] = type, ["at"] = Environment.TickCount64, ["text"] = text, ["detail"] = more };
            try
            {
                if (sender is not null)
                {
                    entry["name"] = Text(sender, UIA_NamePropertyId);
                    entry["class"] = Text(sender, UIA_ClassNamePropertyId);
                    entry["id"] = IdOf(sender);
                }
            }
            catch (COMException) { } // the element is gone
            lock (s_events) s_events.Add(entry);
        }

        public void HandleFocusChangedEvent(IUIAutomationElement sender)
        {
            try { if (sender.CurrentProcessId != pid) return; } // focus events come from every app
            catch (COMException) { return; }
            Add("focus", sender);
        }

        public void HandleNotificationEvent(IUIAutomationElement sender, NotificationKind kind, NotificationProcessing processing, BSTR text, BSTR activity) =>
            Add("notification", sender, text.ToString(), $"{activity.ToString()}, {processing}");

        public void HandleAutomationEvent(IUIAutomationElement sender, UIA_EVENT_ID id) => Add(id.ToString().Replace("UIA_", "").Replace("EventId", ""), sender);

        public void HandlePropertyChangedEvent(IUIAutomationElement sender, UIA_PROPERTY_ID id, object value) =>
            Add("property", sender, Convert.ToString(value, CultureInfo.InvariantCulture), id.ToString().Replace("UIA_", "").Replace("PropertyId", ""));
    }
}
