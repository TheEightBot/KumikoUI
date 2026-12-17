#if KUMIKO_DEVICE_TESTS && __IOS__
using System.Text.Json.Nodes;
using Foundation;
using UIKit;

namespace SampleApp.Uno.DeviceTests;

/// <summary>What XCUITest cannot do from outside an iOS app: composing text, as UIKit's own keyboards send it to the view that edits.</summary>
internal static partial class DeviceTestHost
{
    static partial void ExecuteNative(string command, JsonObject args, ref JsonNode? result)
    {
        if (command != "ios.compose") return;
        var input = UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>().SelectMany(s => s.Windows)
            .Select(FindTextInput).FirstOrDefault(v => v is not null) ?? throw new InvalidOperationException("no view has the keyboard");
        string text = Text(args, "text");
        input.SetMarkedText(text, new NSRange(text.Length, 0));
        if (Text(args, "kind") == "commit") input.UnmarkText(); // the marked text stays, as after the confirm key of a Japanese keyboard
        result = true;
    }

    static partial void NativeShift(ref string? pressed)
    {
        var keyboard = GameController.GCKeyboard.CoalescedKeyboard?.KeyboardInput;
        pressed = keyboard is null ? "no keyboard" : (keyboard.GetButton(GameController.GCKeyCode.LeftShift)?.IsPressed == true || keyboard.GetButton(GameController.GCKeyCode.RightShift)?.IsPressed == true).ToString();
    }

    private static IUITextInput? FindTextInput(UIView view) =>
        view.IsFirstResponder ? view as IUITextInput : view.Subviews.Select(FindTextInput).FirstOrDefault(v => v is not null);
}
#endif
