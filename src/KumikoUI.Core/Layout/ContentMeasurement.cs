namespace KumikoUI.Core.Layout;

using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

/// <summary>
/// One Auto column's widest sampled cell text, with the source, the source's content version and the font it was
/// measured for (#24). Layout samples the cells again only when the source's rows or cell values changed, the column
/// moved to another source, or the cell font changed; scrolling alone measures nothing, so an Auto column keeps its
/// width while the grid scrolls.
/// </summary>
internal sealed class ContentMeasurement
{
    private KumikoSource? _source;
    private int _version;
    private KumikoFont _font;
    private TreeIndent _indent;

    /// <summary>Whether a measurement has been stored.</summary>
    public bool HasValue { get; private set; }

    /// <summary>The widest sampled cell text, in pixels; 0 when every sampled cell was empty.</summary>
    public float TextWidth { get; private set; }

    /// <summary>
    /// Whether the stored measurement is for <paramref name="source"/> at its current content version, measured in
    /// <paramref name="font"/> as it is now, with the same <paramref name="indent"/> (a tree's expander column).
    /// </summary>
    public bool IsCurrentFor(KumikoSource source, KumikoFont font, TreeIndent indent = default) =>
        HasValue
        && ReferenceEquals(_source, source)
        && _version == source.ContentVersion
        && _indent == indent
        && _font == font; // value equality: exact family, size, weight and slant

    /// <summary>Stores the widest sampled cell text of <paramref name="source"/> as it is now, measured in <paramref name="font"/>.</summary>
    public void Store(KumikoSource source, KumikoFont font, float textWidth, TreeIndent indent = default)
    {
        _indent = indent;
        _source = source;
        _version = source.ContentVersion;
        _font = font;
        TextWidth = textWidth;
        HasValue = true;
    }

    /// <summary>Forgets the measurement, so the next layout pass samples the cells again.</summary>
    public void Clear()
    {
        _source = null;
        _font = default;
        HasValue = false;
    }
}
