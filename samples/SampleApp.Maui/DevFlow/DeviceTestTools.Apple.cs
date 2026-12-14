#if IOS || MACCATALYST
using System.Runtime.InteropServices;
using System.Text.Json;
using CoreGraphics;
using Foundation;
using KumikoUI.Maui;
using ObjCRuntime;
using UIKit;
using HttpRequest = Microsoft.Maui.DevFlow.Agent.Core.HttpRequest;

namespace SampleApp.Maui;

internal static partial class DeviceTestTools
{
	/// <summary>The grid's top-left corner in screen points.</summary>
	private static (double X, double Y, double Density) ScreenOrigin(KumikoDataGrid grid)
	{
		if (grid.Handler?.PlatformView is not UIView { Window: { } window } view) return (0, 0, 0);
		var point = window.ConvertPointToWindow(view.ConvertPointToView(CGPoint.Empty, window), null);
		return (point.X, point.Y, 1);
	}

	private static bool IsWindowVisible(KumikoDataGrid grid) => grid.Handler?.PlatformView is UIView { Window.Hidden: false };

	/// <summary>
	/// Reads the grid's elements through UIKit's own accessibility protocol, as VoiceOver does, or sends one of them what
	/// VoiceOver sends. Body: nothing, or <c>index</c> and <c>action</c> (activate, escape, scroll-down, scroll-up, focus,
	/// custom with <c>name</c>), or <c>compose</c>/<c>commit</c> with <c>text</c> for the text input protocol.
	/// </summary>
	private static object Native(JsonElement body, HttpRequest request)
	{
		var grid = Page.Grid;
		if (grid.Handler?.PlatformView is not UIView root) throw new InvalidOperationException("the grid has no native view");
		if (body.TryGetProperty("compose", out var marked))
		{
			var input = TextInput(root);
			input.SetMarkedText(marked.GetString()!, new NSRange(marked.GetString()!.Length, 0));
			return new { };
		}
		if (body.TryGetProperty("commit", out var committed))
		{
			TextInput(root).InsertText(committed.GetString()!);
			return new { };
		}

		var elements = new List<NSObject>();
		Collect(root, elements, 0);
		if (body.TryGetProperty("index", out var index))
			return new { done = Perform(elements[index.GetInt32()], body.GetProperty("action").GetString()!, body) };
		return new { gridIsElement = root.IsAccessibilityElement, elements = elements.Select(Describe).ToArray() };
	}

	private static IUITextInput TextInput(UIView root)
	{
		// The grid's hidden input view is in the grid's window, and first responder while a cell is edited
		return Find(root.Window!) ?? throw new InvalidOperationException("no text input view is first responder");

		static IUITextInput? Find(UIView view)
		{
			if (view.IsFirstResponder && view is IUITextInput input) return input;
			foreach (var child in view.Subviews)
				if (Find(child) is { } found) return found;
			return null;
		}
	}

	private static void Collect(NSObject item, List<NSObject> found, int depth)
	{
		if (depth > 20) return;
		if (Bool(item, "isAccessibilityElement")) { found.Add(item); return; }
		if (item is UIView { Hidden: true }) return;
		if (item.ValueForKey(new NSString("accessibilityElements")) is NSArray { Count: > 0 } elements)
		{
			for (nuint i = 0; i < elements.Count; i++) Collect(elements.GetItem<NSObject>(i), found, depth + 1);
			return;
		}
		long count = item is UIView ? 0 : Long(item, "accessibilityElementCount");
		for (nint i = 0; i < count && i < 2000; i++)
			if (Runtime.GetNSObject(Send(item.Handle, Selector.GetHandle("accessibilityElementAtIndex:"), i)) is { } child) Collect(child, found, depth + 1);
		if (item is UIView view)
			foreach (var child in view.Subviews) Collect(child, found, depth + 1);
	}

	private static object Describe(NSObject item)
	{
		var frame = ((NSValue)item.ValueForKey(new NSString("accessibilityFrame"))).CGRectValue;
		return new
		{
			label = Text(item, "accessibilityLabel"),
			value = Text(item, "accessibilityValue"),
			hint = Text(item, "accessibilityHint"),
			traits = ((NSNumber)item.ValueForKey(new NSString("accessibilityTraits"))).UInt64Value,
			actions = item.ValueForKey(new NSString("accessibilityCustomActions")) is NSArray actions
				? NSArray.FromArray<UIAccessibilityCustomAction>(actions).Select(a => a.Name).ToArray() : [],
			identity = item.Handle.Handle.ToString(),
			x = frame.X, y = frame.Y, width = frame.Width, height = frame.Height,
		};
	}

	private static bool Perform(NSObject item, string action, JsonElement body)
	{
		switch (action)
		{
			case "activate": return SendBool(item.Handle, Selector.GetHandle("accessibilityActivate"));
			case "escape": return SendBool(item.Handle, Selector.GetHandle("accessibilityPerformEscape"));
			case "scroll-down": return SendBool(item.Handle, Selector.GetHandle("accessibilityScroll:"), (nint)(long)UIAccessibilityScrollDirection.Down);
			case "scroll-up": return SendBool(item.Handle, Selector.GetHandle("accessibilityScroll:"), (nint)(long)UIAccessibilityScrollDirection.Up);
			case "focus": Send(item.Handle, Selector.GetHandle("accessibilityElementDidBecomeFocused")); return true;
			case "custom":
				string name = body.GetProperty("name").GetString()!;
				var custom = NSArray.FromArray<UIAccessibilityCustomAction>((NSArray)item.ValueForKey(new NSString("accessibilityCustomActions"))).First(a => a.Name == name);
				return custom.ActionHandler!(custom);
			default: throw new ArgumentException($"no action '{action}'");
		}
	}

	private static string? Text(NSObject item, string key) => item.ValueForKey(new NSString(key))?.ToString();

	private static bool Bool(NSObject item, string selector) => SendBool(item.Handle, Selector.GetHandle(selector));

	private static long Long(NSObject item, string selector) => Send(item.Handle, Selector.GetHandle(selector));

	[DllImport(Constants.ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
	private static extern IntPtr Send(IntPtr receiver, IntPtr selector);

	[DllImport(Constants.ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
	private static extern IntPtr Send(IntPtr receiver, IntPtr selector, nint argument);

	[DllImport(Constants.ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
	[return: MarshalAs(UnmanagedType.I1)]
	private static extern bool SendBool(IntPtr receiver, IntPtr selector);

	[DllImport(Constants.ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
	[return: MarshalAs(UnmanagedType.I1)]
	private static extern bool SendBool(IntPtr receiver, IntPtr selector, nint argument);
}
#endif
