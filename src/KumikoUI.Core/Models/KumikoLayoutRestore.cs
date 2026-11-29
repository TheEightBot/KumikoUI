using System.Runtime.CompilerServices;

namespace KumikoUI.Core.Models;

/// <summary>
/// Helpers that put selection and scroll back from a saved layout: they need the current view, so while a background
/// rebuild is pending they wait for it, and they find items by the keys the app named them with.
/// </summary>
internal static class KumikoLayoutRestore
{
    public const string SelectionSlot = "selection";
    public const string ScrollSlot = "scroll";

    private static readonly ConditionalWeakTable<KumikoSource, PendingRestore> Pending = new();
    private static int _warnedNoSelector;

    /// <summary>
    /// Run <paramref name="action"/> now when <paramref name="source"/>'s view is current, otherwise when the background
    /// rebuild under way has published it. A newer call for the same <paramref name="slot"/> replaces an older one that
    /// has not run.
    /// </summary>
    public static void WhenViewCurrent(KumikoSource source, string slot, Action action)
    {
        if (!source.IsViewUpdatePending)
        {
            if (Pending.TryGetValue(source, out var stale)) stale.Remove(slot);
            action();
            return;
        }
        Pending.GetValue(source, s => new PendingRestore(s)).Set(slot, action);
    }

    /// <summary>One trace warning, ever, that a part was skipped for want of an item key selector.</summary>
    public static void WarnNoItemKeySelector(KumikoLayoutParts part)
    {
        if (Interlocked.Exchange(ref _warnedNoSelector, 1) != 0) return;
        System.Diagnostics.Trace.TraceWarning(
            $"KumikoLayoutState: the {part} part was skipped because KumikoLayoutCaptureOptions.ItemKeySelector is not set.");
    }

    /// <summary>
    /// The items of <paramref name="source"/> that <paramref name="selector"/> names with one of <paramref name="keys"/>,
    /// by key. Stops scanning once every key is found; a key no item has is missing from the result.
    /// </summary>
    public static Dictionary<string, object> FindItems(KumikoSource source, Func<object, string?> selector, HashSet<string> keys)
    {
        var found = new Dictionary<string, object>(StringComparer.Ordinal);
        if (keys.Count == 0) return found;
        var items = source.SourceItems;
        for (int i = 0; i < items.Count && found.Count < keys.Count; i++)
        {
            var item = items[i];
            if (item == null) continue;
            string? key = selector(item);
            if (key != null && keys.Contains(key)) found.TryAdd(key, item);
        }
        return found;
    }

    private sealed class PendingRestore
    {
        private readonly KumikoSource _source;
        private readonly Dictionary<string, Action> _actions = new();
        private bool _subscribed;

        public PendingRestore(KumikoSource source) => _source = source;

        public void Set(string slot, Action action)
        {
            _actions[slot] = action;
            if (_subscribed) return;
            _subscribed = true;
            _source.ViewUpdatePendingChanged += OnPendingChanged;
        }

        public void Remove(string slot) => _actions.Remove(slot);

        private void OnPendingChanged(object? sender, EventArgs e)
        {
            if (_source.IsViewUpdatePending) return;
            _source.ViewUpdatePendingChanged -= OnPendingChanged;
            _subscribed = false;

            // Selection first: scrolling may move the rows the selection is shown on.
            _actions.Remove(SelectionSlot, out var selection);
            _actions.Remove(ScrollSlot, out var scroll);
            _actions.Clear();
            selection?.Invoke();
            scroll?.Invoke();
        }
    }
}
