using KumikoUI.Core.Rendering;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Models;

/// <summary>
/// The colors, fonts and metrics every KumikoUI control draws with, defined once for the suite (#447): a surface and
/// a raised surface, primary and secondary text, accent, border, selection, focus and error, in a
/// <see cref="Light"/>, <see cref="Dark"/> and <see cref="HighContrast"/> variant. <see cref="KumikoStyle"/> and
/// <see cref="KumikoTheme"/> take their defaults from these tokens, and a new control reads them instead of hard-coding
/// colors, so a change to a token reaches every control the same way.
/// </summary>
/// <remarks>
/// A record: derive a variant with <c>with</c>, for example
/// <c>KumikoThemeTokens.Light with { Accent = brand }</c>, and build a grid style from it with
/// <see cref="KumikoStyle.FromTokens"/>. The built-in variants keep the exact colors of the 1.0 themes. The
/// <see cref="HighContrast"/> variant's text, secondary text and error reach 4.5:1 against its surface, and its
/// accent, border and focus 3:1.
/// </remarks>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public sealed record KumikoThemeTokens
{
    /// <summary>The background controls draw on (the grid's <see cref="KumikoStyle.BackgroundColor"/>).</summary>
    public KumikoColor Surface { get; init; }

    /// <summary>A raised surface: headers, bars and panels (the grid's <see cref="KumikoStyle.HeaderBackgroundColor"/>).</summary>
    public KumikoColor SurfaceVariant { get; init; }

    /// <summary>Primary text on <see cref="Surface"/> (the grid's <see cref="KumikoStyle.CellTextColor"/>).</summary>
    public KumikoColor Text { get; init; }

    /// <summary>Secondary text on <see cref="Surface"/>: hints and empty states (the grid's <see cref="KumikoStyle.EmptyViewTextColor"/>).</summary>
    public KumikoColor TextSecondary { get; init; }

    /// <summary>The accent: active and checked states, links, progress (the grid's <see cref="KumikoStyle.AccentColor"/>).</summary>
    public KumikoColor Accent { get; init; }

    /// <summary>Lines that separate content: grid lines, dividers, outlines (the grid's <see cref="KumikoStyle.GridLineColor"/>).</summary>
    public KumikoColor Border { get; init; }

    /// <summary>The fill of selected content, usually translucent over <see cref="Surface"/> (the grid's <see cref="KumikoStyle.SelectionColor"/>).</summary>
    public KumikoColor Selection { get; init; }

    /// <summary>The keyboard focus indicator (the grid's <see cref="KumikoStyle.CurrentCellBorderColor"/>).</summary>
    public KumikoColor Focus { get; init; }

    /// <summary>Error text and indicators (the grid's <see cref="KumikoStyle.LoadMoreErrorTextColor"/>).</summary>
    public KumikoColor Error { get; init; }

    /// <summary>The width of a border line, in logical units (the grid's <see cref="KumikoStyle.GridLineWidth"/>).</summary>
    public float BorderWidth { get; init; }

    /// <summary>The width of the focus indicator, in logical units (the grid's <see cref="KumikoStyle.CurrentCellBorderWidth"/>).</summary>
    public float FocusWidth { get; init; }

    /// <summary>The padding inside a content cell or item, in logical units (the grid's <see cref="KumikoStyle.CellPadding"/>).</summary>
    public float Padding { get; init; }

    /// <summary>The body font (the grid's <see cref="KumikoStyle.CellFont"/>).</summary>
    public KumikoFont Font { get; init; }

    /// <summary>The font of headings and headers (the grid's <see cref="KumikoStyle.HeaderFont"/>).</summary>
    public KumikoFont HeadingFont { get; init; }

    /// <summary>The light variant: the default look.</summary>
    public static KumikoThemeTokens Light { get; } = new()
    {
        Surface = KumikoColor.White,
        SurfaceVariant = new KumikoColor(230, 230, 230),
        Text = new KumikoColor(30, 30, 30),
        TextSecondary = new KumikoColor(110, 110, 110),
        Accent = new KumikoColor(0, 120, 215),
        Border = new KumikoColor(220, 220, 220),
        Selection = new KumikoColor(0, 120, 215, 60),
        Focus = new KumikoColor(0, 120, 215),
        Error = new KumikoColor(196, 43, 28),
        BorderWidth = 1f,
        FocusWidth = 2f,
        Padding = 8f,
        Font = new KumikoFont("Default", 13),
        HeadingFont = new KumikoFont("Default", 14, bold: true),
    };

    /// <summary>The dark variant, for dark-mode UIs.</summary>
    public static KumikoThemeTokens Dark { get; } = Light with
    {
        Surface = new KumikoColor(30, 30, 30),
        SurfaceVariant = new KumikoColor(45, 45, 48),
        Text = new KumikoColor(204, 204, 204),
        TextSecondary = new KumikoColor(150, 150, 150),
        Accent = new KumikoColor(0, 122, 204),
        Border = new KumikoColor(60, 60, 60),
        Selection = new KumikoColor(38, 79, 120, 100),
        Focus = new KumikoColor(0, 122, 204),
        Error = new KumikoColor(255, 128, 115),
    };

    /// <summary>The high-contrast variant: black and white with bright accents and a thicker focus indicator.</summary>
    public static KumikoThemeTokens HighContrast { get; } = Light with
    {
        Surface = KumikoColor.Black,
        SurfaceVariant = new KumikoColor(0, 0, 128),
        Text = KumikoColor.White,
        TextSecondary = KumikoColor.White,
        Accent = new KumikoColor(0, 255, 255),
        Border = new KumikoColor(0, 255, 0),
        Selection = new KumikoColor(0, 128, 255, 140),
        Focus = new KumikoColor(255, 255, 0),
        Error = new KumikoColor(255, 128, 128),
        FocusWidth = 3f,
    };

    /// <summary>The built-in variant for <paramref name="mode"/>.</summary>
    /// <param name="mode">The theme.</param>
    /// <returns><see cref="Light"/>, <see cref="Dark"/> or <see cref="HighContrast"/>; <see cref="Light"/> for an unknown value.</returns>
    public static KumikoThemeTokens For(KumikoThemeMode mode) => mode switch
    {
        KumikoThemeMode.Dark => Dark,
        KumikoThemeMode.HighContrast => HighContrast,
        _ => Light,
    };

    /// <summary>
    /// The contrast ratio of two colors as WCAG 2 defines it, from 1 (none) to 21 (black on white). A translucent
    /// <paramref name="foreground"/> is composited over <paramref name="background"/> first.
    /// </summary>
    /// <param name="foreground">The foreground color.</param>
    /// <param name="background">The background color (its alpha is ignored).</param>
    /// <returns>The ratio, at least 1.</returns>
    public static double ContrastRatio(KumikoColor foreground, KumikoColor background)
    {
        double a = foreground.A / 255.0;
        double r = foreground.R * a + background.R * (1 - a);
        double g = foreground.G * a + background.G * (1 - a);
        double b = foreground.B * a + background.B * (1 - a);
        double l1 = Luminance(r, g, b);
        double l2 = Luminance(background.R, background.G, background.B);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static double Luminance(double r, double g, double b) =>
        0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);

    private static double Channel(double value)
    {
        double c = value / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
