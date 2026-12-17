using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

// Hyperlink columns (#375): finding the link's URI, raising HyperlinkTapped and opening the URI.
public partial class KumikoInputController
{
    /// <summary>
    /// Raised when a <see cref="KumikoColumnType.Hyperlink"/> cell is activated: a tap on its text, or Enter or Space
    /// on the current cell. A Ctrl or Shift click only selects. Handlers run before the link is opened; set
    /// <see cref="KumikoHyperlinkTappedEventArgs.Handled"/> to open it yourself.
    /// </summary>
    public event EventHandler<KumikoHyperlinkTappedEventArgs>? HyperlinkTapped;

    /// <summary>
    /// Opens the URI of an activated hyperlink cell, when its scheme is <c>http</c>, <c>https</c>, <c>mailto</c> or
    /// <c>tel</c> and no handler of <see cref="HyperlinkTapped"/> set <c>Handled</c>. Null (the default of the
    /// controller) opens nothing; the hosts assign the platform launcher.
    /// </summary>
    public IKumikoUriLauncher? UriLauncher { get; set; }

    /// <summary>Raises <see cref="HyperlinkTapped"/> for the cell and opens its link unless a handler took it.</summary>
    private void ActivateHyperlink(KumikoSource dataSource, int row, KumikoColumn column)
    {
        if (row < 0 || row >= dataSource.RowCount || dataSource.IsNonDataRow(row)) return;
        var item = dataSource.GetItem(row);
        var uri = KumikoHyperlinks.Resolve(item, column, dataSource.GetCellValue(row, column));
        var args = new KumikoHyperlinkTappedEventArgs(item, column, uri);
        HyperlinkTapped?.Invoke(this, args);
        if (args.Handled || uri == null || !KumikoHyperlinks.IsLaunchAllowed(uri) || UriLauncher is not { } launcher) return;
        _ = LaunchAsync(launcher, uri);
    }

    private static async Task LaunchAsync(IKumikoUriLauncher launcher, Uri uri)
    {
        try
        {
            await launcher.LaunchAsync(uri).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // A launcher that fails (no handler for the scheme, no permission) must not take the grid down
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    /// <summary>Activates the current cell when it is a hyperlink cell (Enter, Space). Returns whether it was one.</summary>
    private bool TryActivateCurrentHyperlink(KumikoSelectionModel selection, KumikoSource dataSource)
    {
        var cell = selection.CurrentCell;
        if (!cell.IsValid || cell.Column < 0 || cell.Column >= dataSource.Columns.Count) return false;
        var column = dataSource.Columns[cell.Column];
        if (GetInteractiveRenderer(column) is not HyperlinkCellRenderer) return false;
        ActivateHyperlink(dataSource, cell.Row, column);
        return true;
    }
}

/// <summary>Finding and vetting the URI of a hyperlink cell.</summary>
internal static class KumikoHyperlinks
{
    /// <summary>
    /// The URI of a hyperlink cell: the column's selector, else its URI path read from the item, else the cell's own
    /// value; a <see cref="Uri"/> or an absolute URI written as text. Null when there is none.
    /// </summary>
    internal static Uri? Resolve(object item, KumikoColumn column, object? cellValue)
    {
        if (column.HyperlinkUriSelector is { } selector)
            return selector(item) is { IsAbsoluteUri: true } selected ? selected : null;

        object? raw = string.IsNullOrEmpty(column.HyperlinkUriPath)
            ? cellValue
            : KumikoAccessorRegistry.GetPath(item.GetType(), column.HyperlinkUriPath).GetValue(item);
        return raw switch
        {
            Uri { IsAbsoluteUri: true } uri => uri,
            // A path such as "/home/x" is an absolute file URI on Unix: only text that names a scheme is a link
            string text when text.Contains(':') && Uri.TryCreate(text.Trim(), UriKind.Absolute, out var parsed) => parsed,
            _ => null,
        };
    }

    /// <summary>Whether the grid opens <paramref name="uri"/> itself: only web, mail and phone links.</summary>
    internal static bool IsLaunchAllowed(Uri uri) =>
        uri.IsAbsoluteUri && uri.Scheme is "http" or "https" or "mailto" or "tel";
}
