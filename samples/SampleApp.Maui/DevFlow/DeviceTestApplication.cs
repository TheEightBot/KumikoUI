#if IOS || MACCATALYST
using Foundation;
using ObjCRuntime;
using UIKit;

namespace SampleApp.Maui;

/// <summary>
/// The application object of the builds that have the DevFlow agent: the end of the responder chain, where the keys arrive
/// that nothing before it took. It logs them for the device tests, and has a shortcut of its own, as an app would.
/// </summary>
[Register("KumikoDeviceTestApplication")]
public sealed class DeviceTestApplication : UIApplication
{
	private UIKeyCommand[]? _keyCommands;

	/// <summary>Creates the object, as UIKit does at the start, and follows the software keyboard.</summary>
	public DeviceTestApplication()
	{
		UIKeyboard.Notifications.ObserveWillShow((_, e) => DeviceTestPage.Current?.Log("KeyboardShows", $"{e.FrameEnd.Height:0}"));
		UIKeyboard.Notifications.ObserveWillHide((_, _) => DeviceTestPage.Current?.Log("KeyboardHides", ""));
	}

	/// <inheritdoc/>
	public override UIKeyCommand[] KeyCommands =>
		_keyCommands ??= [UIKeyCommand.Create(new NSString("8"), UIKeyModifierFlags.Command, new Selector("kumikoAppShortcut:"))];

	/// <summary>Logs the shortcut.</summary>
	[Export("kumikoAppShortcut:")]
	public void AppShortcut(UIKeyCommand command) => DeviceTestPage.Current?.Log("AppShortcut", $"Command+{command.Input}");

	/// <inheritdoc/>
	public override void PressesBegan(NSSet<UIPress> presses, UIPressesEvent evt)
	{
		foreach (var press in presses)
			if (press.Key is { } key) DeviceTestPage.Current?.Log("AppKey", $"{key.KeyCode}");
		base.PressesBegan(presses, evt);
	}
}
#endif
