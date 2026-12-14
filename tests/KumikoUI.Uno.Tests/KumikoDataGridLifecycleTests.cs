using System.Reflection;
using System.Reflection.Emit;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// What the Uno grid connects when it loads and lets go of when it unloads. The control cannot be created without a
/// running app, so the subscription is tested on its own and the two handlers by the methods they call.
/// </summary>
public class KumikoDataGridLifecycleTests
{
    // Uno's FrameworkElement has handlers of the same names
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private int _subscribed, _subscriptions;

    private ElementThemeSubscription Create() => new(() => { _subscribed++; _subscriptions++; }, () => _subscribed--);

    [Fact]
    public void ElementTheme_IsFollowedOnce_WhileAttachedAndWanted()
    {
        var theme = Create();
        theme.Attach();
        Assert.Equal(0, _subscribed); // not following

        theme.Follow = true;
        theme.Attach(); // the constructor attaches, then Loaded does
        theme.Follow = true;
        Assert.Equal((1, 1), (_subscribed, _subscriptions));

        theme.Follow = false;
        Assert.Equal(0, _subscribed);
    }

    [Fact]
    public void ElementTheme_IsDroppedOnUnload_AndTakenUpOnceOnReload()
    {
        var theme = Create();
        theme.Follow = true;
        theme.Attach();

        theme.Detach();
        theme.Detach();
        Assert.Equal(0, _subscribed);
        theme.Follow = false; // set while unloaded: still nothing to listen to
        theme.Follow = true;
        Assert.Equal(0, _subscribed);

        theme.Attach();
        theme.Attach();
        Assert.Equal((1, 2), (_subscribed, _subscriptions));
    }

    /// <summary>Guards the calls themselves: a merge once dropped the theming ones.</summary>
    [Theory]
    [InlineData("OnLoaded", "ConnectTheming", "SyncReducedMotion", "ConnectSystemAccessibility", "ConnectImages", "ReconnectLoadMore", "ReconnectBusy",
        "ResubscribeObservedCollections", "AttachLayoutAutoSave", "AttachInputHandlers", "Attach")]
    [InlineData("OnUnloaded", "DisconnectTheming", "DisconnectImages", "DisconnectLoadMore", "DisconnectBusy",
        "UnsubscribeObservedCollections", "DetachLayoutAutoSave", "DetachInputHandlers", "Detach", "Dispose")]
    public void TheHandler_Calls(string handler, params string[] expected)
    {
        var called = Calls(typeof(KumikoDataGrid).GetMethod(handler, Own)!);
        Assert.Empty(expected.Except(called));
    }

    [Fact]
    public void Unloading_DetachesEverythingLoadingAttaches()
    {
        static IEnumerable<string?> Types(string handler, string name) =>
            Methods(typeof(KumikoDataGrid).GetMethod(handler, Own)!)
                .Where(m => m.Name == name).Select(m => m.DeclaringType!.Name);

        var detached = Types("OnUnloaded", "Detach").ToList();
        Assert.Contains("SystemAccessibilityFollower", detached);
        Assert.Contains("KumikoControlHost", detached);
        Assert.Contains("KumikoSource", detached);
        Assert.Empty(Types("OnLoaded", "Attach").Except(detached));
    }

    private static IEnumerable<string> Calls(MethodInfo method) => Methods(method).Select(m => m.Name);

    private static IEnumerable<MethodBase> Methods(MethodInfo method)
    {
        byte[] il = method.GetMethodBody()!.GetILAsByteArray()!;
        for (int i = 0; i + 4 < il.Length; i++)
        {
            if (il[i] != OpCodes.Call.Value && il[i] != OpCodes.Callvirt.Value) continue;
            MethodBase? target = null;
            try { target = method.Module.ResolveMethod(BitConverter.ToInt32(il, i + 1)); }
            catch (ArgumentException) { } // not an instruction, but a byte of an operand
            if (target != null) yield return target;
        }
    }
}
