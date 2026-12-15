#if KUMIKO_DEVICE_TESTS
#pragma warning disable KUMIKOEXP001, KUMIKOEXP002
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp;
using KumikoUI.Uno;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SkiaSharp;
using Point = Windows.Foundation.Point;

namespace SampleApp.Uno.DeviceTests;

/// <summary>
/// The app's end of the device tests (eng/device-tests): answers commands of the driver in JSON. A command builds a scene, reads
/// the grid's state, says where something is, or returns the events since the last one. It never acts on the grid in place of the
/// user: the driver sends real input to the place it was told. Compiled only with <c>-p:KumikoDeviceTests=true</c>.
/// </summary>
internal static partial class DeviceTestHost
{
    private static Window? s_window;
    private static Frame? s_frame;
    private static readonly List<JsonObject> s_events = [];
    private static int s_eventBase;
    private static KumikoDataGrid? s_watched;
    private static Task<byte[]>? s_image, s_screenshot;

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_engine")]
    private static extern ref KumikoGridEngine EngineOf(KumikoDataGrid grid);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_hitTester")]
    private static extern ref KumikoHitTester HitTesterOf(KumikoInputController input);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_inputProxy")]
    private static extern ref TextBox InputBoxOf(KumikoDataGrid grid);

    public static void Start(Window window, Frame frame)
    {
        s_window = window;
        s_frame = frame;
        StartTransport(window);
    }

    /// <summary>Starts listening for commands; each head has its own way in.</summary>
    static partial void StartTransport(Window window);

    /// <summary>Commands of one head only, such as input injected into the desktop window.</summary>
    static partial void ExecuteNative(string command, JsonObject args, ref JsonNode? result);

    /// <summary>Runs one command on the UI thread. An exception becomes an <c>error</c> in the answer.</summary>
    public static string Execute(string json)
    {
        try
        {
            var args = JsonNode.Parse(json)!.AsObject();
            return new JsonObject { ["ok"] = Run(Text(args, "cmd"), args) }.ToJsonString();
        }
        catch (Exception ex)
        {
            return new JsonObject { ["error"] = ex.ToString() }.ToJsonString();
        }
    }

    private static string Text(JsonObject args, string name, string fallback = "") => args[name]?.GetValue<string>() ?? fallback;

    private static double Number(JsonObject args, string name, double fallback = 0) => args[name]?.GetValue<double>() ?? fallback;

    private static JsonNode? Run(string command, JsonObject args)
    {
        switch (command)
        {
            case "ping": return s_frame is not null; // the browser can call before the window is there
            case "scene": return ShowScene(args);
            case "plain": return ShowPlainPage(Text(args, "name"));
            case "page": return ShowPage(Text(args, "tag"));
            case "set":
                foreach (var (name, value) in args["options"]!.AsObject()) DeviceTestScenes.Set(Grid, name, value!.GetValue<string>());
                return true;
            case "state": return State();
            case "nodes": return Nodes();
            case "cell": return CellBounds((int)Number(args, "row"), Text(args, "column"));
            case "region": return FindRegion(Text(args, "region"), (int)Number(args, "row", -2), Text(args, "column"), Text(args, "device", "Mouse"));
            case "hit": return HitAt(Number(args, "x"), Number(args, "y"));
            case "values": return Values(Text(args, "column"), (int)Number(args, "from"), (int)Number(args, "count", 10));
            case "drawn": return Drawn();
            case "events":
                var events = new JsonArray([.. s_events.Select(e => e.DeepClone())]);
                if (args["keep"] is null) { s_eventBase += s_events.Count; s_events.Clear(); }
                return events;
            case "element": return Element(Text(args, "name"));
            case "peer": return Peer();
            case "change":
                var item = (DeviceTestRow)Grid.DataSource.GetItem((int)Number(args, "row"));
                item.Salary = (decimal)Number(args, "salary");
                return true;
            case "scroll": return Grid.ScrollToRow((int)Number(args, "row"), KumikoScrollPosition.Start);
            case "focus": return (FindElement(s_frame!, Text(args, "name")) as Control)?.Focus(FocusState.Programmatic) ?? false;
            case "focusGrid": return (Microsoft.UI.Xaml.Input.FocusManager.FindFirstFocusableElement(Grid) as Control ?? Grid).Focus(FocusState.Programmatic);
            case "export":
                var stream = new MemoryStream();
                s_image = ExportAsync(Grid, stream);
                return true;
            case "exported": return Exported();
            case "screenshot":
                s_screenshot = ScreenshotAsync();
                return true;
            case "screenshotDone": return s_screenshot is { IsCompleted: true } done ? Convert.ToBase64String(done.GetAwaiter().GetResult()) : null;
            case "fonts": return new JsonObject { ["japanese"] = HasOwnGlyph("NotoSansJP", "\u54c1"), ["icon"] = HasOwnGlyph("MaterialIcons", "\ue5ca") };
            case "theme":
                ((FrameworkElement)s_window!.Content!).RequestedTheme = Enum.Parse<ElementTheme>(Text(args, "theme"));
                return true;
            default:
                JsonNode? result = null;
                ExecuteNative(command, args, ref result);
                return result ?? throw new ArgumentException($"No command '{command}' on this head");
        }
    }

    // ── Scenes ──

    private static KumikoDataGrid Grid => FindGrid(s_frame!) ?? throw new InvalidOperationException("No grid is shown");

    private static JsonNode ShowScene(JsonObject args)
    {
        var options = new Dictionary<string, string>();
        if (args["options"] is JsonObject given)
            foreach (var (name, value) in given) options[name] = value!.GetValue<string>();
        var view = DeviceTestScenes.Create(Text(args, "source", "items"), (int)Number(args, "rows", 100),
            Text(args, "columns", "id,name,dept,salary,hired,active,quantity").Split(','), options);

        var before = new Button { Content = "Before", Name = "Before", HorizontalAlignment = HorizontalAlignment.Left };
        var after = new Button { Content = "After", Name = "After", HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetAutomationId(before, "Before");
        AutomationProperties.SetAutomationId(after, "After");
        // The safe area of the mobile heads, as the sample's shell keeps it
        var page = new Grid { Padding = SafeArea() };
        if (Application.Current.Resources.TryGetValue("ApplicationPageBackgroundThemeBrush", out object? brush)) page.Background = (Brush)brush;
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Microsoft.UI.Xaml.Controls.Grid.SetRow(view, 1);
        Microsoft.UI.Xaml.Controls.Grid.SetRow(after, 2);
        page.Children.Add(before);
        page.Children.Add(view);
        page.Children.Add(after);

        page.KeyDown += (_, e) => Log("PageKeyDown", ("key", e.Key.ToString())); // what the grid leaves to the app
        s_events.Clear();
        s_frame!.Content = new Page { Content = page };
        Watch(view);
        return true;
    }

    /// <summary>A page without a grid: what Uno itself does there tells its defects from the grid's.</summary>
    private static JsonNode ShowPlainPage(string name)
    {
        var box = new TextBox { Name = name, Text = "plain", Width = 200 };
        AutomationProperties.SetName(box, name);
        // What the platform hands a plain text box, without the grid: its keys, its text, and the Shift key as Uno and the OS see it
        box.KeyDown += (_, e) => Log("PlainKeyDown", ("key", e.Key.ToString()), ("shift", Shift()));
        box.TextChanged += (_, _) => Log("PlainText", ("text", box.Text), ("shift", Shift()));
        var panel = new StackPanel { Padding = SafeArea() };
        panel.Children.Add(box);
        panel.Children.Add(new Button { Content = "Button of " + name });
        s_frame!.Content = new Page { Content = panel };
        return true;
    }

    private static string Shift()
    {
        string uno;
        try { uno = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift).ToString(); }
        catch (NotImplementedException) { uno = "not implemented"; }
        string? native = null;
        NativeShift(ref native);
        return native is null ? $"uno {uno}" : $"uno {uno}, os {native}";
    }

    static partial void NativeShift(ref string? pressed);

    private static Thickness SafeArea()
    {
        if (!OperatingSystem.IsAndroid() && !OperatingSystem.IsIOS()) return new Thickness(0);
        var visible = Windows.UI.ViewManagement.ApplicationView.GetForCurrentView().VisibleBounds;
        var size = s_window!.Bounds;
        return new Thickness(Math.Max(0, visible.Left), Math.Max(0, visible.Top), Math.Max(0, size.Width - visible.Right), Math.Max(0, size.Height - visible.Bottom));
    }

    private static JsonNode ShowPage(string tag)
    {
        if (s_frame!.Content is not MainShell shell)
        {
            s_frame.Content = shell = new MainShell();
        }
        if (FindDescendant<NavigationView>(shell) is not { } navigation) return false; // not laid out yet: the driver asks again
        var item = navigation.MenuItems.OfType<NavigationViewItem>().First(i => (string)i.Tag == tag);
        navigation.SelectedItem = item;
        if (FindGrid(shell) is not { } grid) return false;
        Watch(grid);
        return true;
    }

    // ── Events ──

    private static void Log(string name, params (string Key, JsonNode? Value)[] values)
    {
        var entry = new JsonObject { ["event"] = name };
        foreach (var (key, value) in values) entry[key] = value;
        s_events.Add(entry);
    }

    private static string? Say(object? value) => value switch
    {
        null => null,
        DeviceTestRow row => row.Name,
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };

    private static void Watch(FrameworkElement view)
    {
        if (view is KumikoTreeGrid tree)
        {
            tree.NodeExpanded += (_, e) => Log("NodeExpanded", ("level", e.Level));
            tree.NodeCollapsed += (_, e) => Log("NodeCollapsed", ("level", e.Level));
            view = (FrameworkElement)tree.Content; // the data grid it is made of
        }
        var grid = (KumikoDataGrid)view;
        if (ReferenceEquals(s_watched, grid)) return;
        s_watched = grid;
        grid.CellValueChanged += (_, e) => Log("CellValueChanged", ("row", e.RowIndex), ("column", e.Column.Header), ("old", Say(e.OldValue)), ("new", Say(e.NewValue)));
        grid.CellBeginEdit += (_, e) => Log("CellBeginEdit", ("row", e.RowIndex), ("column", e.Column.Header));
        grid.CellEndEdit += (_, e) => Log("CellEndEdit", ("row", e.RowIndex), ("column", e.Column.Header), ("committed", e.Committed));
        grid.CellTapped += (_, _) => Log("CellTapped");
        grid.SortChanged += (_, e) => Log("SortChanged", ("column", e.Column.Header));
        grid.FilterChanged += (_, e) => Log("FilterChanged", ("column", e.Column?.Header));
        grid.ColumnReordered += (_, e) => Log("ColumnReordered", ("column", e.Column.Header), ("from", e.OldIndex), ("to", e.NewIndex));
        grid.ColumnResized += (_, e) => Log("ColumnResized", ("column", e.Column.Header), ("width", e.Column.Width));
        grid.ColumnFreezeChanged += (_, e) => Log("ColumnFreezeChanged", ("column", e.Column.Header), ("mode", e.NewMode.ToString()));
        grid.RowReordered += (_, e) => Log("RowReordered", ("from", e.OldIndex), ("to", e.NewIndex));
        grid.RowResized += (_, e) => Log("RowResized", ("row", e.RowIndex), ("old", e.OldHeight), ("new", e.NewHeight));
        grid.RightTapped += (_, _) => Log("RightTapped");
        grid.ContextMenuRequested += (_, _) => Log("ContextMenuRequested");
        grid.GroupDropping += (_, e) => Log("GroupDropping", ("column", e.Column.Header));
        grid.GroupExpandedChanged += (_, _) => Log("GroupExpandedChanged");
        grid.NewItemCommitted += (_, e) => Log("NewItemCommitted", ("item", Say(e.DataItem)));
        grid.RowEditEnded += (_, e) => Log("RowEditEnded", ("committed", e.Committed), ("changes", e.Changes.Count));
        grid.CellsPasted += (_, e) => Log("CellsPasted", ("changes", e.Changes.Count));
        grid.CellsCleared += (_, e) => Log("CellsCleared", ("changes", e.Changes.Count), ("cut", e.IsCut));
        grid.HyperlinkTapped += (_, e) => Log("HyperlinkTapped", ("uri", e.Uri?.ToString()));
        grid.PageChanged += (_, e) => Log("PageChanged", ("page", e.PageIndex));
        grid.RowDetailsExpandedChanged += (_, e) => Log("RowDetailsExpandedChanged", ("expanded", e.IsExpanded));
        grid.CellPointerEntered += (_, e) => Log("CellPointerEntered", ("row", e.RowIndex), ("column", e.Column?.Header));
        grid.CellPointerExited += (_, e) => Log("CellPointerExited", ("row", e.RowIndex), ("column", e.Column?.Header));
        grid.TooltipOpening += (_, e) => Log("TooltipOpening", ("row", e.RowIndex), ("text", e.Text));
        grid.ContextMenuRequested += (_, e) => Log("ContextMenuRequested", ("row", e.RowIndex), ("trigger", e.Trigger.ToString()));
        grid.ZoomChanged += (_, _) => Log("ZoomChanged", ("zoom", grid.ZoomFactor));
        grid.InputController.FilterPopupShown += (_, e) => Log("FilterPopupShown", ("column", e.Column.Header));
        grid.DataSource.Remote.StateChanged += (_, _) => Log("RemoteState", ("state", grid.DataSource.Remote.State.ToString()));
        // Opening a link is asserted, not done: a browser in front would end the run
        grid.UriLauncher = new RecordingLauncher();
    }

    private sealed class RecordingLauncher : IKumikoUriLauncher
    {
        public Task<bool> LaunchAsync(Uri uri)
        {
            Log("Launch", ("uri", uri.ToString()));
            return Task.FromResult(true);
        }
    }

    // ── State ──

    private static Point Origin(FrameworkElement element) => element.TransformToVisual(null).TransformPoint(default);

    private static JsonNode State()
    {
        var grid = Grid;
        var engine = EngineOf(grid);
        var source = grid.DataSource;
        var input = grid.InputController;
        var origin = Origin(grid);
        var text = engine.ActiveTextInput;
        var edit = grid.EditSession;
        var current = grid.Selection.CurrentCell;
        var focused = FocusManager.GetFocusedElement(grid.XamlRoot!) as FrameworkElement;
        var ranges = new JsonArray([.. grid.CellSelection.Ranges.Select(r =>
            (JsonNode)new JsonArray(r.TopRow, r.BottomRow, r.FirstDisplayColumn, r.LastDisplayColumn))]);
        return new JsonObject
        {
            ["rendered"] = engine.Scroll.ViewportHeight > 0,
            ["x"] = origin.X, ["y"] = origin.Y, ["width"] = grid.ActualWidth, ["height"] = grid.ActualHeight,
            ["scale"] = grid.XamlRoot!.RasterizationScale,
            ["rows"] = source.RowCount, ["items"] = source.ItemCount, ["columns"] = Headers(grid),
            ["offsetX"] = engine.Scroll.OffsetX, ["offsetY"] = engine.Scroll.OffsetY,
            ["maxOffsetY"] = engine.Scroll.MaxOffsetY, ["maxOffsetX"] = engine.Scroll.MaxOffsetX,
            ["contentHeight"] = engine.Scroll.ContentHeight,
            ["zoom"] = grid.ZoomFactor, ["textScale"] = grid.EffectiveTextScale,
            ["rowHeight"] = engine.Style.RowHeight, ["headerHeight"] = engine.Style.HeaderHeight, ["fontSize"] = engine.Style.CellFont.Size,
            ["background"] = Hex(engine.Style.BackgroundColor), ["foreground"] = Hex(engine.Style.CellTextColor),
            ["current"] = current.IsValid ? new JsonArray(current.Row, current.Column) : null,
            ["currentItem"] = Say(grid.Selection.CurrentItem),
            ["selected"] = new JsonArray([.. grid.Selection.SelectedItems.Take(50).Select(i => (JsonNode?)Say(i))]),
            ["selectedRows"] = new JsonArray([.. grid.Selection.SelectedRows.Order().Take(50).Select(i => (JsonNode)i)]),
            ["cells"] = grid.CellSelection.CellCount, ["ranges"] = ranges,
            ["editing"] = edit.IsEditing, ["editColumn"] = edit.EditColumn?.Header, ["editRow"] = edit.IsEditing ? edit.EditCell.Row : -1,
            ["editor"] = edit.ActiveEditor?.GetType().Name,
            ["editorBounds"] = edit.ActiveEditor is { } editor ? Rect(grid, editor.Bounds, zoomed: true) : null,
            ["rowEditing"] = edit.IsRowEditing,
            ["text"] = text?.Text, ["caret"] = text?.CursorPosition,
            ["selection"] = text is null ? null : new JsonArray(text.Selection.Start, text.Selection.End),
            ["composition"] = text?.Composition is { } c ? new JsonArray(c.Start, c.End) : null,
            ["inputBox"] = new JsonArray(InputBoxOf(grid).Text, InputBoxOf(grid).SelectionStart, InputBoxOf(grid).SelectionLength),
            ["popup"] = input.ActivePopup?.GetType().Name,
            ["searchPanel"] = input.IsSearchPanelOpen,
            ["sort"] = new JsonArray([.. source.ActiveSortColumns.Select(s => (JsonNode)$"{s.Header} {s.SortDirection}")]),
            ["filters"] = new JsonArray([.. source.ActiveFilters.Select(f => (JsonNode)f.Column.Header)]),
            ["groups"] = new JsonArray([.. source.GroupDescriptions.Select(g => (JsonNode)g.PropertyName)]),
            ["page"] = source.Paging.PageIndex, ["pages"] = source.Paging.PageCount,
            ["focusArea"] = input.FocusArea.ToString(), ["focusedHeader"] = input.FocusedHeader?.Header,
            ["hover"] = grid.HoveredHit.Region.ToString(), ["cursor"] = engine.Cursor.ToString(),
            ["canUndo"] = grid.CanUndo, ["canRedo"] = grid.CanRedo,
            ["pinnedTop"] = source.PinnedTopRowCount, ["pinnedBottom"] = source.PinnedBottomRowCount,
            ["focused"] = focused?.Name is { Length: > 0 } name ? name : focused?.GetType().Name,
            ["gridHasFocus"] = focused is not null && IsInside(focused, grid),
            ["theme"] = grid.ActualTheme.ToString(), ["highContrast"] = IsHighContrast(),
            ["busy"] = engine.NeedsFrames || source.IsViewUpdatePending,
            ["renderMode"] = grid.ActiveRenderMode.ToString(),
        };
    }

    private static bool IsHighContrast()
    {
        try { return new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast; }
        catch (Exception) { return false; }
    }

    private static string Hex(KumikoColor c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static JsonArray Headers(KumikoDataGrid grid) =>
        new([.. grid.DataSource.DisplayColumns.Select(c => (JsonNode)new JsonObject { ["header"] = c.Header, ["width"] = c.Width, ["freeze"] = c.FreezeMode.ToString() })]);

    /// <summary>A rectangle of the grid in window coordinates, with its center, which is where input goes. With <paramref name="zoomed"/> it is in the grid's own units.</summary>
    private static JsonObject Rect(KumikoDataGrid grid, KumikoRect r, bool zoomed)
    {
        var origin = Origin(grid);
        double f = zoomed ? grid.ZoomFactor : 1;
        return new JsonObject
        {
            ["x"] = origin.X + r.X * f, ["y"] = origin.Y + r.Y * f, ["width"] = r.Width * f, ["height"] = r.Height * f,
            ["cx"] = origin.X + (r.X + r.Width / 2) * f, ["cy"] = origin.Y + (r.Y + r.Height / 2) * f,
        };
    }

    private static JsonNode Values(string header, int from, int count)
    {
        var source = Grid.DataSource;
        var column = source.Columns.First(c => c.Header == header);
        var values = new JsonArray();
        for (int row = from; row < Math.Min(source.RowCount, from + count); row++)
            values.Add((JsonNode?)(source.IsNonDataRow(row) ? null : source.GetCellDisplayText(row, column)));
        return values;
    }

    // ── Where things are ──

    /// <summary>
    /// The grid's elements as its own accessibility tree lists them: name, role, value, states and bounds. Read from the engine, so
    /// it is there on heads whose platform tree has no cells, and reading it does not count as an assistive technology.
    /// </summary>
    private static JsonNode Nodes()
    {
        var grid = Grid;
        var source = new KumikoGridElementSource(EngineOf(grid));
        var nodes = new JsonArray();
        void Add(KumikoSemanticId id, int depth)
        {
            if (!source.TryGetNode(id, out var node)) return;
            var entry = Rect(grid, node.Bounds, zoomed: false); // the bounds of an element have the zoom in them
            entry["role"] = node.Role.ToString();
            entry["name"] = node.Name;
            entry["value"] = node.Value;
            entry["states"] = node.States.ToString();
            entry["actions"] = node.Actions.ToString();
            entry["row"] = node.RowIndex;
            entry["column"] = node.ColumnIndex;
            entry["level"] = node.Level;
            entry["depth"] = depth;
            nodes.Add((JsonNode)entry);
            var children = new List<KumikoSemanticId>();
            source.GetChildren(id, children);
            foreach (var child in children) Add(child, depth + 1);
        }
        Add(source.Root, 0);
        return nodes;
    }

    private static JsonNode? CellBounds(int row, string header)
    {
        var grid = Grid;
        var source = new KumikoGridElementSource(EngineOf(grid));
        var column = grid.DataSource.Columns.First(c => c.Header == header);
        int bodyStart = 1 + grid.DataSource.TopSummaryCount; // the header row is 0
        var id = source.GetItem(source.Root, bodyStart + row, grid.DataSource.GetDisplayIndex(column));
        if (!source.TryGetNode(id, out var node)) return null;
        if (node.Bounds.Width <= 0 || node.Bounds.Height <= 0) return null;
        return Rect(grid, node.Bounds, zoomed: false);
    }

    private static KumikoHitTestResult HitTest(KumikoDataGrid grid, float x, float y, KumikoPointerDeviceType device)
    {
        var engine = EngineOf(grid);
        return HitTesterOf(grid.InputController).HitTest(x, y, engine.Scroll, engine.Style, engine.Source.Columns, engine.Source.RowCount, engine.Source, device);
    }

    private static JsonNode HitAt(double x, double y)
    {
        var grid = Grid;
        var origin = Origin(grid);
        var hit = HitTest(grid, (float)((x - origin.X) / grid.ZoomFactor), (float)((y - origin.Y) / grid.ZoomFactor), KumikoPointerDeviceType.Mouse);
        return new JsonObject { ["region"] = hit.Region.ToString(), ["row"] = hit.RowIndex, ["column"] = hit.Column?.Header };
    }

    /// <summary>
    /// The place of a part that has no element of its own (a resize grip, the pager, a filter cell): the first spot where the grid's
    /// own hit test names it, as the rectangle around the points that belong to it.
    /// </summary>
    private static JsonNode? FindRegion(string region, int row, string header, string device)
    {
        var grid = Grid;
        var engine = EngineOf(grid);
        var wanted = Enum.Parse<HitRegion>(region);
        var kind = Enum.Parse<KumikoPointerDeviceType>(device);
        float left = float.MaxValue, top = float.MaxValue, right = -1, bottom = -1;
        const float step = 2;
        for (float y = 1; y < engine.Scroll.ViewportHeight; y += step)
        {
            bool inRow = false;
            for (float x = 1; x < engine.Scroll.ViewportWidth; x += step)
            {
                var hit = HitTest(grid, x, y, kind);
                if (hit.Region != wanted || (row != -2 && hit.RowIndex != row) ||
                    (header.Length > 0 && hit.Column?.Header != header && hit.Band?.Header != header)) continue;
                inRow = true;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
            if (!inRow && bottom >= 0) break; // only the first one, from the top
        }
        return bottom < 0 ? null : Rect(grid, new KumikoRect(left, top, right - left + 1, bottom - top + 1), zoomed: true);
    }

    /// <summary>Draws the grid once more, into memory, and tells what was drawn.</summary>
    private static JsonNode Drawn()
    {
        var grid = Grid;
        var engine = EngineOf(grid);
        int width = Math.Max(1, (int)grid.ActualWidth), height = Math.Max(1, (int)grid.ActualHeight);
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        using var skia = new SkiaDrawingContext(canvas);
        var strings = grid.DataSource.Strings;
        var recorder = new RecordingDrawingContext(skia, new HashSet<string>
        {
            strings.FilterRowPlaceholder, strings.FilterSearchPlaceholder, strings.ComboBoxSearching, strings.LoadMoreLoading,
            strings.ColumnMenuFilter, strings.ColumnMenuColumns, strings.SearchCountPending,
        });
        engine.Render(recorder, (float)grid.ActualWidth, (float)grid.ActualHeight);
        var texts = new JsonArray();
        foreach (var t in recorder.Texts)
        {
            var entry = Rect(grid, t.Rect, zoomed: false);
            entry["text"] = t.Text;
            entry["cutOff"] = t.CutOff;
            entry["textWidth"] = t.Width;
            entry["color"] = t.Color;
            texts.Add((JsonNode)entry);
        }
        var fills = new JsonObject();
        foreach (var (color, count) in recorder.Fills) fills[color] = count;
        return new JsonObject { ["texts"] = texts, ["fills"] = fills, ["polylines"] = recorder.Polylines, ["images"] = recorder.Images };
    }

    /// <summary>Whether the family draws the text, and otherwise than the font that stands in for an unknown family.</summary>
    private static bool HasOwnGlyph(string family, string text)
    {
        static byte[] Draw(string family, string text)
        {
            using var bitmap = new SKBitmap(60, 60);
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.White);
            using var context = new SkiaDrawingContext(canvas);
            context.DrawText(text, 10, 50, new KumikoPaint { Color = KumikoColor.Black, Font = new KumikoFont(family, 40) });
            canvas.Flush();
            return bitmap.Bytes;
        }
        byte[] own = Draw(family, text);
        return own.Any(b => b < 128) && !own.AsSpan().SequenceEqual(Draw("No Such Font", text));
    }

    // ── The page's own elements ──

    private static JsonNode? Element(string name)
    {
        if (FindElement(s_frame!, name) is not { } element) return null;
        var origin = Origin(element);
        return new JsonObject
        {
            ["x"] = origin.X, ["y"] = origin.Y, ["width"] = element.ActualWidth, ["height"] = element.ActualHeight,
            ["cx"] = origin.X + element.ActualWidth / 2, ["cy"] = origin.Y + element.ActualHeight / 2,
            ["text"] = (element as ContentControl)?.Content as string ?? (element as TextBlock)?.Text,
        };
    }

    private static JsonNode Peer()
    {
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(Grid);
        return new JsonObject
        {
            ["name"] = peer.GetName(), ["type"] = peer.GetAutomationControlType().ToString(), ["help"] = peer.GetHelpText(),
            ["children"] = peer.GetChildren()?.Count ?? 0,
        };
    }

    /// <summary>An element by its name, or a button, box or text by what it shows.</summary>
    private static FrameworkElement? FindElement(DependencyObject root, string name)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement { Visibility: Visibility.Visible } element &&
                (element.Name == name || (element as ContentControl)?.Content as string == name || (element as TextBlock)?.Text == name))
                return element;
            if (FindElement(child, name) is { } found) return found;
        }
        return null;
    }

    private static bool IsInside(DependencyObject element, DependencyObject ancestor)
    {
        for (DependencyObject? e = element; e is not null; e = VisualTreeHelper.GetParent(e))
            if (ReferenceEquals(e, ancestor)) return true;
        return false;
    }

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found) return found;
            if (FindDescendant<T>(child) is { } inner) return inner;
        }
        return null;
    }

    /// <summary>The grid that is shown: a page may hold a second, collapsed one.</summary>
    private static KumikoDataGrid? FindGrid(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is UIElement { Visibility: Visibility.Collapsed }) continue;
            if (child is KumikoDataGrid grid) return grid;
            if (FindGrid(child) is { } inner) return inner;
        }
        return null;
    }

    // ── Image export ──

    private static async Task<byte[]> ExportAsync(KumikoDataGrid grid, MemoryStream stream)
    {
        await grid.ExportToImageAsync(stream);
        return stream.ToArray();
    }

    /// <summary>The window's content as Uno draws it.</summary>
    private static async Task<byte[]> ScreenshotAsync()
    {
        var target = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
        await target.RenderAsync((UIElement)s_window!.Content!);
        byte[] pixels = System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.ToArray(await target.GetPixelsAsync());
        using var bitmap = new SKBitmap(new SKImageInfo(target.PixelWidth, target.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul));
        System.Runtime.InteropServices.Marshal.Copy(pixels, 0, bitmap.GetPixels(), Math.Min(pixels.Length, bitmap.ByteCount));
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static JsonNode? Exported()
    {
        if (s_image is not { IsCompleted: true } task) return null;
        byte[] bytes = task.GetAwaiter().GetResult();
        using var image = SKBitmap.Decode(bytes);
        var colors = new HashSet<SKColor>();
        for (int x = 0; x < image.Width; x += 7)
            for (int y = 0; y < image.Height; y += 7) colors.Add(image.GetPixel(x, y));
        return new JsonObject { ["bytes"] = bytes.Length, ["width"] = image.Width, ["height"] = image.Height, ["colors"] = colors.Count };
    }
}
#endif
