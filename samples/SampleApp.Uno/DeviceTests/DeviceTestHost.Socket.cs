#if KUMIKO_DEVICE_TESTS && !BROWSERWASM
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SampleApp.Uno.DeviceTests;

/// <summary>
/// On the other heads the driver connects to a port of this machine (through adb on Android), and sends a command per line. The
/// port comes from KUMIKO_DEVICE_TEST_PORT, or is 47811.
/// </summary>
internal static partial class DeviceTestHost
{
    static partial void StartTransport(Window window)
    {
        int port = int.TryParse(Environment.GetEnvironmentVariable("KUMIKO_DEVICE_TEST_PORT"), out int p) ? p : 47811;
        var queue = window.DispatcherQueue;
        var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        Console.WriteLine($"[DeviceTests] listening on {port}");
        _ = Task.Run(async () =>
        {
            while (true)
            {
                var client = await listener.AcceptTcpClientAsync();
                _ = Task.Run(() => ServeAsync(client, queue));
            }
        });
    }

    private static async Task ServeAsync(TcpClient client, Microsoft.UI.Dispatching.DispatcherQueue queue)
    {
        using (client)
        {
            using var reader = new StreamReader(client.GetStream(), new UTF8Encoding(false));
            using var writer = new StreamWriter(client.GetStream(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            while (await reader.ReadLineAsync() is { } line)
            {
                var done = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                if (!queue.TryEnqueue(() => done.SetResult(Execute(line)))) break;
                await writer.WriteLineAsync(await done.Task);
            }
        }
    }
}
#endif
