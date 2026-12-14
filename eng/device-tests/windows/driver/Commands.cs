using System.Text.Json.Nodes;

namespace KumikoDriver;

internal static class Commands
{
    public static JsonNode? Run(string command, JsonObject request) => command switch
    {
        "ping" => true,
        "start" => Processes.Start(request),
        "activate" => Processes.Activate((string)request["app"]!, (string?)request["args"] ?? ""),
        "poll" => Processes.Poll((int)request["pid"]!),
        "stop" => Stop(request),
        "stop-all" => Do(Processes.StopAll),
        "machine" => Desktop.Machine(),
        "attach" => AppWindow.Attach((int)request["pid"]!),
        "window" => AppWindow.Describe(),
        "front" => AppWindow.ToFront(),
        "resize" => Do(() => AppWindow.Resize((double)request["width"]!, (double)request["height"]!)),
        "screenshot" => Do(() => AppWindow.Screenshot((string)request["path"]!)),
        "begin" => Do(Input.Begin),
        "move" => Do(() => Input.MouseMove((double)request["x"]!, (double)request["y"]!)),
        "button" => Do(() => Input.MouseButton((bool?)request["right"] ?? false, (bool)request["down"]!)),
        "wheel" => Do(() => Input.Wheel((int)request["delta"]!, (bool?)request["horizontal"] ?? false)),
        "key" => Do(() => Input.Press((string)request["key"]!, Strings(request["modifiers"]))),
        "key-down" => Do(() => Input.KeyDown((string)request["key"]!)),
        "key-up" => Do(() => Input.KeyUp((string)request["key"]!)),
        "type" => Do(() => Input.Type((string)request["text"]!)),
        "touch" => Do(() => Input.Touch([.. request["points"]!.AsArray().Select(p => ((double)p![0]!, (double)p[1]!))], (string)request["phase"]!)),
        "gesture" => Do(() => Input.Gesture(request["fingers"]!.AsArray())),
        "release" => Do(Input.ReleaseAll),
        "cursor" => Input.Cursor(),
        "tree" => Uia.Tree((string?)request["inside"]),
        "focused" => Uia.Focused(),
        "at" => Uia.At((double)request["x"]!, (double)request["y"]!),
        "act" => Uia.Act((string)request["id"]!, (string)request["action"]!, (string?)request["text"], request),
        "listen" => Do(() => Uia.Listen((string)request["to"]!)),
        "events" => Uia.Events((bool?)request["clear"] ?? false),
        "settings" => Settings.All(),
        "set" => Do(() => Settings.Set((string)request["name"]!, (string)request["value"]!)),
        "restore" => Do(() => Settings.Restore((string)request["name"]!)),
        "restore-all" => Do(Settings.RestoreAll),
        "line" => Network.Line((int)request["port"]!, (string)request["text"]!, (int?)request["timeout"] ?? 30),
        "http" => Network.Http(request),
        _ => throw new DriverException($"no command '{command}'"),
    };

    private static string[] Strings(JsonNode? list) => [.. (list?.AsArray() ?? []).Select(s => (string)s!)];

    private static JsonNode Do(Action action)
    {
        action();
        return true;
    }

    private static JsonNode Stop(JsonObject request)
    {
        Processes.Stop((int)request["pid"]!);
        return true;
    }
}
