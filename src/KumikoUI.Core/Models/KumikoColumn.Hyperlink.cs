namespace KumikoUI.Core.Models;

// Hyperlink columns (#375): where the URI of a cell comes from.
public partial class KumikoColumn
{
    private string? _hyperlinkUriPath;
    private Func<object, Uri?>? _hyperlinkUriSelector;

    /// <summary>
    /// For a <see cref="KumikoColumnType.Hyperlink"/> column, the path of the property that holds the URI to open
    /// ("WebsiteUrl"), so the cell can show "Website" while it opens the URL. Null (the default) uses the cell's own
    /// value. The property is a <see cref="Uri"/> or an absolute URI as text; it is read through the accessor
    /// registry, so it needs no reflection with <c>[KumikoGridItem]</c> types.
    /// </summary>
    public string? HyperlinkUriPath
    {
        get => _hyperlinkUriPath;
        set => SetField(ref _hyperlinkUriPath, value);
    }

    /// <summary>
    /// For a <see cref="KumikoColumnType.Hyperlink"/> column, a function from the row's data item to the URI to
    /// open, without reflection. It wins over <see cref="HyperlinkUriPath"/>. Null (the default) uses the path, then
    /// the cell's value. A null result means the cell has no link.
    /// </summary>
    public Func<object, Uri?>? HyperlinkUriSelector
    {
        get => _hyperlinkUriSelector;
        set => SetField(ref _hyperlinkUriSelector, value);
    }
}
