using KumikoUI.Core.Export;

namespace KumikoUI.SkiaSharp.Export.Internal;

/// <summary>Receives the placement decisions of a <see cref="PdfPaginator"/>: where each row of a page slice goes.</summary>
internal interface IPdfPageSink
{
    /// <summary>A new slice of rows (one page per column band) starts.</summary>
    void BeginSlice(int slice);

    /// <summary>The column header row goes at <paramref name="y"/>.</summary>
    void PlaceHeader(float y, float height);

    /// <summary>The header of an open group is repeated at <paramref name="y"/> with "(continued)".</summary>
    void PlaceContinued(string? title, int level, float y, float height);

    /// <summary>The row being added goes at <paramref name="y"/>.</summary>
    void PlaceRow(float y, float height);

    /// <summary>The slice is complete.</summary>
    void EndSlice(int slice);
}

/// <summary>
/// Breaks the row stream into page slices: the column header on the first (or every) page, the headers of the groups
/// that continue from the previous page, then rows until the next one does not fit. A group header is kept with at
/// least one row of its group. The same pass counts the pages up front (no sink) and places the rows when drawing, so
/// the count and the document always agree.
/// </summary>
internal sealed class PdfPaginator
{
    private readonly PdfLayout _layout;
    private readonly bool _headerRow;
    private readonly bool _repeatHeader;
    private readonly bool _repeatGroups;
    private readonly IPdfPageSink? _sink;
    private readonly List<string?> _openGroups = [];
    private float _y;
    private bool _open;
    private int _bodyRows;

    public PdfPaginator(PdfLayout layout, bool headerRow, bool repeatHeader, bool repeatGroups, IPdfPageSink? sink)
    {
        _layout = layout;
        _headerRow = headerRow;
        _repeatHeader = repeatHeader;
        _repeatGroups = repeatGroups;
        _sink = sink;
    }

    /// <summary>The number of page slices begun so far; the page count is this times the number of column bands.</summary>
    public int Slices { get; private set; }

    /// <summary>Adds the next row of the export (not the header row).</summary>
    /// <param name="kind">The row's kind.</param>
    /// <param name="level">The row's outline level.</param>
    /// <param name="height">The row's height in points.</param>
    /// <param name="groupTitle">A group header's text, kept to repeat on later pages; <c>null</c> when only counting.</param>
    public void Add(KumikoExportRowKind kind, int level, float height, string? groupTitle)
    {
        if (kind == KumikoExportRowKind.GroupHeader)
        {
            if (_openGroups.Count > level) _openGroups.RemoveRange(level, _openGroups.Count - level);
        }
        else if (kind == KumikoExportRowKind.TableSummary)
        {
            _openGroups.Clear();
        }

        int continued = _repeatGroups ? Math.Min(level, _openGroups.Count) : 0;
        // A row never gets more than a page; a taller one (wrapped text) is cut at the page's bottom.
        float room = _layout.BodyBottom - _layout.BodyTop - (_headerRow ? _layout.HeaderRowHeight : 0) - continued * _layout.RowHeight;
        height = Math.Min(height, room);
        // Keep a group header with the first row of its group.
        float need = kind == KumikoExportRowKind.GroupHeader ? height + _layout.RowHeight : height;

        if (!_open)
        {
            StartSlice(continued);
        }
        else if (_bodyRows > 0 && _y + need > _layout.BodyBottom + 0.001f)
        {
            EndSlice();
            StartSlice(continued);
        }

        _sink?.PlaceRow(_y, height);
        _y += height;
        _bodyRows++;

        if (kind == KumikoExportRowKind.GroupHeader)
        {
            while (_openGroups.Count < level) _openGroups.Add(null);
            _openGroups.Add(groupTitle);
        }
    }

    /// <summary>Ends the last slice; an export without rows still gets one page with the header row.</summary>
    public void Finish()
    {
        if (!_open) StartSlice(0);
        EndSlice();
    }

    private void StartSlice(int continued)
    {
        _sink?.BeginSlice(Slices);
        _open = true;
        _bodyRows = 0;
        _y = _layout.BodyTop;
        if (_headerRow && (_repeatHeader || Slices == 0))
        {
            _sink?.PlaceHeader(_y, _layout.HeaderRowHeight);
            _y += _layout.HeaderRowHeight;
        }

        for (int i = 0; i < continued; i++)
        {
            _sink?.PlaceContinued(_openGroups[i], i, _y, _layout.RowHeight);
            _y += _layout.RowHeight;
        }

        Slices++;
    }

    private void EndSlice()
    {
        if (!_open) return;
        _open = false;
        _sink?.EndSlice(Slices - 1);
    }
}
