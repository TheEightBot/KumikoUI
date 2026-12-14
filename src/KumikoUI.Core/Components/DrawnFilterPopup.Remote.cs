using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

// The value list with a remote source (#345): the server's distinct values when it can list them, else the values of
// the loaded rows, with a note below the list while those are only a page.
public sealed partial class DrawnFilterPopup
{
    private const float NoteHeight = 20f;

    private bool _loadingValues;
    private bool _pageValuesOnly;
    private bool _valuesTruncated;

    /// <summary>The note below the value list, or null.</summary>
    internal string? ValuesNote => _loadingValues ? _dataSource.Strings.ComboBoxSearching
        : _valuesTruncated ? _dataSource.Strings.FilterValuesTruncated
        : !_pageValuesOnly ? null
        : _dataSource.IsVirtualActive ? _dataSource.Strings.FilterLoadedValuesOnly : _dataSource.Strings.FilterPageValuesOnly;

    private float ValuesNoteHeight => _loadingValues || _pageValuesOnly || _valuesTruncated ? NoteHeight : 0;

    /// <summary>The distinct values to list now; with a server that lists them, none until they arrive.</summary>
    private IReadOnlyList<KumikoFilterValue> LoadValues()
    {
        if (_dataSource.HasServerDistinctValues)
        {
            _loadingValues = true;
            _ = LoadServerValuesAsync();
            if (_loadingValues) return Array.Empty<KumikoFilterValue>();
            return _serverValues!;
        }
        return LoadLocalValues();
    }

    private IReadOnlyList<KumikoFilterValue>? _serverValues;

    private IReadOnlyList<KumikoFilterValue> LoadLocalValues()
    {
        _pageValuesOnly = _dataSource.PagingOrNull?.Mode == KumikoPagingMode.Server || _dataSource.IsVirtualActive;
        var values = _dataSource.GetFilterValues(_column);
        return _pageValuesOnly ? WithSelectedValues(values) : values;
    }

    /// <summary>A chosen value need not be in an incomplete list: keep it there, so OK does not drop it from the filter.</summary>
    private IReadOnlyList<KumikoFilterValue> WithSelectedValues(IReadOnlyList<KumikoFilterValue> values)
    {
        if (_column.ActiveFilter?.SelectedValues is not { Count: > 0 } selected) return values;

        var known = new HashSet<string>(values.Select(v => v.Value), _dataSource.Comparer.TextComparer);
        var all = values.ToList();
        foreach (string value in selected)
            if (known.Add(value)) all.Add(new KumikoFilterValue(value, value));
        return all;
    }

    private async Task LoadServerValuesAsync()
    {
        IReadOnlyList<KumikoFilterValue> values;
        try
        {
            // Resumes on the UI thread when there is a context.
            var result = await _dataSource.GetServerDistinctValuesAsync(_column);
            values = _dataSource.GetFilterValues(_column, result.Values.Select(v => v.Text!).Distinct().ToList());
            _valuesTruncated = result.IsTruncated;
            if (_valuesTruncated) values = WithSelectedValues(values);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            values = LoadLocalValues(); // better the loaded values than none; the note says so
        }
        _loadingValues = false;
        _serverValues = values;
        if (_valuesShown)
        {
            ShowValues(values);
            _searchDirty = _search.Text.Length > 0;
            Resize();
            InvalidateVisual();
        }
    }

    private bool _valuesShown; // the constructor's list is in place

    private static KumikoRect NoteBounds(KumikoRect list) => new(list.X + 4, list.Bottom, list.Width - 8, NoteHeight);

    private void DrawValuesNote(IDrawingContext ctx, KumikoRect list)
    {
        if (ValuesNote is not { } note) return;
        ctx.DrawTextInRect(note, NoteBounds(list),
            Paints.Get(color: PlaceholderColor, font: SmallFont, isAntiAlias: true), KumikoTextAlignment.Left,
            KumikoVerticalAlignment.Center);
    }
}
