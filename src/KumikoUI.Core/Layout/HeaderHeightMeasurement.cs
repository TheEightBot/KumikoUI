using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Layout;

/// <summary>
/// The height of one column's wrapped header text, with what it was measured for (#379), so a frame drawn with unchanged
/// headers and widths measures nothing and allocates nothing.
/// </summary>
internal sealed class HeaderHeightMeasurement
{
    private (string Text, KumikoFont Font, float Width, KumikoTextWrap Wrap, int MaxLines) _for;

    /// <summary>The height of the lines shown, without padding; 0 for an empty header.</summary>
    public float Height { get; private set; }

    /// <summary>Whether <see cref="Height"/> is for this text, font, width and limit.</summary>
    public bool IsCurrentFor(string text, KumikoFont font, float width, KumikoTextWrap wrap, int maxLines) =>
        _for.Width == width && _for.Wrap == wrap && _for.MaxLines == maxLines &&
        string.Equals(_for.Text, text, StringComparison.Ordinal) && _for.Font == font;

    /// <summary>Stores the height measured for this text, font, width and limit.</summary>
    public void Store(string text, KumikoFont font, float width, KumikoTextWrap wrap, int maxLines, float height)
    {
        _for = (text, font, width, wrap, maxLines);
        Height = height;
    }
}
