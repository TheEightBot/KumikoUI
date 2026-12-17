using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>Wrapped column header text, and a header row that grows to fit it (#379).</summary>
public sealed partial class KumikoStyle
{
    /// <summary>
    /// How the text of a column header is laid out when it is wider than the column:
    /// <see cref="KumikoTextWrap.None"/> (the default) shows one line, cut with an ellipsis; the other modes wrap it onto
    /// up to <see cref="HeaderMaxLines"/> lines, as many as fit the header row. A column's
    /// <see cref="KumikoColumn.HeaderTextWrap"/> wins. Applies to the built-in header text and renderers derived from
    /// <see cref="TextHeaderCellRenderer"/>.
    /// </summary>
    public KumikoTextWrap HeaderTextWrap { get; set => Set(ref field, value); } = KumikoTextWrap.None;

    /// <summary>
    /// The most lines a wrapped column header shows; the last one ends with an ellipsis when there is more text. Below 1
    /// counts as 1. Default: 2.
    /// </summary>
    public int HeaderMaxLines { get; set => Set(ref field, value); } = 2;

    /// <summary>
    /// Whether the column header row grows from <see cref="HeaderHeight"/> to fit the tallest wrapped header (up to
    /// <see cref="HeaderMaxLines"/> lines, with <see cref="HeaderPadding"/> above and below), and shrinks back when the
    /// columns get wider. <see cref="HeaderHeight"/> stays the smallest height. Only headers that wrap
    /// (<see cref="HeaderTextWrap"/>) count. Default: false.
    /// </summary>
    public bool AutoHeaderHeight { get; set => Set(ref field, value); }

    /// <summary>The wrap mode of <paramref name="column"/>'s header.</summary>
    internal KumikoTextWrap HeaderWrapOf(KumikoColumn column) => column.HeaderTextWrap ?? HeaderTextWrap;
}
