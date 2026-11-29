using KumikoUI.Core.Models;
using Windows.Storage;

namespace KumikoUI.Uno;

/// <summary>
/// The default <see cref="IKumikoLayoutStore"/> of the Uno grid (#411): <c>ApplicationData.Current.LocalSettings</c>,
/// with a file in <c>ApplicationData.Current.LocalFolder</c> for a layout too long for a settings value (the
/// platform limit is 8 KB per value, so a layout of more than about 3800 characters goes to the file). Both
/// are Uno's own implementations on every target, so the same code runs on Windows, desktop, Android, iOS and WebAssembly
/// (local storage and IndexedDB there). A settings value answers at once, so the layout is back before the first frame;
/// only a layout kept in a file is read asynchronously.
/// </summary>
/// <remarks>
/// <c>ApplicationData.Current</c> throws in a WinAppSDK app that runs without package identity (unpackaged); the grid
/// reports that through <c>LayoutStateError</c> and works without saving. Set <c>LayoutStateStore</c> there.
/// </remarks>
internal sealed class UnoLayoutStore : IKumikoLayoutStore
{
    /// <summary>The longest layout kept in a settings value, in characters (UTF-16, so 7.6 KB).</summary>
    internal const int MaxSettingsLength = 3800;

    private const string KeyPrefix = "KumikoUI.Layout.";
    private const string FileMarker = ".file";

    /// <inheritdoc/>
    public ValueTask<string?> LoadAsync(string key, CancellationToken cancellationToken)
    {
        var values = ApplicationData.Current.LocalSettings.Values;
        if (values.TryGetValue(KeyPrefix + key, out var text) && text is string json)
            return new ValueTask<string?>(json);
        if (!values.ContainsKey(KeyPrefix + key + FileMarker))
            return new ValueTask<string?>((string?)null);
        return new ValueTask<string?>(ReadFileAsync(key));
    }

    /// <inheritdoc/>
    public async ValueTask SaveAsync(string key, string json, CancellationToken cancellationToken)
    {
        var values = ApplicationData.Current.LocalSettings.Values;
        if (json.Length <= MaxSettingsLength)
        {
            values[KeyPrefix + key] = json;
            if (values.Remove(KeyPrefix + key + FileMarker))
                await DeleteFileAsync(key).ConfigureAwait(true);
            return;
        }

        var folder = ApplicationData.Current.LocalFolder;
        var file = await folder.CreateFileAsync(KumikoFileLayoutStore.FileNameFor(key), CreationCollisionOption.ReplaceExisting);
        await FileIO.WriteTextAsync(file, json);
        values[KeyPrefix + key + FileMarker] = "1";
        values.Remove(KeyPrefix + key);
    }

    private static async Task<string?> ReadFileAsync(string key)
    {
        var item = await ApplicationData.Current.LocalFolder.TryGetItemAsync(KumikoFileLayoutStore.FileNameFor(key));
        return item is StorageFile file ? await FileIO.ReadTextAsync(file) : null;
    }

    private static async Task DeleteFileAsync(string key)
    {
        var item = await ApplicationData.Current.LocalFolder.TryGetItemAsync(KumikoFileLayoutStore.FileNameFor(key));
        if (item != null) await item.DeleteAsync();
    }
}
