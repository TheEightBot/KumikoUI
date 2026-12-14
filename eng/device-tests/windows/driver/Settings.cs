using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KumikoDriver;

/// <summary>
/// The user's settings that some checks change: app theme, contrast theme and text size. Before the first change of one, its value
/// goes to a file, so that the next run restores it when this one is cut off before it can.
/// </summary>
internal static class Settings
{
    private const string Personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string Accessibility = @"HKEY_CURRENT_USER\Software\Microsoft\Accessibility";

    private static string s_path = "";
    private static JsonObject s_before = [];

    public static void Open(string path)
    {
        s_path = path;
        if (File.Exists(path)) s_before = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
    }

    private static string? Current(string name) => name switch
    {
        "theme" => Registry.GetValue(Personalize, "AppsUseLightTheme", null)?.ToString() ?? "",
        "text-scale" => Registry.GetValue(Accessibility, "TextScaleFactor", null)?.ToString() ?? "",
        "contrast" => ReadContrast(),
        _ => throw new DriverException($"no setting '{name}'"),
    };

    public static JsonObject All() => new() { ["theme"] = Current("theme"), ["text-scale"] = Current("text-scale"), ["contrast"] = Current("contrast"), ["to-restore"] = s_before.DeepClone() };

    public static void Set(string name, string value)
    {
        if (!s_before.ContainsKey(name))
        {
            s_before[name] = Current(name);
            File.WriteAllText(s_path, s_before.ToJsonString());
        }
        Write(name, value);
    }

    public static void Restore(string name)
    {
        if (s_before[name] is not { } before) return;
        string value = (string)before!;
        if (Current(name) != value) Write(name, value);
        for (int i = 0; i < 100 && Current(name) != value; i++) Thread.Sleep(50);
        if (Current(name) != value) throw new DriverException($"the setting {name} is '{Current(name)}' and should be '{value}' again");
        s_before.Remove(name);
        if (s_before.Count == 0) File.Delete(s_path);
        else File.WriteAllText(s_path, s_before.ToJsonString());
    }

    public static void RestoreAll()
    {
        foreach (string name in s_before.Select(p => p.Key).ToArray()) Restore(name);
    }

    private static void Write(string name, string value)
    {
        switch (name)
        {
            case "theme":
                WriteNumber(Personalize, "AppsUseLightTheme", value);
                Broadcast("ImmersiveColorSet");
                break;
            case "text-scale":
                WriteNumber(Accessibility, "TextScaleFactor", value);
                Broadcast("WindowMetrics");
                break;
            case "contrast":
                WriteContrast(value);
                break;
        }
    }

    private static void WriteNumber(string key, string name, string value)
    {
        if (value.Length > 0)
        {
            Registry.SetValue(key, name, int.Parse(value), RegistryValueKind.DWord);
            return;
        }
        using var opened = Registry.CurrentUser.OpenSubKey(key[(key.IndexOf('\\') + 1)..], writable: true);
        opened?.DeleteValue(name, throwOnMissingValue: false);
    }

    private static unsafe void Broadcast(string what)
    {
        fixed (char* text = what)
            PInvoke.SendMessageTimeout(HWND.HWND_BROADCAST, PInvoke.WM_SETTINGCHANGE, 0, (nint)text, SEND_MESSAGE_TIMEOUT_FLAGS.SMTO_ABORTIFHUNG, 1000, null);
    }

    // flags|scheme; only the "on" flag and the scheme change
    private static unsafe string ReadContrast()
    {
        var info = new HIGHCONTRASTW { cbSize = (uint)sizeof(HIGHCONTRASTW) };
        if (!PInvoke.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETHIGHCONTRAST, info.cbSize, &info, 0))
            throw new DriverException($"the contrast theme cannot be read: {Marshal.GetLastPInvokeErrorMessage()}");
        return $"{(uint)info.dwFlags}|{info.lpszDefaultScheme}";
    }

    private static unsafe void WriteContrast(string value)
    {
        string current = ReadContrast();
        uint flags;
        string scheme;
        if (value is "on" or "off")
        {
            flags = uint.Parse(current[..current.IndexOf('|')]);
            flags = value == "on" ? flags | (uint)HIGHCONTRASTW_FLAGS.HCF_HIGHCONTRASTON : flags & ~(uint)HIGHCONTRASTW_FLAGS.HCF_HIGHCONTRASTON;
            scheme = value == "on" ? "High Contrast Black" : current[(current.IndexOf('|') + 1)..];
        }
        else
        {
            flags = uint.Parse(value[..value.IndexOf('|')]);
            scheme = value[(value.IndexOf('|') + 1)..];
        }
        fixed (char* name = scheme)
        {
            var info = new HIGHCONTRASTW { cbSize = (uint)sizeof(HIGHCONTRASTW), dwFlags = (HIGHCONTRASTW_FLAGS)flags, lpszDefaultScheme = name };
            if (!PInvoke.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_SETHIGHCONTRAST, info.cbSize, &info,
                SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS.SPIF_SENDCHANGE)) // not kept in the profile: the next sign-in has the user's setting in any case
                throw new DriverException($"the contrast theme cannot be set: {Marshal.GetLastPInvokeErrorMessage()}");
        }
    }
}
