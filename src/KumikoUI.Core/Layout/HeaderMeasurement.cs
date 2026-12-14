namespace KumikoUI.Core.Layout;

using KumikoUI.Core.Rendering;

/// <summary>
/// One column's measured header text width, with the text and font it was measured for (#182). Layout measures a
/// header again only when its text, its font instance or one of that font's properties changed, so a frame drawn
/// with unchanged headers measures nothing and allocates nothing.
/// </summary>
internal sealed class HeaderMeasurement
{
    private string? _text;
    private KumikoFont _font;
    private IHeaderCellRenderer? _renderer;
    private int _lines; // the most lines the text may wrap onto (#379)

    /// <summary>Whether a measurement has been stored.</summary>
    public bool HasValue { get; private set; }

    /// <summary>The measured text width, in pixels.</summary>
    public float TextWidth { get; private set; }

    /// <summary>
    /// Whether the stored measurement is for <paramref name="text"/> drawn in <paramref name="font"/> by
    /// <paramref name="renderer"/> (null for the built-in text) as it is now, on at most <paramref name="lines"/> lines.
    /// </summary>
    public bool IsCurrentFor(string text, KumikoFont font, IHeaderCellRenderer? renderer = null, int lines = 1) =>
        HasValue
        && string.Equals(_text, text, StringComparison.Ordinal)
        && ReferenceEquals(_renderer, renderer)
        && _lines == lines
        && _font == font; // value equality: exact family, size, weight and slant

    /// <summary>Stores the width of <paramref name="text"/> measured in <paramref name="font"/> for <paramref name="renderer"/>.</summary>
    public void Store(string text, KumikoFont font, float textWidth, IHeaderCellRenderer? renderer = null, int lines = 1)
    {
        _text = text;
        _font = font;
        _renderer = renderer;
        _lines = lines;
        TextWidth = textWidth;
        HasValue = true;
    }
}
