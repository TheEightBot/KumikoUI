using System.Diagnostics;
using System.Text.Json.Nodes;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.StationsAndDesktops;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace KumikoDriver;

internal static class Desktop
{
    public static unsafe uint LastInput()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)sizeof(LASTINPUTINFO) };
        PInvoke.GetLastInputInfo(ref info);
        return info.dwTime;
    }

    /// <summary>Whether somebody uses the machine: how long nothing was typed or moved, and what is in front.</summary>
    public static unsafe JsonObject Machine()
    {
        uint pid = 0;
        PInvoke.GetWindowThreadProcessId(PInvoke.GetForegroundWindow(), &pid);
        string front = "";
        try { if (pid != 0) front = Process.GetProcessById((int)pid).ProcessName; }
        catch (ArgumentException) { }
        // On the lock screen and at an elevation prompt another desktop has the input
        using var desktop = PInvoke.OpenInputDesktop_SafeHandle(0, false, DESKTOP_ACCESS_FLAGS.DESKTOP_READOBJECTS);
        return new JsonObject
        {
            ["idle"] = unchecked(PInvoke.GetTickCount() - LastInput()) / 1000, ["front"] = front, ["locked"] = desktop.IsInvalid,
            ["session"] = Process.GetCurrentProcess().SessionId,
            ["width"] = PInvoke.GetSystemMetrics(Windows.Win32.UI.WindowsAndMessaging.SYSTEM_METRICS_INDEX.SM_CXSCREEN),
            ["height"] = PInvoke.GetSystemMetrics(Windows.Win32.UI.WindowsAndMessaging.SYSTEM_METRICS_INDEX.SM_CYSCREEN),
            ["freeGB"] = new DriveInfo("C").AvailableFreeSpace >> 30,
            ["profile"] = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ["version"] = Environment.OSVersion.VersionString,
        };
    }
}
