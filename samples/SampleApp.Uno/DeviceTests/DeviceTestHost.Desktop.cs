#if KUMIKO_DEVICE_TESTS && DESKTOP
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Windows.UI.Input.Preview.Injection;

namespace SampleApp.Uno.DeviceTests;

/// <summary>
/// The macOS desktop head: commands that start with <c>mac.</c> go to the library the driver loads into the app
/// (eng/device-tests/uno/desktop/hooks.m), which acts as AppKit would. Touch goes through Uno's input injector, because AppKit
/// has no touch screen.
/// </summary>
internal static partial class DeviceTestHost
{
    private static InputInjector? s_injector;
    private static nint s_hooks;
    private static long s_lastTouch;

    static partial void ExecuteNative(string command, JsonObject args, ref JsonNode? result)
    {
        if (command == "touch")
        {
            s_injector ??= InputInjector.TryCreate() ?? throw new InvalidOperationException("no input injector");
            // An injected touch takes the time of the last one plus this offset: without it a fling has no speed
            long now = Environment.TickCount64;
            uint elapsed = s_lastTouch == 0 ? 0 : (uint)Math.Min(now - s_lastTouch, 60_000);
            s_lastTouch = now;
            s_injector.InjectTouchInput([.. args["points"]!.AsArray().Select((p, i) => new InjectedInputTouchInfo
            {
                PointerInfo = new InjectedInputPointerInfo
                {
                    PointerId = (uint)(int)p!["id"]!,
                    TimeOffsetInMilliseconds = i == 0 ? elapsed : 0,
                    PixelLocation = new InjectedInputPoint { PositionX = (int)p["x"]!, PositionY = (int)p["y"]! },
                    PointerOptions = (string)p["phase"]! switch
                    {
                        "down" => InjectedInputPointerOptions.New | InjectedInputPointerOptions.FirstButton | InjectedInputPointerOptions.PointerDown | InjectedInputPointerOptions.InContact | InjectedInputPointerOptions.InRange,
                        "move" => InjectedInputPointerOptions.Update | InjectedInputPointerOptions.FirstButton | InjectedInputPointerOptions.InContact | InjectedInputPointerOptions.InRange,
                        _ => InjectedInputPointerOptions.PointerUp | InjectedInputPointerOptions.FirstButton,
                    },
                },
            })]);
            result = true;
            return;
        }
        if (!command.StartsWith("mac.", StringComparison.Ordinal)) return;
        if (s_hooks == 0) s_hooks = NativeLibrary.Load(Environment.GetEnvironmentVariable("KUMIKO_DEVICE_TEST_HOOKS") ?? throw new InvalidOperationException("the hooks are not loaded"));
        unsafe
        {
            var run = (delegate* unmanaged<byte*, byte*>)NativeLibrary.GetExport(s_hooks, "dt_command");
            byte[] json = System.Text.Encoding.UTF8.GetBytes(args.ToJsonString() + "\0");
            byte* answer;
            fixed (byte* p = json) answer = run(p);
            if (answer is null) return;
            result = JsonNode.Parse(Marshal.PtrToStringUTF8((nint)answer)!)![0]!.DeepClone();
            NativeMemory.Free(answer);
        }
    }
}
#endif
