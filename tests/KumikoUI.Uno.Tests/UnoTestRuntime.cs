using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// Lets tests create Uno <c>DependencyObject</c>s without a running Uno app. Creating one asks for the current
/// <c>DispatcherQueue</c>, which asks the <c>NativeDispatcher</c> for thread access; this makes it report
/// thread access on every thread, and keeps what is posted for <see cref="RunPosted"/>.
/// </summary>
internal static class UnoTestRuntime
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var type = Type.GetType("Uno.UI.Dispatching.NativeDispatcher, Uno.UI.Dispatching");
        if (type is null) return;

        const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        try
        {
            RuntimeHelpers.RunClassConstructor(type.TypeHandle);

            type.GetField("HasThreadAccessOverride", Static)?.SetValue(null, new Func<bool>(() => true));

            // The delegate's second argument is an internal enum of Uno
            if (type.GetField("DispatchOverride", Static) is { } dispatch)
                dispatch.SetValue(null, typeof(UnoTestRuntime).GetMethod(nameof(Post))!
                    .MakeGenericMethod(dispatch.FieldType.GetGenericArguments()[1]).CreateDelegate(dispatch.FieldType));
        }
        catch (Exception ex) when (ex is MissingMethodException or TargetInvocationException or FieldAccessException)
        {
            // A different Uno version: DependencyObject tests will fail loudly instead.
        }
    }

    private static readonly ConcurrentQueue<Action> s_posted = new();

    /// <summary>Runs what was posted to the dispatcher, which has no thread to run on in a test.</summary>
    internal static void RunPosted()
    {
        while (s_posted.TryDequeue(out var action)) action();
    }

    public static void Post<TPriority>(Action action, TPriority priority) => s_posted.Enqueue(action);
}
