namespace KumikoUI.Core.Models;

/// <summary>
/// Where a grid keeps its saved layout when <c>LayoutStateKey</c> is set (#411): a small key-value store of JSON texts
/// written by <see cref="KumikoLayoutState.ToJson"/>. Both hosts have a default store (MAUI <c>Preferences</c>, Uno
/// <c>ApplicationData</c> settings or a file); set <c>LayoutStateStore</c> to use a database, a file of your own or a
/// server.
/// </summary>
/// <remarks>
/// The grid calls both methods on the UI thread and never waits for them, so a slow store does not stall the grid; make
/// them genuinely asynchronous (or fast) rather than blocking. An exception, also a canceled task, is caught and reported
/// through <c>LayoutStateError</c>; the grid then keeps its own layout.
/// </remarks>
public interface IKumikoLayoutStore
{
    /// <summary>Reads the layout saved under <paramref name="key"/>.</summary>
    /// <param name="key">The grid's <c>LayoutStateKey</c>.</param>
    /// <param name="cancellationToken">Canceled when the key changes or the grid unloads before the load finished.</param>
    /// <returns>The JSON text, or null (or an empty text) when nothing was saved under the key.</returns>
    ValueTask<string?> LoadAsync(string key, CancellationToken cancellationToken);

    /// <summary>Saves the layout under <paramref name="key"/>, replacing the previous one.</summary>
    /// <param name="key">The grid's <c>LayoutStateKey</c> at the time of the change.</param>
    /// <param name="json">The layout, from <see cref="KumikoLayoutState.ToJson"/>.</param>
    /// <param name="cancellationToken">Not canceled by the grid today; honor it when you pass one yourself.</param>
    /// <returns>A task that completes when the text is stored.</returns>
    ValueTask SaveAsync(string key, string json, CancellationToken cancellationToken);
}
