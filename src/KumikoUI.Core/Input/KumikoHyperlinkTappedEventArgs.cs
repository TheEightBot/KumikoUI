using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>
/// Provides data for the <c>HyperlinkTapped</c> event: a <see cref="KumikoColumnType.Hyperlink"/> cell was tapped
/// on its text, or activated with Enter or Space (#375).
/// </summary>
public sealed class KumikoHyperlinkTappedEventArgs : EventArgs
{
    /// <summary>Initializes a new instance of the <see cref="KumikoHyperlinkTappedEventArgs"/> class.</summary>
    /// <param name="dataItem">The row's data item.</param>
    /// <param name="column">The hyperlink column.</param>
    /// <param name="uri">The cell's URI, or null when it has none.</param>
    public KumikoHyperlinkTappedEventArgs(object dataItem, KumikoColumn column, Uri? uri)
    {
        DataItem = dataItem;
        Column = column;
        Uri = uri;
    }

    /// <summary>Gets the data item of the row.</summary>
    public object DataItem { get; }

    /// <summary>Gets the column that was activated.</summary>
    public KumikoColumn Column { get; }

    /// <summary>
    /// Gets the cell's URI, or null when the value is not a valid absolute URI. The grid launches it only when its
    /// scheme is <c>http</c>, <c>https</c>, <c>mailto</c> or <c>tel</c>.
    /// </summary>
    public Uri? Uri { get; }

    /// <summary>Gets or sets whether the app handled the link: when true the grid does not launch it.</summary>
    public bool Handled { get; set; }
}
