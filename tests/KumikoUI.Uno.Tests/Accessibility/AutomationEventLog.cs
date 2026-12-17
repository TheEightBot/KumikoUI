using System.Reflection;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;

namespace KumikoUI.Uno.Tests.Accessibility;

/// <summary>
/// Stands in for a head's accessibility bridge: says whether a client listens and records the events peers raise. Uno's listener
/// interface is internal, so it is implemented by a proxy.
/// </summary>
public class AutomationEventLog : DispatchProxy
{
    private static readonly PropertyInfo s_listener = typeof(AutomationPeer).GetProperty(
        "TestAutomationPeerListener", BindingFlags.Static | BindingFlags.NonPublic)!;

    public bool IsListening { get; set; } = true;

    public List<(AutomationPeer Peer, AutomationEvents Event)> Events { get; } = [];

    public List<(AutomationPeer Peer, AutomationProperty Property, object? Old, object? New)> Properties { get; } = [];

    public List<string> Notifications { get; } = [];

    public int StructureChanges { get; private set; }

    public static AutomationEventLog Install()
    {
        object log = Create(s_listener.PropertyType, typeof(AutomationEventLog));
        s_listener.SetValue(null, log);
        return (AutomationEventLog)log;
    }

    public static void Uninstall() => s_listener.SetValue(null, null);

    public void Clear()
    {
        Events.Clear();
        Properties.Clear();
        Notifications.Clear();
        StructureChanges = 0;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        switch (targetMethod!.Name)
        {
            case "ListenerExistsHelper":
                return IsListening;
            case "NotifyAutomationEvent" or "OnAutomationEvent":
                Events.Add(((AutomationPeer)args![0]!, (AutomationEvents)args[1]!));
                break;
            case "NotifyPropertyChangedEvent":
                Properties.Add(((AutomationPeer)args![0]!, (AutomationProperty)args[1]!, args[2], args[3]));
                break;
            case "NotifyStructureChangedEvent":
                StructureChanges++;
                break;
            case "NotifyNotificationEvent":
                Notifications.Add((string)args![3]!);
                break;
        }
        return null;
    }
}
