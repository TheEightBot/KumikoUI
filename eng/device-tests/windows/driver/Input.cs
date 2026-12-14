using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.Input.Pointer;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KumikoDriver;

/// <summary>
/// Mouse, keyboard and touch as the system's own input queue takes them. All of it goes wherever the focus and the pointer are, so
/// every call first makes sure that this is the app, and that nobody else touched the machine since the last call.
/// </summary>
internal static class Input
{
    private static uint s_ownInput;
    private static readonly HashSet<VIRTUAL_KEY> s_down = [];
    private static bool s_leftDown, s_rightDown;

    // ── Safety ──

    /// <summary>The driver owns the machine from here on: what came before does not count as somebody else's input.</summary>
    public static void Begin() => s_ownInput = Desktop.LastInput();

    private static void Check()
    {
        uint last = Desktop.LastInput();
        if (unchecked((int)(last - s_ownInput)) > 0)
        {
            ReleaseAll();
            throw new InUseException("somebody else used the virtual machine's mouse or keyboard, so the run stops");
        }
        if (!AppWindow.IsInFront && !AppWindow.ToFront())
        {
            ReleaseAll();
            throw new DriverException($"the app is not in front, '{AppWindow.Title(PInvoke.GetForegroundWindow())[..Math.Min(20, AppWindow.Title(PInvoke.GetForegroundWindow()).Length)]}' is: no input was sent");
        }
    }

    private static unsafe void Send(params INPUT[] inputs)
    {
        uint sent = PInvoke.SendInput(inputs, sizeof(INPUT));
        // The time of the last input is that of the last one sent, once the system has taken it
        s_ownInput = Math.Max(unchecked(PInvoke.GetTickCount() + 30), s_ownInput);
        if (sent != inputs.Length) throw new DriverException($"the system refused input: {Marshal.GetLastPInvokeErrorMessage()}");
    }

    private static System.Drawing.Point ToScreen(double x, double y)
    {
        var origin = AppWindow.Origin;
        double scale = PInvoke.GetDpiForWindow(AppWindow.Handle) / 96.0;
        return new((int)Math.Round(origin.X + x * scale), (int)Math.Round(origin.Y + y * scale));
    }

    private static void CheckPlace(System.Drawing.Point point)
    {
        var window = PInvoke.WindowFromPoint(point);
        if (window.IsNull || !Processes.IsOurs(AppWindow.Owner(window)))
            throw new DriverException($"another app is at {point.X}, {point.Y} of the screen: no input was sent");
    }

    // ── Mouse: DIPs of the app's client area ──

    private static INPUT Mouse(MOUSE_EVENT_FLAGS flags, int data = 0, System.Drawing.Point? at = null)
    {
        var input = new INPUT { type = INPUT_TYPE.INPUT_MOUSE };
        input.Anonymous.mi.dwFlags = flags;
        input.Anonymous.mi.mouseData = unchecked((uint)data);
        if (at is { } p)
        {
            // 0 to 65535 over the primary screen; the half keeps the division from landing one pixel short
            int width = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXSCREEN), height = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CYSCREEN);
            input.Anonymous.mi.dx = (int)((p.X * 65536L + width / 2) / width);
            input.Anonymous.mi.dy = (int)((p.Y * 65536L + height / 2) / height);
        }
        return input;
    }

    public static void MouseMove(double x, double y)
    {
        Check();
        var point = ToScreen(x, y);
        if (!s_leftDown) CheckPlace(point);
        Send(Mouse(MOUSE_EVENT_FLAGS.MOUSEEVENTF_MOVE | MOUSE_EVENT_FLAGS.MOUSEEVENTF_ABSOLUTE, at: point));
        for (int i = 0; i < 100; i++) // what comes next depends on it
        {
            PInvoke.GetCursorPos(out var now);
            if (Math.Abs(now.X - point.X) <= 1 && Math.Abs(now.Y - point.Y) <= 1) return;
            Thread.Sleep(1);
        }
        PInvoke.GetCursorPos(out var end);
        throw new DriverException($"the pointer is at {end.X}, {end.Y} of the screen, not at {point.X}, {point.Y}");
    }

    public static void MouseButton(bool right, bool down)
    {
        Check();
        if (down)
        {
            PInvoke.GetCursorPos(out var point);
            CheckPlace(point);
        }
        Send(Mouse(right ? down ? MOUSE_EVENT_FLAGS.MOUSEEVENTF_RIGHTDOWN : MOUSE_EVENT_FLAGS.MOUSEEVENTF_RIGHTUP
            : down ? MOUSE_EVENT_FLAGS.MOUSEEVENTF_LEFTDOWN : MOUSE_EVENT_FLAGS.MOUSEEVENTF_LEFTUP));
        if (right) s_rightDown = down; else s_leftDown = down;
    }

    /// <summary>Turns the wheel where the pointer is. 120 is a notch; away from the user and to the right are positive.</summary>
    public static void Wheel(int delta, bool horizontal)
    {
        Check();
        PInvoke.GetCursorPos(out var point);
        CheckPlace(point);
        Send(Mouse(horizontal ? MOUSE_EVENT_FLAGS.MOUSEEVENTF_HWHEEL : MOUSE_EVENT_FLAGS.MOUSEEVENTF_WHEEL, delta));
    }

    // ── Keyboard ──

    private static readonly Dictionary<string, VIRTUAL_KEY> s_names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["enter"] = VIRTUAL_KEY.VK_RETURN, ["tab"] = VIRTUAL_KEY.VK_TAB, ["space"] = VIRTUAL_KEY.VK_SPACE, ["backspace"] = VIRTUAL_KEY.VK_BACK,
        ["escape"] = VIRTUAL_KEY.VK_ESCAPE, ["delete"] = VIRTUAL_KEY.VK_DELETE, ["home"] = VIRTUAL_KEY.VK_HOME, ["end"] = VIRTUAL_KEY.VK_END,
        ["pageup"] = VIRTUAL_KEY.VK_PRIOR, ["pagedown"] = VIRTUAL_KEY.VK_NEXT, ["up"] = VIRTUAL_KEY.VK_UP, ["down"] = VIRTUAL_KEY.VK_DOWN,
        ["left"] = VIRTUAL_KEY.VK_LEFT, ["right"] = VIRTUAL_KEY.VK_RIGHT, ["f2"] = VIRTUAL_KEY.VK_F2, ["f6"] = VIRTUAL_KEY.VK_F6,
        ["shift"] = VIRTUAL_KEY.VK_LSHIFT, ["ctrl"] = VIRTUAL_KEY.VK_LCONTROL, ["alt"] = VIRTUAL_KEY.VK_LMENU,
    };

    private static VIRTUAL_KEY Key(string name) =>
        s_names.TryGetValue(name, out var key) ? key
        : name.Length == 1 && char.IsAsciiLetterOrDigit(name[0]) ? (VIRTUAL_KEY)char.ToUpperInvariant(name[0])
        : throw new DriverException($"no key '{name}'");

    private static INPUT Keyboard(VIRTUAL_KEY key, bool up)
    {
        var input = new INPUT { type = INPUT_TYPE.INPUT_KEYBOARD };
        input.Anonymous.ki.wVk = key;
        input.Anonymous.ki.wScan = (ushort)PInvoke.MapVirtualKey((uint)key, MAP_VIRTUAL_KEY_TYPE.MAPVK_VK_TO_VSC);
        if (up) input.Anonymous.ki.dwFlags |= KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP;
        if (key is >= VIRTUAL_KEY.VK_PRIOR and <= VIRTUAL_KEY.VK_DOWN or VIRTUAL_KEY.VK_INSERT or VIRTUAL_KEY.VK_DELETE)
            input.Anonymous.ki.dwFlags |= KEYBD_EVENT_FLAGS.KEYEVENTF_EXTENDEDKEY;
        return input;
    }

    public static void KeyDown(string name)
    {
        Check();
        var key = Key(name);
        Send(Keyboard(key, up: false));
        s_down.Add(key);
    }

    public static void KeyUp(string name)
    {
        var key = Key(name);
        if (s_down.Remove(key)) Send(Keyboard(key, up: true));
    }

    public static void Press(string name, IEnumerable<string> modifiers)
    {
        var held = modifiers.ToArray();
        try
        {
            foreach (string modifier in held) KeyDown(modifier);
            KeyDown(name);
            KeyUp(name);
        }
        finally
        {
            foreach (string modifier in held.Reverse()) KeyUp(modifier);
        }
    }

    /// <summary>Types text as the touch keyboard and dictation do: characters, not keys. Works for any character.</summary>
    public static void Type(string text)
    {
        foreach (char c in text)
        {
            Check();
            INPUT Unit(bool up)
            {
                var input = new INPUT { type = INPUT_TYPE.INPUT_KEYBOARD };
                input.Anonymous.ki.wScan = c;
                input.Anonymous.ki.dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_UNICODE | (up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0);
                return input;
            }
            // Letters and digits as the keys they are, so that what a key press does is tested too
            if (char.IsAsciiLetterOrDigit(c) || c == ' ')
                Press(c == ' ' ? "space" : c.ToString(), char.IsAsciiLetterUpper(c) ? ["shift"] : []);
            else Send(Unit(false), Unit(true));
            Thread.Sleep(5);
        }
    }

    // ── Touch ──

    private sealed record Contact(uint Id, System.Drawing.Point Point);

    private static readonly Lock s_touchLock = new();
    private static Contact[] s_contacts = [];
    private static bool s_touchReady;
    private static Thread? s_holder;
    private static long s_lastTouch;

    /// <summary>One frame of touch: <paramref name="phase"/> is down, move or up for all fingers.</summary>
    public static void Touch((double X, double Y)[] points, string phase)
    {
        if (phase != "up") Check();
        var contacts = points.Select((p, i) => new Contact((uint)i, ToScreen(p.X, p.Y))).ToArray();
        if (phase == "down") foreach (var contact in contacts) CheckPlace(contact.Point);
        lock (s_touchLock)
        {
            if (!s_touchReady)
            {
                if (!PInvoke.InitializeTouchInjection(10, TOUCH_FEEDBACK_MODE.TOUCH_FEEDBACK_NONE))
                    throw new DriverException($"no touch injection: {Marshal.GetLastPInvokeErrorMessage()}");
                s_touchReady = true;
            }
            // A finger lifts where it last was
            if (phase == "up") contacts = s_contacts;
            if (contacts.Length == 0) return;
            Inject(contacts, phase switch
            {
                "down" => POINTER_FLAGS.POINTER_FLAG_DOWN | POINTER_FLAGS.POINTER_FLAG_INRANGE | POINTER_FLAGS.POINTER_FLAG_INCONTACT,
                "move" => POINTER_FLAGS.POINTER_FLAG_UPDATE | POINTER_FLAGS.POINTER_FLAG_INRANGE | POINTER_FLAGS.POINTER_FLAG_INCONTACT,
                _ => POINTER_FLAGS.POINTER_FLAG_UP,
            });
            s_contacts = phase == "up" ? [] : contacts;
        }
        if (s_holder is null)
        {
            s_holder = new Thread(Hold) { IsBackground = true };
            s_holder.Start();
        }
    }

    /// <summary>The system lifts a finger that sends nothing for a while, so a finger at rest goes on reporting its place.</summary>
    private static void Hold()
    {
        while (true)
        {
            Thread.Sleep(15);
            lock (s_touchLock)
            {
                if (s_contacts.Length == 0 || Environment.TickCount64 - s_lastTouch < 30) continue;
                try { Inject(s_contacts, POINTER_FLAGS.POINTER_FLAG_UPDATE | POINTER_FLAGS.POINTER_FLAG_INRANGE | POINTER_FLAGS.POINTER_FLAG_INCONTACT); }
                catch (DriverException) { s_contacts = []; }
            }
        }
    }

    private static void Inject(Contact[] contacts, POINTER_FLAGS flags)
    {
        var frame = new POINTER_TOUCH_INFO[contacts.Length];
        for (int i = 0; i < contacts.Length; i++)
        {
            var p = contacts[i].Point;
            frame[i].pointerInfo.pointerType = POINTER_INPUT_TYPE.PT_TOUCH;
            frame[i].pointerInfo.pointerId = contacts[i].Id;
            frame[i].pointerInfo.ptPixelLocation = p;
            frame[i].pointerInfo.pointerFlags = flags;
            frame[i].touchMask = PInvoke.TOUCH_MASK_CONTACTAREA | PInvoke.TOUCH_MASK_ORIENTATION | PInvoke.TOUCH_MASK_PRESSURE;
            frame[i].rcContact = new RECT(p.X - 2, p.Y - 2, p.X + 2, p.Y + 2);
            frame[i].orientation = 90;
            frame[i].pressure = 32000;
        }
        if (!PInvoke.InjectTouchInput(frame))
        {
            int error = Marshal.GetLastPInvokeError();
            s_contacts = [];
            throw new DriverException($"the system refused touch: {error} {Marshal.GetPInvokeErrorMessage(error)}");
        }
        s_lastTouch = Environment.TickCount64;
        s_ownInput = Math.Max(unchecked(PInvoke.GetTickCount() + 30), s_ownInput);
    }

    /// <summary>Plays the paths of several fingers: each a list of (ms, x, y), with straight lines between. They may start and end apart.</summary>
    public static void Gesture(JsonArray fingers)
    {
        var paths = fingers.Select(f => f!.AsArray().Select(p => (Ms: (double)p![0]!, X: (double)p[1]!, Y: (double)p[2]!)).ToArray()).ToArray();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        // Fingers that are down at the same time go down and up together; others one after the other
        foreach (var group in paths.GroupBy(p => p[0].Ms))
        {
            var together = group.ToArray();
            double start = together[0][0].Ms, end = together.Max(p => p[^1].Ms);
            while (clock.Elapsed.TotalMilliseconds < start) Thread.Sleep(1);
            Touch([.. together.Select(p => (p[0].X, p[0].Y))], "down");
            try
            {
                double now;
                while ((now = clock.Elapsed.TotalMilliseconds) < end)
                {
                    Thread.Sleep(8);
                    Touch([.. together.Select(p => At(p, Math.Min(now, end)))], "move");
                }
                Touch([.. together.Select(p => (p[^1].X, p[^1].Y))], "move");
            }
            finally { Touch([], "up"); }
        }
    }

    private static (double, double) At((double Ms, double X, double Y)[] path, double ms)
    {
        for (int i = 1; i < path.Length; i++)
        {
            if (ms > path[i].Ms) continue;
            double length = path[i].Ms - path[i - 1].Ms, part = length <= 0 ? 1 : (ms - path[i - 1].Ms) / length;
            return (path[i - 1].X + (path[i].X - path[i - 1].X) * part, path[i - 1].Y + (path[i].Y - path[i - 1].Y) * part);
        }
        return (path[^1].X, path[^1].Y);
    }

    // ── The end ──

    /// <summary>Lets go of everything this driver holds down, whatever is in front.</summary>
    public static void ReleaseAll()
    {
        try { Touch([], "up"); }
        catch (DriverException) { }
        foreach (var key in s_down.ToArray()) Send(Keyboard(key, up: true));
        s_down.Clear();
        if (s_leftDown) Send(Mouse(MOUSE_EVENT_FLAGS.MOUSEEVENTF_LEFTUP));
        if (s_rightDown) Send(Mouse(MOUSE_EVENT_FLAGS.MOUSEEVENTF_RIGHTUP));
        s_leftDown = s_rightDown = false;
    }

    public static unsafe string Cursor()
    {
        var info = new CURSORINFO { cbSize = (uint)sizeof(CURSORINFO) };
        PInvoke.GetCursorInfo(ref info);
        foreach (var (name, id) in new[] { ("arrow", PInvoke.IDC_ARROW), ("hand", PInvoke.IDC_HAND), ("ew-resize", PInvoke.IDC_SIZEWE), ("ns-resize", PInvoke.IDC_SIZENS), ("text", PInvoke.IDC_IBEAM), ("not-allowed", PInvoke.IDC_NO), ("move", PInvoke.IDC_SIZEALL), ("wait", PInvoke.IDC_WAIT) })
            if (PInvoke.LoadCursor(default(HINSTANCE), id) == info.hCursor) return name;
        return info.hCursor.IsNull ? "none" : "another cursor";
    }
}
