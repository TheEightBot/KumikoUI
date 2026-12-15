using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json.Nodes;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.Storage.Xps;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KumikoDriver;

/// <summary>The window of the app under test. Input goes only there, and a screenshot shows only it.</summary>
internal static class AppWindow
{
    private static int s_pid;

    public static HWND Handle { get; private set; }

    /// <summary>Finds the main window of a process this run started. False while there is none.</summary>
    public static unsafe bool Attach(int pid)
    {
        if (!Processes.IsOurs(pid)) throw new DriverException($"process {pid} was not started by this run");
        s_pid = pid;
        HWND found = default;
        long largest = 0;
        PInvoke.EnumWindows((window, _) =>
        {
            uint owner = 0;
            PInvoke.GetWindowThreadProcessId(window, &owner);
            if (owner == pid && PInvoke.IsWindowVisible(window) && PInvoke.GetWindowRect(window, out var r) && (long)r.Width * r.Height > largest)
            {
                largest = (long)r.Width * r.Height;
                found = window;
            }
            return true;
        }, 0);
        Handle = found;
        return largest > 40_000;
    }

    public static bool IsInFront
    {
        get
        {
            var front = PInvoke.GetForegroundWindow();
            return !front.IsNull && Owner(front) == s_pid;
        }
    }

    public static unsafe int Owner(HWND window)
    {
        uint pid = 0;
        PInvoke.GetWindowThreadProcessId(window, &pid);
        return (int)pid;
    }

    /// <summary>Brings the window to the front. Windows allows that while nobody has typed anywhere else for a while.</summary>
    public static bool ToFront()
    {
        if (IsInFront) return true;
        if (PInvoke.IsIconic(Handle)) PInvoke.ShowWindow(Handle, SHOW_WINDOW_CMD.SW_RESTORE);
        PInvoke.SetForegroundWindow(Handle);
        for (int i = 0; i < 50 && !IsInFront; i++) Thread.Sleep(10);
        return IsInFront;
    }

    /// <summary>Gives the window a client area of this size, in DIPs, near the top left corner of the screen.</summary>
    public static void Resize(double width, double height)
    {
        PInvoke.ShowWindow(Handle, SHOW_WINDOW_CMD.SW_SHOWNORMAL);
        double scale = PInvoke.GetDpiForWindow(Handle) / 96.0;
        for (int i = 0; i < 3; i++) // the frame's size is known only from the difference
        {
            PInvoke.GetWindowRect(Handle, out var outer);
            PInvoke.GetClientRect(Handle, out var inner);
            int dx = (int)Math.Round(width * scale) - inner.Width, dy = (int)Math.Round(height * scale) - inner.Height;
            if (dx == 0 && dy == 0 && i > 0) break;
            PInvoke.SetWindowPos(Handle, default, 40, 40, outer.Width + dx, outer.Height + dy, SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        }
    }

    public static System.Drawing.Point Origin
    {
        get
        {
            var point = default(System.Drawing.Point);
            PInvoke.ClientToScreen(Handle, ref point);
            return point;
        }
    }

    public static JsonObject Describe()
    {
        PInvoke.GetClientRect(Handle, out var client);
        var origin = Origin;
        return new JsonObject
        {
            ["x"] = origin.X, ["y"] = origin.Y, ["width"] = client.Width, ["height"] = client.Height,
            ["scale"] = PInvoke.GetDpiForWindow(Handle) / 96.0, ["front"] = IsInFront, ["title"] = Title(Handle),
        };
    }

    public static unsafe string Title(HWND window)
    {
        Span<char> text = stackalloc char[256];
        int length = PInvoke.GetWindowText(window, text);
        return new string(text[..length]);
    }

    /// <summary>The client area, as the window itself draws it, as a PNG. Nothing in front of it or around it is in the picture.</summary>
    public static unsafe void Screenshot(string path)
    {
        PInvoke.GetClientRect(Handle, out var client);
        int width = client.Width, height = client.Height;
        var screen = PInvoke.GetDC(default);
        var memory = PInvoke.CreateCompatibleDC(screen);
        var bitmap = PInvoke.CreateCompatibleBitmap(screen, width, height);
        byte[] pixels = new byte[width * height * 4];
        try
        {
            var before = PInvoke.SelectObject(memory, (HGDIOBJ)bitmap.Value);
            // 2 is PW_RENDERFULLCONTENT: also what DirectX draws
            if (!PInvoke.PrintWindow(Handle, memory, PRINT_WINDOW_FLAGS.PW_CLIENTONLY | (PRINT_WINDOW_FLAGS)2)) throw new DriverException("the window cannot be captured");
            PInvoke.SelectObject(memory, before);
            var info = new BITMAPINFO();
            info.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
            info.bmiHeader.biWidth = width;
            info.bmiHeader.biHeight = -height;
            info.bmiHeader.biPlanes = 1;
            info.bmiHeader.biBitCount = 32;
            fixed (byte* p = pixels) PInvoke.GetDIBits(memory, bitmap, 0, (uint)height, p, &info, DIB_USAGE.DIB_RGB_COLORS);
        }
        finally
        {
            PInvoke.DeleteObject((HGDIOBJ)bitmap.Value);
            PInvoke.DeleteDC(memory);
            _ = PInvoke.ReleaseDC(default, screen);
        }
        using var file = File.Create(path);
        WritePng(file, pixels, width, height);
    }

    private static void WritePng(Stream file, byte[] bgra, int width, int height)
    {
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10]);
        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8; // bits
        header[9] = 2; // RGB
        Chunk("IHDR"u8, header);
        using var data = new MemoryStream();
        using (var zip = new ZLibStream(data, CompressionLevel.Fastest, leaveOpen: true))
        {
            byte[] row = new byte[1 + width * 3];
            for (int y = 0, i = 0; y < height; y++)
            {
                for (int x = 0, o = 1; x < width; x++, i += 4)
                {
                    row[o++] = bgra[i + 2];
                    row[o++] = bgra[i + 1];
                    row[o++] = bgra[i];
                }
                zip.Write(row);
            }
        }
        Chunk("IDAT"u8, data.ToArray());
        Chunk("IEND"u8, []);

        void Chunk(ReadOnlySpan<byte> type, byte[] content)
        {
            byte[] chunk = new byte[content.Length + 12];
            BinaryPrimitives.WriteInt32BigEndian(chunk, content.Length);
            type.CopyTo(chunk.AsSpan(4));
            content.CopyTo(chunk, 8);
            BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(content.Length + 8), Crc(chunk.AsSpan(4, content.Length + 4)));
            file.Write(chunk);
        }
    }

    private static uint Crc(ReadOnlySpan<byte> data)
    {
        uint crc = uint.MaxValue;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1;
        }
        return ~crc;
    }
}
