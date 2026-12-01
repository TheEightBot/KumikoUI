using System.Globalization;
using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Export.Excel.Internal;

/// <summary>The look of a kind of row: its font (bold, color) and fill.</summary>
internal enum XlsxRowStyle { Data = 0, Header = 1, GroupHeader = 2, GroupSummary = 3, TableSummary = 4 }

/// <summary>What a cell holds, which decides its number format.</summary>
internal enum XlsxValueKind { Text = 0, Number = 1, DateTime = 2, Date = 3, Time = 4, Duration = 5, General = 6 }

/// <summary>The limits on what per-cell styles may add to the style sheet; past them a cell keeps the look of its column.</summary>
/// <param name="MaxFonts">The most fonts in the workbook (Excel keeps 512 per workbook).</param>
/// <param name="MaxCellFormats">The most cell formats (Excel allows 64,000 unique cell formats).</param>
/// <param name="MaxFills">The most fills.</param>
internal readonly record struct XlsxStyleLimits(int MaxFonts = 512, int MaxCellFormats = 64_000, int MaxFills = 64_000);

/// <summary>A font of the style sheet: what a cell style can change about it, and the look of the grid's own rows.</summary>
internal readonly record struct XlsxFont(bool Bold, bool Italic, double Size, string Name, string? Color);

/// <summary>
/// The style sheet (<c>xl/styles.xml</c>). The cell formats of every column are built from the column list up front: one
/// per kind of row and kind of value, deduplicated. With <see cref="KumikoExportOptions.ApplyCellStyles"/> a cell's own
/// style derives more formats while the sheet is streamed, so the sheet is written first and this part after it.
/// </summary>
internal sealed class XlsxStyles
{
    public const int RowStyles = 5;
    public const int ValueKinds = 7;

    private readonly Dictionary<string, int> _numFmtIds = new(StringComparer.Ordinal);
    private readonly List<(int Id, string Code)> _numFmts = new();
    private readonly List<XlsxFont> _fonts = new();
    private readonly Dictionary<XlsxFont, int> _fontIds = new();
    private readonly List<string> _fills = new();
    private readonly Dictionary<string, int> _fillIds = new(StringComparer.Ordinal);
    private readonly Dictionary<(int NumFmt, int Font, int Fill, int Align), int> _xfIds = new();
    private readonly List<(int NumFmt, int Font, int Fill, int Align)> _xfs = new();
    private readonly (int Font, int Fill)[] _rowLooks = new (int, int)[RowStyles];
    private readonly Dictionary<DerivedKey, int> _derived = new();
    private readonly XlsxStyleLimits _limits;

    public XlsxStyles(KumikoXlsxOptions xlsx, XlsxStyleLimits? limits = null)
    {
        _limits = limits ?? new XlsxStyleLimits(MaxFonts: 512, MaxCellFormats: 64_000, MaxFills: 64_000);
        AddFont(new XlsxFont(false, false, 11, "Calibri", null)); // 0: the default font
        _fills.Add("<fill><patternFill patternType=\"none\"/></fill>");
        _fills.Add("<fill><patternFill patternType=\"gray125\"/></fill>"); // fills 0 and 1 are reserved by Excel
        Xf(0, 0, 0, 0); // xf 0: the default cell format

        _rowLooks[(int)XlsxRowStyle.Data] = (0, 0);
        if (xlsx.UseGridColors)
        {
            var style = xlsx.Style ?? new KumikoUI.Core.Models.KumikoStyle();
            _rowLooks[(int)XlsxRowStyle.Header] = Look(style.HeaderTextColor, style.HeaderBackgroundColor);
            _rowLooks[(int)XlsxRowStyle.GroupHeader] = Look(style.GroupHeaderTextColor, style.GroupHeaderBackgroundColor);
            _rowLooks[(int)XlsxRowStyle.GroupSummary] = Look(style.GroupSummaryRowTextColor, style.GroupSummaryRowBackgroundColor);
            _rowLooks[(int)XlsxRowStyle.TableSummary] = Look(style.SummaryRowTextColor, style.SummaryRowBackgroundColor);
        }
        else
        {
            int bold = AddFont(new XlsxFont(true, false, 11, "Calibri", null)); // 1: bold
            for (int r = 1; r < RowStyles; r++) _rowLooks[r] = (bold, 0);
        }
    }

    /// <summary>Whether header, group and summary rows have a fill, so their empty cells are written to paint the band.</summary>
    public bool HasRowFills { get; private set; }

    /// <summary>The number of cell formats so far.</summary>
    public int CellFormatCount => _xfs.Count;

    /// <summary>The number of fonts so far.</summary>
    public int FontCount => _fonts.Count;

    /// <summary>The number of fills so far.</summary>
    public int FillCount => _fills.Count;

    /// <summary>Whether a cell's style was dropped (the cell keeps its column's look) because it would have passed a limit.</summary>
    public bool LimitReached { get; private set; }

    /// <summary>
    /// The cell format of a cell with its own <paramref name="style"/> on top of the format <paramref name="baseXf"/>: the
    /// background becomes the fill, the text color and font the font, the alignment the alignment. The number format of
    /// the base is kept. Distinct combinations are made once. Past a limit of the style sheet the base format is returned
    /// and <see cref="LimitReached"/> is set.
    /// </summary>
    public int Derive(int baseXf, KumikoCellStyle style)
    {
        var (numFmt, font, fill, align) = _xfs[baseXf];
        int? bg = style.BackgroundColor is { A: > 0 } b ? Pack(b) : null;
        int? text = style.TextColor is { A: > 0 } t ? Pack(t) : null;
        var own = style.Font;
        int alignment = style.TextAlignment switch
        {
            KumikoTextAlignment.Left => 3,
            KumikoTextAlignment.Center => 1,
            KumikoTextAlignment.Right => 2,
            _ => align,
        };
        var key = new DerivedKey(baseXf, bg, text, own, alignment);
        if (_derived.TryGetValue(key, out int known)) return known;

        int result = baseXf;
        if (!TryDerive(numFmt, font, fill, bg, text, own, alignment, out int derived)) LimitReached = true;
        else result = derived;
        _derived[key] = result;
        return result;
    }

    private bool TryDerive(int numFmt, int font, int fill, int? bg, int? text, KumikoFont? own, int alignment, out int xf)
    {
        xf = 0;
        // Work out what would be new first, so nothing is added when the cell has to fall back.
        var wanted = _fonts[font];
        if (text is { } color) wanted = wanted with { Color = Rgb(color) };
        if (own is { } f)
        {
            wanted = wanted with
            {
                Bold = wanted.Bold || f.IsBold,
                Italic = f.IsItalic,
                Size = f.Size > 0 ? Math.Clamp(Math.Round(f.Size * 0.75 * 2) / 2, 1, 409) : wanted.Size,
                Name = string.IsNullOrWhiteSpace(f.Family) || f.Family == "Default" ? wanted.Name : f.Family,
            };
        }

        int fontId = font;
        if (wanted != _fonts[font] && !_fontIds.TryGetValue(wanted, out fontId))
        {
            if (_fonts.Count >= _limits.MaxFonts) return false;
            fontId = -1;
        }

        int fillId = fill;
        string? fillXml = null;
        if (bg is { } background)
        {
            fillXml = "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"" + Rgb(background) + "\"/><bgColor indexed=\"64\"/></patternFill></fill>";
            if (!_fillIds.TryGetValue(fillXml, out fillId))
            {
                if (_fills.Count >= _limits.MaxFills) return false;
                fillId = -1;
            }
        }

        // The cell format the new font and fill would get; it is new unless an identical one exists.
        int nextFont = fontId >= 0 ? fontId : _fonts.Count;
        int nextFill = fillXml == null ? fill : fillId >= 0 ? fillId : _fills.Count;
        if (!_xfIds.ContainsKey((numFmt, nextFont, nextFill, alignment)) && _xfs.Count >= _limits.MaxCellFormats) return false;

        if (fontId < 0) fontId = AddFont(wanted);
        if (fillXml != null && fillId < 0)
        {
            _fills.Add(fillXml);
            fillId = _fills.Count - 1;
            _fillIds[fillXml] = fillId;
        }

        xf = Xf(numFmt, fontId, fillXml != null ? fillId : fill, alignment);
        return true;
    }

    private int AddFont(XlsxFont font)
    {
        if (_fontIds.TryGetValue(font, out int id)) return id;
        id = _fonts.Count;
        _fonts.Add(font);
        _fontIds[font] = id;
        return id;
    }

    private static int Pack(KumikoColor color) => (color.R << 16) | (color.G << 8) | color.B;

    private static string Rgb(int rgb) => string.Create(CultureInfo.InvariantCulture, $"FF{rgb:X6}");

    private readonly record struct DerivedKey(int BaseXf, int? Background, int? TextColor, KumikoFont? Font, int Alignment);

    /// <summary>
    /// The cell formats of a column, indexed <c>[rowStyle * ValueKinds + valueKind]</c>; -1 where the column's
    /// <c>Format</c> cannot be expressed for that kind of value (the cell is then written as display text).
    /// </summary>
    public int[] ForColumn(KumikoExportColumn column, CultureInfo culture, bool align, out bool integerOnly)
    {
        string? number = XlsxNumberFormats.ForNumber(column.Format, culture, out integerOnly);
        string? dateTime = XlsxNumberFormats.ForDate(column.Format, "G", culture);
        string? date = XlsxNumberFormats.ForDate(column.Format, "d", culture);
        string? time = XlsxNumberFormats.ForDate(column.Format, "t", culture);
        string? duration = XlsxNumberFormats.ForDuration(column.Format);
        int alignment = align ? column.TextAlignment switch
        {
            KumikoTextAlignment.Center => 1,
            KumikoTextAlignment.Right => 2,
            _ => 0,
        } : 0;

        var xfs = new int[RowStyles * ValueKinds];
        for (int r = 0; r < RowStyles; r++)
        {
            var (font, fill) = _rowLooks[r];
            // Group headers and summary titles are text that runs across the row: never aligned.
            int textAlign = r is (int)XlsxRowStyle.Data or (int)XlsxRowStyle.Header ? alignment : 0;
            int Code(string? code) => code == null ? -1 : Xf(NumFmt(code), font, fill, alignment);
            int at = r * ValueKinds;
            xfs[at + (int)XlsxValueKind.Text] = Xf(0, font, fill, textAlign);
            xfs[at + (int)XlsxValueKind.Number] = Code(number);
            xfs[at + (int)XlsxValueKind.DateTime] = Code(dateTime);
            xfs[at + (int)XlsxValueKind.Date] = Code(date);
            xfs[at + (int)XlsxValueKind.Time] = Code(time);
            xfs[at + (int)XlsxValueKind.Duration] = Code(duration);
            xfs[at + (int)XlsxValueKind.General] = Xf(0, font, fill, alignment);
        }

        return xfs;
    }

    public void Write(XmlText x)
    {
        x.Raw("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n");
        x.Raw("<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
        if (_numFmts.Count > 0)
        {
            x.Raw("<numFmts count=\"").Int(_numFmts.Count).Raw("\">");
            foreach (var (id, code) in _numFmts)
                x.Raw("<numFmt numFmtId=\"").Int(id).Raw("\" formatCode=\"").Attribute(code).Raw("\"/>");
            x.Raw("</numFmts>");
        }

        x.Raw("<fonts count=\"").Int(_fonts.Count).Raw("\">");
        foreach (var font in _fonts) x.Raw(FontXml(font));
        x.Raw("</fonts>");
        x.Raw("<fills count=\"").Int(_fills.Count).Raw("\">");
        foreach (var fill in _fills) x.Raw(fill);
        x.Raw("</fills>");
        x.Raw("<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>");
        x.Raw("<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>");
        x.Raw("<cellXfs count=\"").Int(_xfs.Count).Raw("\">");
        foreach (var (numFmt, font, fill, align) in _xfs)
        {
            x.Raw("<xf numFmtId=\"").Int(numFmt).Raw("\" fontId=\"").Int(font).Raw("\" fillId=\"").Int(fill)
                .Raw("\" borderId=\"0\" xfId=\"0\"");
            if (numFmt != 0) x.Raw(" applyNumberFormat=\"1\"");
            if (font != 0) x.Raw(" applyFont=\"1\"");
            if (fill != 0) x.Raw(" applyFill=\"1\"");
            if (align == 0)
            {
                x.Raw("/>");
                continue;
            }

            x.Raw(" applyAlignment=\"1\"><alignment horizontal=\"").Raw(align == 1 ? "center" : align == 2 ? "right" : "left").Raw("\"/></xf>");
        }

        x.Raw("</cellXfs>");
        x.Raw("<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>");
        x.Raw("<dxfs count=\"0\"/><tableStyles count=\"0\"/>");
        x.Raw("</styleSheet>");
    }

    private int NumFmt(string code)
    {
        if (code == XlsxNumberFormats.General) return 0;
        if (_numFmtIds.TryGetValue(code, out int id)) return id;
        id = 164 + _numFmts.Count; // ids below 164 are Excel's built-in formats
        _numFmtIds[code] = id;
        _numFmts.Add((id, code));
        return id;
    }

    private int Xf(int numFmt, int font, int fill, int align)
    {
        var key = (numFmt, font, fill, align);
        if (_xfIds.TryGetValue(key, out int index)) return index;
        index = _xfs.Count;
        _xfIds[key] = index;
        _xfs.Add(key);
        return index;
    }

    private (int Font, int Fill) Look(KumikoColor text, KumikoColor background)
    {
        int font = AddFont(new XlsxFont(true, false, 11, "Calibri", text.A == 0 ? null : Rgb(text)));
        if (background.A == 0) return (font, 0);
        string fill = "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"" + Rgb(background) + "\"/><bgColor indexed=\"64\"/></patternFill></fill>";
        if (!_fillIds.TryGetValue(fill, out int fillId))
        {
            _fills.Add(fill);
            fillId = _fills.Count - 1;
            _fillIds[fill] = fillId;
        }

        HasRowFills = true;
        return (font, fillId);
    }

    private static string Rgb(KumikoColor color) =>
        string.Create(CultureInfo.InvariantCulture, $"FF{color.R:X2}{color.G:X2}{color.B:X2}");

    private static string FontXml(XlsxFont font) =>
        "<font>" + (font.Bold ? "<b/>" : "") + (font.Italic ? "<i/>" : "")
        + "<sz val=\"" + font.Size.ToString("0.#", CultureInfo.InvariantCulture) + "\"/>"
        + (font.Color == null ? "" : "<color rgb=\"" + font.Color + "\"/>")
        + "<name val=\"" + System.Security.SecurityElement.Escape(font.Name) + "\"/><family val=\"2\"/></font>";
}
