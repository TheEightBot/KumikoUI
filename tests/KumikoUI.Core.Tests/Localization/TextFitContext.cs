using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp;
using SkiaSharp;

namespace KumikoUI.Core.Tests.Localization;

/// <summary>
/// A drawing context that draws nothing and reports every text that does not fit where it is drawn, measured with real
/// fonts: Open Sans for every family (wider than the platforms' own fonts), Noto Sans JP for what it lacks. A text is cut
/// off when it is wider than its rectangle, or runs past the clip in effect or the sides of the surface.
/// </summary>
internal sealed class TextFitContext : IDrawingContext, IDisposable
{
    public const string Latin = "KumikoFitLatin", Cjk = "KumikoFitCjk";

    private readonly SkiaResourceCache _cache = new();
    private readonly SKBitmap _bitmap = new(1, 1);
    private readonly SKCanvas _canvas;
    private readonly SkiaDrawingContext _skia;
    private readonly Stack<(float Dx, float Left, float Right)> _saved = new();
    private float _dx, _left, _right;

    public TextFitContext(float width)
    {
        _canvas = new SKCanvas(_bitmap);
        _skia = new SkiaDrawingContext(_canvas, _cache);
        Width = width;
        _right = width;
    }

    /// <summary>Registers the two fonts; the caller clears the registrar afterwards.</summary>
    public static void RegisterFonts()
    {
        SkiaFontRegistrar.Clear();
        SkiaFontRegistrar.RegisterTypefaceFromStream(Latin, SkiaTestFonts.OpenSansStream());
        SkiaFontRegistrar.RegisterTypefaceFromStream(Latin, SkiaTestFonts.OpenSansSemiboldStream(), SKFontStyle.Bold);
        using var cjk = typeof(TextFitContext).Assembly.GetManifestResourceStream("KumikoUI.Core.Tests.NotoSansJP-Regular.ttf")!;
        SkiaFontRegistrar.RegisterTypefaceFromStream(Cjk, cjk);
        SkiaFontRegistrar.SetFallbackFamilies(Cjk);
    }

    public float Width { get; }

    /// <summary>Every text drawn since the last <see cref="Clear"/>.</summary>
    public List<string> Texts { get; } = new();

    /// <summary>The texts that were cut off, each with the width it needs and the width it had.</summary>
    public List<string> Cut { get; } = new();

    /// <summary>How many texts were measured for a component or renderer (not those this context measures to check).</summary>
    public int MeasureCount { get; private set; }

    public void Clear()
    {
        Texts.Clear();
        Cut.Clear();
        MeasureCount = 0;
    }

    public void Dispose()
    {
        _skia.Dispose();
        _canvas.Dispose();
        _bitmap.Dispose();
        _cache.Dispose();
    }

    private static KumikoPaint Mapped(KumikoPaint paint) => new()
    {
        Color = paint.Color,
        Font = (paint.Font ?? new KumikoFont("Default", 14)) with { Family = Latin },
    };

    private void Check(string text, float x, float width, float room)
    {
        x += _dx;
        float shown = Math.Min(x + width, _right) - Math.Max(x, _left);
        room = Math.Min(room, shown);
        if (width > room + 0.05f) Cut.Add($"\"{text}\" needs {width:0.#}, has {room:0.#}");
    }

    public void DrawText(string text, float x, float y, KumikoPaint paint)
    {
        if (string.IsNullOrEmpty(text)) return;
        Texts.Add(text);
        Check(text, x, _skia.MeasureText(text, Mapped(paint)).Width, float.PositiveInfinity);
    }

    public void DrawTextInRect(string text, KumikoRect rect, KumikoPaint paint, KumikoTextAlignment hAlign,
        KumikoVerticalAlignment vAlign, bool clip) => DrawTextInRect(text, rect, paint, hAlign, vAlign, clip, KumikoTextWrap.None);

    public void DrawTextInRect(string text, KumikoRect rect, KumikoPaint paint,
        KumikoTextAlignment hAlign = KumikoTextAlignment.Left, KumikoVerticalAlignment vAlign = KumikoVerticalAlignment.Center,
        bool clip = true, KumikoTextWrap wrap = KumikoTextWrap.None)
    {
        if (string.IsNullOrEmpty(text)) return;
        Texts.Add(text);
        var mapped = Mapped(paint);
        if (wrap != KumikoTextWrap.None)
        {
            var size = _skia.MeasureText(text, mapped, rect.Width, wrap);
            if (size.Height > rect.Height + 0.5f) Cut.Add($"\"{text}\" needs {size.Height:0.#} of height, has {rect.Height:0.#}");
            return;
        }
        float width = _skia.MeasureText(text, mapped).Width;
        float x = hAlign switch
        {
            KumikoTextAlignment.Center => rect.X + (rect.Width - width) / 2,
            KumikoTextAlignment.Right => rect.Right - width,
            _ => rect.X,
        };
        Check(text, x, width, rect.Width);
    }

    public KumikoSize MeasureText(string text, KumikoPaint paint)
    {
        MeasureCount++;
        return _skia.MeasureText(text, Mapped(paint));
    }

    public KumikoSize MeasureText(string text, KumikoPaint paint, float maxWidth, KumikoTextWrap wrap)
    {
        MeasureCount++;
        return _skia.MeasureText(text, Mapped(paint), maxWidth, wrap);
    }

    public KumikoFontMetrics GetFontMetrics(KumikoPaint paint) => _skia.GetFontMetrics(Mapped(paint));

    public void ClipRect(KumikoRect rect)
    {
        _left = Math.Max(_left, rect.X + _dx);
        _right = Math.Min(_right, rect.Right + _dx);
    }

    public void Save() => _saved.Push((_dx, _left, _right));
    public void Restore() => (_dx, _left, _right) = _saved.Pop();
    public void Translate(float dx, float dy) => _dx += dx;
    public void DrawRect(KumikoRect rect, KumikoPaint paint) { }
    public void FillRect(KumikoRect rect, KumikoPaint paint) { }
    public void DrawRoundRect(KumikoRect rect, float cornerRadius, KumikoPaint paint) { }
    public void FillRoundRect(KumikoRect rect, float cornerRadius, KumikoPaint paint) { }
    public void DrawLine(float x1, float y1, float x2, float y2, KumikoPaint paint) { }
    public void DrawImage(object image, KumikoRect destRect) { }
}
