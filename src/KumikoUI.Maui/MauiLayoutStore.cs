using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// The default <see cref="IKumikoLayoutStore"/> of the MAUI grid (#411): <see cref="Preferences"/>, which every MAUI
/// platform keeps in its own settings store (shared preferences on Android, user defaults on iOS and Mac Catalyst). On
/// Windows a settings value is limited to a few kilobytes, which a layout with many columns exceeds, so a JSON file in
/// <see cref="FileSystem.AppDataDirectory"/> is used there. Both answer at once, so the layout is back before the first
/// frame.
/// </summary>
internal sealed class MauiLayoutStore : IKumikoLayoutStore
{
    private const string KeyPrefix = "KumikoUI.Layout.";

    private KumikoFileLayoutStore? _fileStore;

    /// <inheritdoc/>
    public ValueTask<string?> LoadAsync(string key, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows()) return FileStore.LoadAsync(key, cancellationToken);
        return new ValueTask<string?>(Preferences.Default.Get<string?>(KeyPrefix + key, null));
    }

    /// <inheritdoc/>
    public ValueTask SaveAsync(string key, string json, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows()) return FileStore.SaveAsync(key, json, cancellationToken);
        Preferences.Default.Set(KeyPrefix + key, json);
        return ValueTask.CompletedTask;
    }

    private KumikoFileLayoutStore FileStore =>
        _fileStore ??= new KumikoFileLayoutStore(Path.Combine(FileSystem.AppDataDirectory, "KumikoUI"));
}
