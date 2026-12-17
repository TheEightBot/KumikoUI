#pragma warning disable KUMIKOEXP001 // reads the grid's engine and semantic tree

using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Maui;
using KumikoUI.SkiaSharp;
using Microsoft.Maui.DevFlow.Agent.Core;
using SampleApp.Shared;
using SkiaSharp;
using HttpRequest = Microsoft.Maui.DevFlow.Agent.Core.HttpRequest;
using HttpResponse = Microsoft.Maui.DevFlow.Agent.Core.HttpResponse;

namespace SampleApp.Maui;

/// <summary>
/// The tools of the <c>com.kumikoui.sample</c> extension that eng/device-tests uses: they open <see cref="DeviceTestPage"/>,
/// change it, and report what the grid holds, where its parts are and what it announced. Input and accessibility go through
/// the platform, never through these tools. Debug-only test code: it reads a few internals by reflection.
/// </summary>
internal static partial class DeviceTestTools
{
    /// <summary>The names of the tools, for the extension's description.</summary>
    public static readonly string[] Names = ["dt-open", "dt-close", "dt-set", "dt-state", "dt-nodes", "dt-log", "dt-texts", "dt-do", "dt-image", "dt-native"];

    private static readonly List<string> s_announcements = [];
    private static bool s_recording;

    /// <summary>Adds the tools to the sample's extension.</summary>
    public static void Map(Action<string, string, string, Func<HttpRequest, Task<HttpResponse>>> map)
    {
        map("dt-open", "Device tests: opens the test page. Body: setup, rows, columns, grid, columnProps, culture.", "POST", request => Run(request, Open));
        map("dt-close", "Device tests: shows the app's own shell again.", "POST", request => Run(request, Close));
        map("dt-set", "Device tests: sets properties of the grid, or of a column. Body: column, props.", "POST", request => Run(request, Set));
        map("dt-state", "Device tests: the state of the grid on the test page, and its place on the screen.", "GET", request => Run(request, (_, _) => State()));
        map("dt-nodes", "Device tests: name, role and bounds of every part that the grid describes.", "GET", request => Run(request, (_, _) => Nodes()));
        map("dt-log", "Device tests: the events and the announcements so far. Params: clear.", "POST", request => Run(request, ReadLog));
        map("dt-texts", "Device tests: the texts of one frame, and which of them are cut off.", "GET", request => Run(request, (_, _) => Texts()));
        map("dt-image", "Device tests: the grid drawn now, as a PNG of one pixel per DIP, in base64.", "GET", request => Run(request, (_, _) => Image()));
        map("dt-do", "Device tests: changes the data or the page from the app's side. Body: action and its arguments.", "POST", RunAction);
        map("dt-native", "Device tests: the native accessibility elements of the grid (iOS and Mac Catalyst), and actions on them.", "POST", request => Run(request, Native));
    }

    private static DeviceTestPage Page =>
        DeviceTestPage.Current ?? throw new InvalidOperationException("the test page is not open");

    private static async Task<HttpResponse> Run(HttpRequest request, Func<JsonElement, HttpRequest, object> tool)
    {
        try
        {
            var body = Body(request);
            return HttpResponse.Json(await MainThread.InvokeOnMainThreadAsync(() => tool(body, request)));
        }
        catch (Exception ex)
        {
            return HttpResponse.Json(new { error = ex.ToString() }, 400);
        }
    }

    private static JsonElement Body(HttpRequest request) =>
        JsonDocument.Parse(string.IsNullOrWhiteSpace(request.Body) ? "{}" : request.Body).RootElement;

    // ── The page ──

    private static object Open(JsonElement body, HttpRequest request)
    {
        RecordAnnouncements();
        var page = new DeviceTestPage(body);
        Application.Current!.Windows[0].Page = page;
        s_announcements.Clear();
        return new { opened = true };
    }

    private static object Close(JsonElement body, HttpRequest request)
    {
        Application.Current!.Windows[0].Page = new AppShell();
        return new { closed = true };
    }

    private static object Set(JsonElement body, HttpRequest request)
    {
        object target = body.TryGetProperty("column", out var column) ? Page.Column(column.GetString()!) : Page.Target;
        foreach (var property in body.GetProperty("props").EnumerateObject())
            SetProperty(target, property.Name, property.Value);
        return new { set = true };
    }

    /// <summary>Sets a property by name, from a JSON text, number, bool or null.</summary>
    public static void SetProperty(object target, string name, JsonElement value)
    {
        var property = target.GetType().GetProperty(name) ?? throw new ArgumentException($"{target.GetType().Name} has no {name}");
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        object? converted = value.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.True or JsonValueKind.False => value.GetBoolean(),
            JsonValueKind.Number => Convert.ChangeType(value.GetDouble(), type, CultureInfo.InvariantCulture),
            JsonValueKind.String when type.IsEnum => Enum.Parse(type, value.GetString()!),
            JsonValueKind.String when type == typeof(DateTime) => value.GetDateTime(),
            _ => value.GetString(),
        };
        property.SetValue(target, converted);
    }

    // ── Changes from the app's side ──

    private static async Task<HttpResponse> RunAction(HttpRequest request)
    {
        try
        {
            var body = Body(request);
            return HttpResponse.Json(await MainThread.InvokeOnMainThreadAsync(() => Act(body.GetProperty("action").GetString()!, body)));
        }
        catch (Exception ex)
        {
            return HttpResponse.Json(new { error = ex.ToString() }, 400);
        }
    }

    private static async Task<object> Act(string action, JsonElement body)
    {
        var page = Page;
        var grid = page.Grid;
        switch (action)
        {
            case "change": // one property of one row, as live data does
                SetProperty(page.Items[body.GetProperty("row").GetInt32()], body.GetProperty("property").GetString()!, body.GetProperty("value"));
                return new { };
            case "insert":
                page.Items.Insert(body.GetProperty("row").GetInt32(), DeviceTestRow.Create1(page.Items.Count + 1));
                return new { count = page.Items.Count };
            case "scroll":
                if (body.TryGetProperty("row", out var row)) grid.ScrollToRow(row.GetInt32(), KumikoScrollPosition.Start);
                if (body.TryGetProperty("column", out var column)) grid.ScrollToColumn(page.Column(column.GetString()!), KumikoScrollPosition.Start);
                if (body.TryGetProperty("x", out var x)) grid.HorizontalOffset = x.GetDouble();
                if (body.TryGetProperty("y", out var y)) grid.VerticalOffset = y.GetDouble();
                return new { };
            case "pin":
                grid.Pin(page.Items[body.GetProperty("row").GetInt32()], Enum.Parse<KumikoPinPosition>(body.GetProperty("position").GetString()!));
                return new { };
            case "group":
                grid.GroupDescriptions.Add(new GroupDescription(body.GetProperty("property").GetString()!));
                return new { };
            case "sort":
                grid.DataSource.ToggleSort(page.Column(body.GetProperty("column").GetString()!));
                return new { };
            case "clear-selection":
                grid.Selection.Clear();
                return new { };
            case "search":
                grid.SearchText = body.GetProperty("text").GetString() ?? "";
                return new { };
            case "bands":
                grid.ColumnBands.Add(new KumikoColumnBand { Key = "person", Header = "Person" });
                grid.ColumnBands.Add(new KumikoColumnBand { Key = "work", Header = "Work" });
                page.Column("Name").BandKey = page.Column("Id").BandKey = "person";
                page.Column("Department").BandKey = page.Column("Salary").BandKey = "work";
                return new { };
            case "rules":
                var score = page.Column("Score");
                score.FormatRules.Add(new KumikoValueRule
                {
                    Operator = KumikoRuleOperator.Greater, Value = 50d,
                    Style = new KumikoCellStyle { BackgroundColor = new KumikoColor(0, 128, 0), TextColor = new KumikoColor(255, 255, 255) },
                });
                score.FormatRules.Add(new KumikoIconSetRule { IconSet = KumikoIconSet.Arrows3 });
                return new { };
            case "lock": // every cell of the rows up to this number is read-only
                int limit = body.GetProperty("rows").GetInt32();
                grid.CellReadOnlyResolver = (item, _) => item is DeviceTestRow locked && locked.Id <= limit;
                return new { };
            case "details":
                grid.RowDetailsRenderer = new KumikoFieldListRowDetails { FieldColumns = 1 };
                return new { };
            case "filter-popup":
                page.Column(body.GetProperty("column").GetString()!).FilterPopupFactory = FilterPopupDemo.CreateRangePopup;
                return new { };
            case "export-image":
                using (var stream = new MemoryStream())
                {
                    await grid.ExportToImageAsync(stream);
                    using var bitmap = SKBitmap.Decode(stream.ToArray());
                    return new { bytes = stream.Length, width = bitmap?.Width ?? 0, height = bitmap?.Height ?? 0, colors = CountColors(bitmap) };
                }
            case "show": // menus and dialogs that an app can open itself
                bool shown = body.GetProperty("what").GetString() switch
                {
                    "column-menu" => grid.ShowColumnMenu(page.Column("Name")),
                    "edit-form" => grid.ShowEditForm(page.Items[0]),
                    "search" => Shown(grid.ShowSearchPanel),
                    _ => Shown(grid.ShowColumnChooser),
                };
                return new { shown };
            case "close-dialogs": // native pages that the grid put over the test page
                while (page.Navigation.ModalStack.Count > 0) await page.Navigation.PopModalAsync(false);
                return new { };
            case "strings": // every text of the language the grid uses now
                var strings = grid.DataSource.Strings;
                return new { strings = strings.GetType().GetProperties().Where(p => p.PropertyType == typeof(string)).Select(p => (string?)p.GetValue(strings)).ToArray() };
            case "bind": // a key of the app's own choice
                var modifiers = Enum.Parse<InputModifiers>(body.GetProperty("modifiers").GetString()!);
                grid.KeyBindings[new KumikoShortcut(Enum.Parse<KumikoKey>(body.GetProperty("key").GetString()!), modifiers)] =
                    Enum.Parse<KumikoKeyCommand>(body.GetProperty("command").GetString()!);
                return new { };
            case "value": // what the item holds, to its last digit, where a cell shows only its format
                object? held = typeof(DeviceTestRow).GetProperty(body.GetProperty("property").GetString()!)!.GetValue(page.Items[body.GetProperty("row").GetInt32()]);
                return new { value = held is DateTime date ? date.ToString("O") : Convert.ToString(held, CultureInfo.InvariantCulture) };
            case "focus":
                return new { focused = body.TryGetProperty("grid", out var inGrid) && inGrid.GetBoolean() ? grid.Focus() : page.Before.Focus() };
            case "theme":
                Application.Current!.UserAppTheme = Enum.Parse<AppTheme>(body.GetProperty("value").GetString()!);
                return new { };
            case "latency":
                page.Orders!.Latency = TimeSpan.FromMilliseconds(body.GetProperty("ms").GetInt32());
                return new { };
            case "clipboard-get":
                return new { text = await Clipboard.Default.GetTextAsync() };
            case "clipboard-set":
                await Clipboard.Default.SetTextAsync(body.GetProperty("text").GetString());
                return new { };
            default:
                throw new ArgumentException($"no action '{action}'");
        }
    }

    private static bool Shown(Action show)
    {
        show();
        return true;
    }

    private static int CountColors(SKBitmap? bitmap)
    {
        var colors = new HashSet<uint>();
        for (int y = 0; bitmap is not null && y < bitmap.Height; y += 3)
            for (int x = 0; x < bitmap.Width && colors.Count < 1000; x += 3)
                colors.Add((uint)bitmap.GetPixel(x, y));
        return colors.Count;
    }

    // ── State ──

    private static object State()
    {
        var page = Page;
        var grid = page.Grid;
        var source = grid.DataSource;
        var input = grid.InputController;
        var edit = grid.EditSession;
        var text = input.ActiveTextInput;
        var style = grid.GridStyle;
        var engine = Engine(grid);
        var tooltip = Internal<object>(input, "Tooltip");
        var (originX, originY, density) = ScreenOrigin(grid);
        var hovered = input.HoveredHit;
        return new Dictionary<string, object?>
        {
            ["screen"] = new { x = originX, y = originY, density, width = grid.Width, height = grid.Height },
            ["renderMode"] = grid.ActiveRenderMode.ToString(),
            ["zoom"] = grid.ZoomFactor,
            ["scroll"] = new { x = grid.HorizontalOffset, y = grid.VerticalOffset, maxX = engine.Scroll.MaxOffsetX, maxY = engine.Scroll.MaxOffsetY },
            ["rowCount"] = source.RowCount,
            ["itemCount"] = page.Items.Count,
            ["current"] = Cell(source, grid.Selection.CurrentCell),
            ["selectedRows"] = grid.Selection.SelectedRows.Order().Take(100).ToArray(),
            ["cells"] = grid.CellSelection.Ranges.Select(r => new { top = r.TopRow, bottom = r.BottomRow, left = r.FirstDisplayColumn, right = r.LastDisplayColumn }).ToArray(),
            ["edit"] = new
            {
                isEditing = edit.IsEditing,
                cell = edit.IsEditing ? Cell(source, edit.EditCell) : null,
                isRowEditing = edit.IsRowEditing,
                isNewItemPending = edit.IsNewItemPending,
                editor = edit.ActiveEditor?.GetType().Name,
            },
            ["text"] = text is null ? null : new
            {
                text = text.Text,
                caret = text.CursorPosition,
                selectionStart = text.Selection.Start,
                selectionLength = text.Selection.Length,
                composing = text.Composition is { Length: > 0 } range ? text.Text.Substring(range.Start, range.Length) : null,
            },
            ["canUndo"] = grid.CanUndo,
            ["canRedo"] = grid.CanRedo,
            ["page"] = new { index = grid.PageIndex, count = grid.PageCount },
            ["sort"] = source.ActiveSortColumns.Select(c => $"{c.Header} {c.SortDirection}").ToArray(),
            ["filters"] = source.ActiveFilters.Select(f => f.Column.Header).ToArray(),
            ["groups"] = source.GroupDescriptions.Select(g => g.PropertyName).ToArray(),
            ["columns"] = source.Columns.Select((c, i) => new { header = c.Header, display = source.ToDisplayIndex(i), width = c.Width, freeze = c.FreezeMode.ToString() }).ToArray(),
            ["pinned"] = new { top = source.PinnedTopRowCount, bottom = source.PinnedBottomRowCount },
            ["popup"] = input.ActivePopup?.GetType().Name,
            ["focusArea"] = input.FocusArea.ToString(),
            ["focusedHeader"] = input.FocusedHeader?.Header,
            ["cursor"] = input.Cursor.ToString(),
            ["hovered"] = new { region = hovered.Region.ToString(), row = hovered.RowIndex, column = hovered.Column?.Header },
            ["tooltip"] = Field<bool>(tooltip, "IsVisible") ? Field<string>(tooltip, "Text") : null,
            ["isAutoScrolling"] = input.IsAutoScrolling,
            ["isAnimating"] = input.IsAnimating || input.IsInertialScrolling,
            ["needsFrames"] = engine.NeedsFrames,
            ["isLoading"] = grid.IsLoading,
            ["rangeRequests"] = page.Orders?.RangeRequests,
            ["textScale"] = grid.EffectiveTextScale,
            ["fontSize"] = style.CellFont.Size,
            ["rowHeight"] = style.RowHeight,
            ["headerHeight"] = style.HeaderHeight,
            ["theme"] = grid.Theme.ToString(),
            ["background"] = Hex(style.BackgroundColor),
            ["textColor"] = Hex(style.CellTextColor),
            ["nativeFocus"] = page.Before.IsFocused ? "before" : null,
            ["hasAccessibilityTree"] = grid.GetSemanticTree() is not null,
            ["appVisible"] = IsWindowVisible(grid),
        };
    }

    private static object? Cell(KumikoSource source, CellPosition cell) => !cell.IsValid ? null : new
    {
        row = cell.Row,
        column = cell.Column < source.Columns.Count ? source.Columns[cell.Column].Header : null,
        text = cell.Row < source.RowCount && cell.Column < source.Columns.Count && !source.IsNonDataRow(cell.Row)
            ? source.GetCellDisplayText(cell.Row, source.Columns[cell.Column]) : null,
    };

    private static string Hex(KumikoColor color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private static object Nodes() => new
    {
        nodes = Describe(Page.Grid).Select(item => new
        {
            depth = item.Depth,
            role = item.Node.Role.ToString(),
            name = item.Node.Name,
            value = item.Node.Value,
            states = item.Node.States.ToString(),
            actions = item.Node.Actions.ToString(),
            row = item.Node.RowIndex,
            column = item.Node.ColumnIndex,
            level = item.Node.Level,
            x = item.Node.Bounds.X, y = item.Node.Bounds.Y, width = item.Node.Bounds.Width, height = item.Node.Bounds.Height,
        }).ToArray(),
    };

    /// <summary>What a grid describes of itself, read through a tree of its own: where a test aims its touches.</summary>
    internal static List<(KumikoSemanticNode Node, int Depth)> Describe(KumikoDataGrid grid)
    {
        var create = typeof(KumikoDataGrid).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic).First(m => m.Name.EndsWith(".CreateSemanticTree", StringComparison.Ordinal));
        using var tree = (KumikoSemanticTree)create.Invoke(grid, null)!;
        var nodes = new List<(KumikoSemanticNode, int)>();
        Collect(tree.Root, 0);
        return nodes;

        void Collect(KumikoSemanticId id, int depth)
        {
            if (!tree.TryGetNode(id, out var node) || depth > 12) return;
            nodes.Add((node, depth));
            var children = new List<KumikoSemanticId>();
            tree.GetChildren(id, children);
            foreach (var child in children) Collect(child, depth + 1);
        }
    }

    private static object ReadLog(JsonElement body, HttpRequest request)
    {
        var page = Page;
        var result = new
        {
            events = page.Entries.Select(e => new { number = e.Number, name = e.Event, detail = e.Detail }).ToArray(),
            announcements = s_announcements.ToArray(),
        };
        if (body.TryGetProperty("clear", out var clear) && clear.GetBoolean())
        {
            ((IList)page.Entries).Clear();
            s_announcements.Clear();
        }
        return result;
    }

    private static KumikoGridEngine Engine(KumikoDataGrid grid) =>
        (KumikoGridEngine)typeof(KumikoDataGrid).GetField("_engine", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(grid)!;

    private static T? Internal<T>(object target, string property) =>
        (T?)target.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target);

    private static T? Field<T>(object? target, string field) =>
        target?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target) is T value ? value : default;

    // ── Announcements ──

    /// <summary>
    /// Puts a recorder in front of MAUI's screen reader service, so that a test can count what the grid says where no
    /// screen reader runs. Every announcement still reaches the platform.
    /// </summary>
    private static void RecordAnnouncements()
    {
        if (s_recording) return;
        var field = typeof(SemanticScreenReader).GetFields(BindingFlags.Static | BindingFlags.NonPublic).First(f => f.FieldType == typeof(ISemanticScreenReader));
        field.SetValue(null, new Recorder(SemanticScreenReader.Default));
        s_recording = true;
    }

    private sealed class Recorder(ISemanticScreenReader inner) : ISemanticScreenReader
    {
        public void Announce(string text)
        {
            s_announcements.Add(text);
            inner.Announce(text);
        }
    }

    // ── Texts ──

    /// <summary>Draws one frame on a canvas of its own and reports every text in it.</summary>
    private static object Texts()
    {
        var grid = Page.Grid;
        using var bitmap = new SKBitmap(Math.Max(1, (int)grid.Width), Math.Max(1, (int)grid.Height));
        using var canvas = new SKCanvas(bitmap);
        using var inner = new SkiaDrawingContext(canvas);
        var recorder = new TextRecorder(inner);
        Engine(grid).Render(recorder, (float)grid.Width, (float)grid.Height);
        // The edit form is a page of native controls
        foreach (var page in Page.Navigation.ModalStack)
            foreach (var view in page.GetVisualTreeDescendants().OfType<View>())
                if (view is Label or Button && view is { IsVisible: true, Width: > 0 })
                    recorder.Texts.Add(DescribeNative(view));
        return new { texts = recorder.Texts };
    }

    private static object Image()
    {
        var grid = Page.Grid;
        using var bitmap = new SKBitmap(Math.Max(1, (int)grid.Width), Math.Max(1, (int)grid.Height));
        using var canvas = new SKCanvas(bitmap);
        using var context = new SkiaDrawingContext(canvas);
        Engine(grid).Render(context, (float)grid.Width, (float)grid.Height);
        canvas.Flush();
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return new { png = Convert.ToBase64String(data.ToArray()) };
    }

    private static object DescribeNative(View view)
    {
        string text = view is Label label ? label.Text ?? "" : ((Button)view).Text ?? "";
        var mode = view is Label wrapped ? wrapped.LineBreakMode : ((Button)view).LineBreakMode;
        bool wraps = mode is LineBreakMode.WordWrap or LineBreakMode.CharacterWrap;
        var needed = view.Measure(wraps ? view.Width : double.PositiveInfinity, double.PositiveInfinity);
        return new
        {
            text, native = true, width = view.Width, height = view.Height, neededWidth = needed.Width, neededHeight = needed.Height,
            cut = needed.Width > view.Width + 1 || needed.Height > view.Height + 1,
        };
    }

    private sealed class TextRecorder(IDrawingContext inner) : IDrawingContext
    {
        private readonly Stack<(float X, float Y)> _saved = new();
        private float _x, _y;

        public List<object> Texts { get; } = [];

        private void Add(string text, KumikoRect rect, KumikoPaint paint, KumikoTextWrap wrap)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var size = wrap == KumikoTextWrap.None ? inner.MeasureText(text, paint) : inner.MeasureText(text, paint, rect.Width, wrap);
            Texts.Add(new
            {
                text,
                x = rect.X + _x, y = rect.Y + _y, width = rect.Width, height = rect.Height,
                neededWidth = size.Width, neededHeight = size.Height,
                cut = size.Width > rect.Width + 1 || wrap != KumikoTextWrap.None && size.Height > rect.Height + 1,
                color = Hex(paint.Color), fontSize = paint.Font?.Size,
            });
        }

        public void DrawTextInRect(string text, KumikoRect rect, KumikoPaint paint, KumikoTextAlignment horizontalAlignment, KumikoVerticalAlignment verticalAlignment, bool clip)
        {
            Add(text, rect, paint, KumikoTextWrap.None);
            inner.DrawTextInRect(text, rect, paint, horizontalAlignment, verticalAlignment, clip);
        }

        public void DrawTextInRect(string text, KumikoRect rect, KumikoPaint paint, KumikoTextAlignment horizontalAlignment, KumikoVerticalAlignment verticalAlignment, bool clip, KumikoTextWrap wrap)
        {
            Add(text, rect, paint, wrap);
            inner.DrawTextInRect(text, rect, paint, horizontalAlignment, verticalAlignment, clip, wrap);
        }

        public void DrawText(string text, float x, float y, KumikoPaint paint)
        {
            var size = inner.MeasureText(text, paint);
            Add(text, new KumikoRect(x, y, size.Width, size.Height), paint, KumikoTextWrap.None);
            inner.DrawText(text, x, y, paint);
        }

        public void Save() { _saved.Push((_x, _y)); inner.Save(); }
        public void Restore() { if (_saved.Count > 0) (_x, _y) = _saved.Pop(); inner.Restore(); }
        public void Translate(float dx, float dy) { _x += dx; _y += dy; inner.Translate(dx, dy); }
        public void DrawRect(KumikoRect rect, KumikoPaint paint) => inner.DrawRect(rect, paint);
        public void FillRect(KumikoRect rect, KumikoPaint paint) => inner.FillRect(rect, paint);
        public void DrawRoundRect(KumikoRect rect, float cornerRadius, KumikoPaint paint) => inner.DrawRoundRect(rect, cornerRadius, paint);
        public void FillRoundRect(KumikoRect rect, float cornerRadius, KumikoPaint paint) => inner.FillRoundRect(rect, cornerRadius, paint);
        public void DrawLine(float x1, float y1, float x2, float y2, KumikoPaint paint) => inner.DrawLine(x1, y1, x2, y2, paint);
        public void FillPolygon(ReadOnlySpan<KumikoPoint> points, KumikoPaint paint) => inner.FillPolygon(points, paint);
        public void DrawPolyline(ReadOnlySpan<KumikoPoint> points, KumikoPaint paint) => inner.DrawPolyline(points, paint);
        public KumikoSize MeasureText(string text, KumikoPaint paint) => inner.MeasureText(text, paint);
        public KumikoSize MeasureText(string text, int start, int length, KumikoPaint paint) => inner.MeasureText(text, start, length, paint);
        public KumikoSize MeasureText(string text, KumikoPaint paint, float maxWidth, KumikoTextWrap wrap) => inner.MeasureText(text, paint, maxWidth, wrap);
        public KumikoFontMetrics GetFontMetrics(KumikoPaint paint) => inner.GetFontMetrics(paint);
        public void ClipRect(KumikoRect rect) => inner.ClipRect(rect);
        public void DrawImage(object image, KumikoRect destRect) => inner.DrawImage(image, destRect);
    }

    // ── Platform ──

#if ANDROID
	/// <summary>The grid's top-left corner in screen pixels, and the pixels per DIP.</summary>
	private static (double X, double Y, double Density) ScreenOrigin(KumikoDataGrid grid)
	{
		if (grid.Handler?.PlatformView is not Android.Views.View view) return (0, 0, 0);
		var location = new int[2];
		view.GetLocationOnScreen(location);
		return (location[0], location[1], view.Resources?.DisplayMetrics?.Density ?? 1);
	}

	private static bool IsWindowVisible(KumikoDataGrid grid) => grid.Handler?.PlatformView is Android.Views.View { IsShown: true, HasWindowFocus: true };

	private static object Native(JsonElement body, HttpRequest request) => throw new NotSupportedException("read the tree with UiAutomation");
#elif WINDOWS
	/// <summary>The grid's top-left corner in pixels of the window's client area, and the pixels per DIP.</summary>
	private static (double X, double Y, double Density) ScreenOrigin(KumikoDataGrid grid)
	{
		if (grid.Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement { XamlRoot: { } root } view) return (0, 0, 0);
		var corner = view.TransformToVisual(null).TransformPoint(default);
		return (corner.X * root.RasterizationScale, corner.Y * root.RasterizationScale, root.RasterizationScale);
	}

	private static bool IsWindowVisible(KumikoDataGrid grid) => grid.Handler?.PlatformView is Microsoft.UI.Xaml.UIElement { XamlRoot.IsHostVisible: true };

	private static object Native(JsonElement body, HttpRequest request) => throw new NotSupportedException("read the tree through UI Automation");
#elif !(IOS || MACCATALYST)
    private static (double X, double Y, double Density) ScreenOrigin(KumikoDataGrid grid) => (0, 0, 1);

    private static bool IsWindowVisible(KumikoDataGrid grid) => true;

    private static object Native(JsonElement body, HttpRequest request) => throw new NotSupportedException();
#endif
}
