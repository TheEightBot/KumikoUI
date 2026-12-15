using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

namespace KumikoDriver;

/// <summary>Passes the test run's questions on to the app's own end of the tests, which listens on this machine only.</summary>
internal static class Network
{
    private static readonly HttpClient s_http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private static TcpClient? s_client;
    private static StreamReader? s_reader;
    private static int s_port;

    /// <summary>The Uno sample: a line of JSON there, a line back.</summary>
    public static string Line(int port, string text, int timeout)
    {
        if (s_client is null || s_port != port)
        {
            Drop();
            var client = new TcpClient();
            try { client.Connect("127.0.0.1", port); }
            catch (SocketException ex)
            {
                client.Dispose();
                throw new DriverException($"the app does not listen on port {port}: {ex.SocketErrorCode}");
            }
            (s_client, s_port, s_reader) = (client, port, new StreamReader(client.GetStream(), new UTF8Encoding(false)));
        }
        try
        {
            s_client.ReceiveTimeout = timeout * 1000;
            s_client.GetStream().Write(Encoding.UTF8.GetBytes(text + "\n"));
            return s_reader!.ReadLine() ?? throw new IOException("the app closed the connection");
        }
        catch (IOException ex)
        {
            Drop();
            throw new DriverException($"the app does not answer: {ex.Message}");
        }
    }

    private static void Drop()
    {
        s_client?.Dispose();
        s_client = null;
    }

    /// <summary>The MAUI sample: its DevFlow agent.</summary>
    public static JsonObject Http(JsonObject request)
    {
        using var message = new HttpRequestMessage(new HttpMethod((string)request["method"]!), $"http://127.0.0.1:{(int)request["port"]!}{(string)request["path"]!}");
        if ((string?)request["body"] is { } body) message.Content = new StringContent(body, Encoding.UTF8, "application/json");
        foreach (var (name, value) in request["headers"]?.AsObject() ?? [])
            if (!name.Equals("content-type", StringComparison.OrdinalIgnoreCase)) message.Headers.TryAddWithoutValidation(name, (string?)value);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds((double?)request["seconds"] ?? 60));
        try
        {
            using var answer = s_http.Send(message, HttpCompletionOption.ResponseContentRead, limit.Token);
            using var reader = new StreamReader(answer.Content.ReadAsStream(limit.Token), Encoding.UTF8);
            return new JsonObject { ["status"] = (int)answer.StatusCode, ["body"] = reader.ReadToEnd() };
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException)
        {
            throw new DriverException($"the app does not answer: {ex.Message}");
        }
    }
}
