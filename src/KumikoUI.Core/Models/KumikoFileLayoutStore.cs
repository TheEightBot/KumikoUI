using System.Security.Cryptography;
using System.Text;

namespace KumikoUI.Core.Models;

/// <summary>
/// An <see cref="IKumikoLayoutStore"/> that keeps each layout in one JSON file of a folder (#411). The file is named by a
/// hash of the key, so any key text is a valid name, and a save writes a temporary file and moves it over the old one,
/// so a crash never leaves half a layout. The hosts use it where their settings store has a small size limit.
/// </summary>
internal sealed class KumikoFileLayoutStore : IKumikoLayoutStore
{
    private readonly string _directory;

    /// <summary>Creates a store in <paramref name="directory"/>; the folder is created on the first save.</summary>
    /// <param name="directory">The folder for the layout files.</param>
    public KumikoFileLayoutStore(string directory) => _directory = directory;

    /// <summary>The file a key is kept in.</summary>
    /// <param name="key">The layout key.</param>
    /// <returns>The full path of the key's JSON file.</returns>
    public string PathFor(string key) => Path.Combine(_directory, FileNameFor(key));

    /// <summary>The name of the file a key is kept in: a hash of the key, so any key text is a valid name.</summary>
    /// <param name="key">The layout key.</param>
    /// <returns>A file name ending in <c>.json</c>.</returns>
    public static string FileNameFor(string key)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return "layout-" + Convert.ToHexString(hash, 0, 12) + ".json";
    }

    /// <inheritdoc/>
    public ValueTask<string?> LoadAsync(string key, CancellationToken cancellationToken)
    {
        // Read in one go, so the layout is back before the first frame (a layout file is a few kilobytes)
        string path = PathFor(key);
        return new ValueTask<string?>(File.Exists(path) ? File.ReadAllText(path) : null);
    }

    /// <inheritdoc/>
    public async ValueTask SaveAsync(string key, string json, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_directory);
        string path = PathFor(key);
        string temp = path + ".tmp";
        await File.WriteAllTextAsync(temp, json, cancellationToken).ConfigureAwait(false);
        File.Move(temp, path, overwrite: true);
    }
}
