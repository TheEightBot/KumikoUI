using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace KumikoUI.SkiaSharp.Tests.Export;

/// <summary>
/// A test-only reader of the PDFs SkiaSharp writes: the page tree, each page's size and fonts, and the text each
/// page shows. Text is decoded through the fonts' ToUnicode maps (Skia writes glyph ids with Identity-H encoding), one
/// string per text-showing operator, so a cell's text comes back as one item. It understands what Skia emits (plain
/// indirect objects, Flate-compressed streams, no object streams), not PDF in general.
/// </summary>
internal sealed partial class PdfTextExtractor
{
    private readonly Dictionary<int, string> _objects = new();
    private readonly Dictionary<int, byte[]> _streams = new();
    private readonly Dictionary<int, Dictionary<int, string>> _toUnicode = new();

    private PdfTextExtractor(byte[] pdf)
    {
        Bytes = pdf;
        string text = Encoding.Latin1.GetString(pdf);
        foreach (Match m in ObjectRegex().Matches(text))
        {
            int number = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            string body = m.Groups[2].Value;
            int streamAt = body.IndexOf("stream", StringComparison.Ordinal);
            if (streamAt >= 0 && body.Contains("endstream", StringComparison.Ordinal))
            {
                string dict = body[..streamAt];
                int start = streamAt + "stream".Length;
                if (body[start] == '\r') start++;
                if (body[start] == '\n') start++;
                int end = body.LastIndexOf("endstream", StringComparison.Ordinal);
                var lengthMatch = LengthRegex().Match(dict);
                int length = lengthMatch.Success ? int.Parse(lengthMatch.Groups[1].Value, CultureInfo.InvariantCulture) : end - start;
                byte[] raw = Encoding.Latin1.GetBytes(body.Substring(start, Math.Min(length, end - start)));
                _streams[number] = dict.Contains("/FlateDecode", StringComparison.Ordinal) ? Inflate(raw) : raw;
                _objects[number] = dict;
            }
            else
            {
                _objects[number] = body;
            }
        }

        Pages = ReadPages();
    }

    /// <summary>The file.</summary>
    public byte[] Bytes { get; }

    /// <summary>The pages in document order.</summary>
    public IReadOnlyList<PdfPage> Pages { get; }

    /// <summary>The names of the embedded fonts (<c>/BaseFont</c>), subset prefixes included.</summary>
    public IReadOnlyList<string> FontNames =>
        _objects.Values.SelectMany(o => BaseFontRegex().Matches(o).Select(m => m.Groups[1].Value)).Distinct().ToList();

    public static PdfTextExtractor Read(byte[] pdf) => new(pdf);

    private List<PdfPage> ReadPages()
    {
        var catalog = _objects.First(o => Regex.IsMatch(o.Value, @"/Type\s*/Catalog")).Value;
        int root = Ref(catalog, "Pages");
        var pages = new List<PdfPage>();
        Walk(root, pages);
        return pages;
    }

    private void Walk(int number, List<PdfPage> pages)
    {
        string node = _objects[number];
        if (Regex.IsMatch(node, @"/Type\s*/Pages"))
        {
            var kids = Regex.Match(node, @"/Kids\s*\[([^\]]*)\]").Groups[1].Value;
            foreach (Match kid in RefRegex().Matches(kids))
                Walk(int.Parse(kid.Groups[1].Value, CultureInfo.InvariantCulture), pages);
            return;
        }

        var box = Regex.Match(node, @"/MediaBox\s*\[\s*([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s*\]");
        float width = float.Parse(box.Groups[3].Value, CultureInfo.InvariantCulture);
        float height = float.Parse(box.Groups[4].Value, CultureInfo.InvariantCulture);

        // Fonts: /Resources (inline or a reference) → /Font << /F0 12 0 R >>.
        string resources = node;
        var resourcesRef = Regex.Match(node, @"/Resources\s+(\d+)\s+0\s+R");
        if (resourcesRef.Success) resources = _objects[int.Parse(resourcesRef.Groups[1].Value, CultureInfo.InvariantCulture)];
        var fonts = new Dictionary<string, PdfFont>();
        var fontDict = Regex.Match(resources, @"/Font\s*<<(.*?)>>", RegexOptions.Singleline);
        if (fontDict.Success)
        {
            foreach (Match f in Regex.Matches(fontDict.Groups[1].Value, @"/(\w+)\s+(\d+)\s+0\s+R"))
            {
                int fontObject = int.Parse(f.Groups[2].Value, CultureInfo.InvariantCulture);
                fonts[f.Groups[1].Value] = new PdfFont(ToUnicode(fontObject),
                    Regex.IsMatch(_objects[fontObject], @"/Subtype\s*/Type0") ? 2 : 1);
            }
        }

        var contents = new List<int>();
        var single = Regex.Match(node, @"/Contents\s+(\d+)\s+0\s+R");
        if (single.Success) contents.Add(int.Parse(single.Groups[1].Value, CultureInfo.InvariantCulture));
        var array = Regex.Match(node, @"/Contents\s*\[([^\]]*)\]");
        if (array.Success)
            contents.AddRange(RefRegex().Matches(array.Groups[1].Value).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)));

        var texts = new List<PdfText>();
        var fills = new List<PdfFill>();
        foreach (int c in contents) ReadText(Encoding.Latin1.GetString(_streams[c]), fonts, texts, fills);
        pages.Add(new PdfPage(width, height, texts, fills));
    }

    private Dictionary<int, string> ToUnicode(int font)
    {
        if (_toUnicode.TryGetValue(font, out var known)) return known;
        var map = new Dictionary<int, string>();
        var match = Regex.Match(_objects[font], @"/ToUnicode\s+(\d+)\s+0\s+R");
        if (match.Success)
        {
            string cmap = Encoding.Latin1.GetString(_streams[int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)]);
            foreach (Match block in Regex.Matches(cmap, @"beginbfchar(.*?)endbfchar", RegexOptions.Singleline))
                foreach (Match pair in Regex.Matches(block.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
                    map[Hex(pair.Groups[1].Value)] = Utf16(pair.Groups[2].Value);
            foreach (Match block in Regex.Matches(cmap, @"beginbfrange(.*?)endbfrange", RegexOptions.Singleline))
            {
                foreach (Match range in Regex.Matches(block.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*(<[0-9A-Fa-f]+>|\[[^\]]*\])"))
                {
                    int lo = Hex(range.Groups[1].Value), hi = Hex(range.Groups[2].Value);
                    string dst = range.Groups[3].Value;
                    if (dst.StartsWith('['))
                    {
                        var items = Regex.Matches(dst, @"<([0-9A-Fa-f]+)>").Select(m => Utf16(m.Groups[1].Value)).ToList();
                        for (int g = lo; g <= hi && g - lo < items.Count; g++) map[g] = items[g - lo];
                    }
                    else
                    {
                        int first = Hex(dst.Trim('<', '>'));
                        for (int g = lo; g <= hi; g++) map[g] = char.ConvertFromUtf32(first + (g - lo));
                    }
                }
            }
        }

        _toUnicode[font] = map;
        return map;
    }

    /// <summary>
    /// Collects the text of every text object (<c>BT</c> to <c>ET</c>): what its <c>Tj</c> and <c>TJ</c> operators show,
    /// decoded with the current font. Skia draws a cell's run in one text object, so a cell's text is one item.
    /// </summary>
    private static void ReadText(string content, Dictionary<string, PdfFont> fonts, List<PdfText> texts, List<PdfFill> fills)
    {
        PdfFont? font = null;
        string color = "000000";
        var saved = new Stack<string>();
        float[]? rect = null;
        var operands = new List<string>();
        var current = new StringBuilder();
        float x = 0, y = 0, size = 0;
        bool positioned = false;
        foreach (Match token in TokenRegex().Matches(content))
        {
            string t = token.Value;
            if (t == "q")
            {
                saved.Push(color);
                operands.Clear();
            }
            else if (t == "Q")
            {
                if (saved.Count > 0) color = saved.Pop();
                operands.Clear();
            }
            else if (t == "rg" && operands.Count >= 3)
            {
                color = string.Concat(operands.Skip(operands.Count - 3).Select(o =>
                    ((int)Math.Round(float.Parse(o, CultureInfo.InvariantCulture) * 255)).ToString("X2", CultureInfo.InvariantCulture)));
                operands.Clear();
            }
            else if (t == "re" && operands.Count >= 4)
            {
                rect = operands.Skip(operands.Count - 4).Select(o => float.Parse(o, CultureInfo.InvariantCulture)).ToArray();
                operands.Clear();
            }
            else if (t is "W" or "W*")
            {
                rect = null; // a clip, not a fill
                operands.Clear();
            }
            else if (t is "f" or "f*" or "F")
            {
                if (rect != null) fills.Add(new PdfFill(rect[0], rect[1], rect[2], rect[3], color));
                rect = null;
                operands.Clear();
            }
            else if (t == "Tf")
            {
                if (operands.Count >= 2 && operands[^2].StartsWith('/'))
                {
                    fonts.TryGetValue(operands[^2][1..], out font);
                    size = float.Parse(operands[^1], CultureInfo.InvariantCulture);
                }
                operands.Clear();
            }
            else if (t == "Tm")
            {
                // The first matrix of a text object is where it starts (the page is flipped: y grows downward).
                if (!positioned && operands.Count >= 6)
                {
                    x = float.Parse(operands[^2], CultureInfo.InvariantCulture);
                    y = float.Parse(operands[^1], CultureInfo.InvariantCulture);
                    positioned = true;
                }
                operands.Clear();
            }
            else if (t == "Tj" || t == "TJ")
            {
                foreach (var operand in operands)
                    foreach (Match hex in Regex.Matches(operand, @"<([0-9A-Fa-f]*)>"))
                        current.Append(Decode(hex.Groups[1].Value, font));
                operands.Clear();
            }
            else if (t == "BT")
            {
                current.Clear();
                operands.Clear();
                positioned = false;
            }
            else if (t == "ET")
            {
                texts.Add(new PdfText(current.ToString(), x, y, size, color));
                current.Clear();
                operands.Clear();
            }
            else if (Regex.IsMatch(t, @"^[A-Za-z'""*]+$"))
            {
                operands.Clear();
            }
            else
            {
                operands.Add(t);
            }
        }
    }

    private static string Decode(string hex, PdfFont? font)
    {
        var sb = new StringBuilder();
        int digits = 2 * (font?.BytesPerCode ?? 2);
        for (int i = 0; i + digits <= hex.Length; i += digits)
        {
            int glyph = Hex(hex.Substring(i, digits));
            sb.Append(font != null && font.Map.TryGetValue(glyph, out var s) ? s : "�");
        }

        return sb.ToString();
    }

    private static int Ref(string dict, string key)
    {
        var m = Regex.Match(dict, "/" + key + @"\s+(\d+)\s+0\s+R");
        return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    private static int Hex(string hex) => int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static string Utf16(string hex)
    {
        var chars = new char[hex.Length / 4];
        for (int i = 0; i < chars.Length; i++) chars[i] = (char)Hex(hex.Substring(i * 4, 4));
        return new string(chars);
    }

    private static byte[] Inflate(byte[] raw)
    {
        using var input = new MemoryStream(raw);
        using var z = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        z.CopyTo(output);
        return output.ToArray();
    }

    [GeneratedRegex(@"(\d+)\s+0\s+obj(.*?)endobj", RegexOptions.Singleline)]
    private static partial Regex ObjectRegex();

    [GeneratedRegex(@"/Length\s+(\d+)(?!\s+0\s+R)")]
    private static partial Regex LengthRegex();

    [GeneratedRegex(@"(\d+)\s+0\s+R")]
    private static partial Regex RefRegex();

    [GeneratedRegex(@"/BaseFont\s*/([^\s/<>\[\]]+)")]
    private static partial Regex BaseFontRegex();

    [GeneratedRegex(@"\[[^\]]*\]|<[0-9A-Fa-f\s]*>|\([^)]*\)|/[^\s/\[\]<>()]+|[^\s/\[\]<>()]+")]
    private static partial Regex TokenRegex();
}

/// <summary>A font of a page: its code-to-text map, and whether a code is one byte (simple and Type3 fonts) or two (Type0).</summary>
internal sealed record PdfFont(Dictionary<int, string> Map, int BytesPerCode);

/// <summary>One page: its size in points and the text items it shows, in drawing order.</summary>
internal sealed record PdfPage(float Width, float Height, IReadOnlyList<PdfText> Items, IReadOnlyList<PdfFill>? FillList = null)
{
    /// <summary>The filled rectangles in drawing order, from the page's top-left, with the fill color as RRGGBB hex.</summary>
    public IReadOnlyList<PdfFill> Fills => FillList ?? [];

    /// <summary>The text of every item, in drawing order.</summary>
    public IReadOnlyList<string> Texts => Items.Select(i => i.Text).ToList();

    /// <summary>All text items joined by line breaks.</summary>
    public string AllText => string.Join("\n", Texts);

    /// <summary>The first item whose text is <paramref name="text"/>.</summary>
    public PdfText Find(string text) => Items.First(i => i.Text == text);
}

/// <summary>One text object: its text, where it starts (from the page's top-left, in points) and its font size.</summary>
internal sealed record PdfText(string Text, float X, float Y, float Size, string Color = "000000");

/// <summary>A filled rectangle: its top-left corner, size and RRGGBB fill color.</summary>
internal sealed record PdfFill(float X, float Y, float Width, float Height, string Color);
