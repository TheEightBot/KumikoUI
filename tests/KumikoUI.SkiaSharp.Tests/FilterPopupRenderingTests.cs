using System.Globalization;
using KumikoUI.Core;
using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp;
using SkiaSharp;

namespace KumikoUI.SkiaSharp.Tests;

/// <summary>
/// The filter popup as a grid draws it. The English images were recorded when the popup had a fixed width of 220: a popup
/// that is as wide as its labels must still draw the same there.
/// </summary>
[Collection(SkiaRegistrarCollection.Name)]
public sealed class FilterPopupRenderingTests : IDisposable
{
    private const int Width = 420, Height = 400;

    public sealed class Person
    {
        public string Name { get; set; } = "";
        public double Age { get; set; }
    }

    public FilterPopupRenderingTests() => TestFonts.Reset(withCjkFallback: true);

    public void Dispose() => SkiaFontRegistrar.Clear();

    /// <summary>A grid in <paramref name="language"/> with the popup of its text or number column open.</summary>
    internal static SKBitmap Render(string language, KumikoFilterPopupMode mode, bool number = false)
    {
        var name = new KumikoColumn { Header = "Name", PropertyName = nameof(Person.Name), Width = 130 };
        var age = new KumikoColumn { Header = "Age", PropertyName = nameof(Person.Age), Width = 90, ColumnType = KumikoColumnType.Numeric };
        var source = new KumikoSource { Culture = CultureInfo.GetCultureInfo(language == "en" ? "en-US" : language) };
        source.Strings = language == "en" ? KumikoStrings.Default : KumikoStrings.ForCulture(source.Culture);
        source.SetColumns(new[] { name, age });
        source.SetItems(Enumerable.Range(0, 6).Select(i => new Person
        {
            Name = i == 5 ? "A value that is much longer than the checklist is wide, as some are" : $"Person {i}", Age = i,
        }).ToList());
        var engine = new KumikoGridEngine(source)
        {
            Style = new KumikoStyle
            {
                HeaderFont = new KumikoFont(TestFonts.Latin, 14, bold: true),
                CellFont = new KumikoFont(TestFonts.Latin, 13),
                EnableAnimations = false,
            },
        };

        var bitmap = new SKBitmap(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        using var cache = new SkiaResourceCache();
        void Frame()
        {
            canvas.Clear(SKColors.White);
            using var ctx = new SkiaDrawingContext(canvas, cache);
            engine.Render(ctx, Width, Height);
        }

        Frame();
        var input = engine.InputController;
        input.BuildColumnMenuItems(number ? age : name, number ? 1 : 0, engine.Scroll, engine.Selection, engine.Style, source)
            .Single(i => i.Key == KumikoColumnMenuItems.Filter).Action!();
        var popup = Assert.IsType<DrawnFilterPopup>(input.PopupManager.TopPopup);
        popup.Font = popup.Font with { Family = TestFonts.Latin };
        popup.SmallFont = popup.SmallFont with { Family = TestFonts.Latin };
        for (int row = 0; row < 2; row++) popup.OperatorBox(row).ApplyFont(popup.SmallFont);
        popup.Mode = mode;
        popup.IsFocused = false; // no caret
        Frame();
        return bitmap;
    }

    [Theory]
    [InlineData(KumikoFilterPopupMode.Values, "filter-popup-values")]
    [InlineData(KumikoFilterPopupMode.Conditions, "filter-popup-conditions")]
    public void InEnglish_ItLooksAsItAlwaysDid(KumikoFilterPopupMode mode, string golden)
    {
        using var bitmap = Render("en", mode);
        GoldenImage.AssertMatches(golden, bitmap);
    }
}
