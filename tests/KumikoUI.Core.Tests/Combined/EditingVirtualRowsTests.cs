using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Virtualization;

namespace KumikoUI.Core.Tests.Combined;

/// <summary>
/// An edit that is open while a virtual source (#360) drops or reloads rows: the item being edited stays in its row until
/// the edit ends, and what would take it away commits the edit first. A value never goes to an item nobody has.
/// </summary>
public class EditingVirtualRowsTests
{
    private sealed class Row(int id)
    {
        public int Id { get; set; } = id;
        public string Name { get; set; } = "Row " + id;
    }

    private readonly KumikoSource _source = new() { Culture = System.Globalization.CultureInfo.InvariantCulture };
    private readonly FakeVirtualSource _rows = new(1000) { Item = i => new Row(i) };
    private readonly EditSession _edit = new();
    private readonly List<CellValueChangedEventArgs> _changed = new();
    private readonly List<KumikoRowEditEndedEventArgs> _ended = new();

    public EditingVirtualRowsTests()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        _source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Id", PropertyName = "Id", ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "Name", PropertyName = "Name" },
        });
        _source.Virtualization.PageSize = 10;
        _source.Virtualization.MaxCachedPages = 2;
        _source.Virtualization.PrefetchPages = 0;
        _source.Virtualization.ScrollDebounce = TimeSpan.Zero;
        _source.VirtualSource = _rows;
        Show(0);
        _edit.CellValueChanged += (_, e) => _changed.Add(e);
        _edit.RowEditEnded += (_, e) => _ended.Add(e);
    }

    private VirtualRowCacheProbe Cache => new(_source);

    /// <summary>A frame that shows the ten rows from <paramref name="first"/> on.</summary>
    private void Show(int first) => _source.VirtualRowsOrNull!.ObserveFrame(first, first + 9, 0);

    private readonly record struct VirtualRowCacheProbe(KumikoSource Source)
    {
        public string Name(int row) => Source.IsRowLoaded(row) ? ((Row)Source.GetItem(row)).Name : "-";
    }

    private Row Open(int row, string text)
    {
        var item = (Row)_source.GetItem(row);
        Assert.True(_edit.BeginEdit(row, 1, _source.Columns[1], _source, new KumikoRect(0, 0, 100, 30)));
        ((DrawnTextBox)_edit.ActiveEditor!).SelectAll();
        ((DrawnTextBox)_edit.ActiveEditor!).PasteText(text);
        return item;
    }

    /// <summary>A row edit with one committed cell and no open editor.</summary>
    private Row OpenRow(int row, string text)
    {
        _edit.RowEditMode = KumikoRowEditMode.Row;
        var item = Open(row, text);
        Assert.True(_edit.CommitEdit(_source));
        Assert.True(_edit.IsRowEditing);
        return item;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScrollingFarAway_KeepsTheEditedRow_AndTheOthersGo(bool rowEdit)
    {
        var item = rowEdit ? OpenRow(3, "new") : Open(3, "new");
        foreach (int first in new[] { 100, 200, 300, 400 }) Show(first);
        Assert.Same(item, _source.GetItem(3));

        Assert.True(rowEdit ? _edit.CommitRowEdit(_source) : _edit.CommitEdit(_source));
        Assert.Equal("new", item.Name);
        Assert.Equal(3, Assert.Single(_changed).RowIndex);
        Show(500);
        Show(600);
        Assert.False(_source.IsRowLoaded(3)); // nothing holds the page any longer
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AReload_LeavesTheEditedPageAlone_UntilTheEditEnds(bool rowEdit, bool refresh)
    {
        Show(5); // rows of two pages
        var item = rowEdit ? OpenRow(3, "new") : Open(3, "new");
        _rows.Item = i => new Row(i) { Name = "v2 " + i };
        if (refresh) _source.Refresh(); else _source.InvalidateRange(0, 20);
        Show(5);
        Assert.Same(item, _source.GetItem(3));
        Assert.Equal("v2 12", Cache.Name(12));

        bool reloadedBeforeTheApp = false;
        _edit.CellValueChanged += (_, _) => reloadedBeforeTheApp |= !rowEdit && !ReferenceEquals(_source.GetItem(3), item);
        _edit.RowEditEnded += (_, _) => reloadedBeforeTheApp |= !ReferenceEquals(_source.GetItem(3), item);
        Assert.True(rowEdit ? _edit.CommitRowEdit(_source) : _edit.CommitEdit(_source));
        Assert.Equal("new", item.Name);
        Assert.False(reloadedBeforeTheApp); // the app can save before the rows are asked for
        Show(5);
        Assert.Equal("v2 3", Cache.Name(3));
    }

    [Fact]
    public void ARequestThatIsOnItsWay_DoesNotReplaceTheEditedRow()
    {
        _rows.Immediate = false;
        _source.InvalidateRange(0, 10);
        var range = _rows.Ranges[^1];
        var item = Open(3, "new");
        _rows.Item = i => new Row(i) { Name = "v2 " + i };
        range.Return();
        Assert.Same(item, _source.GetItem(3));

        _rows.Immediate = true;
        _edit.CancelEdit();
        Show(0);
        Assert.Equal("v2 3", Cache.Name(3));
    }

    [Theory]
    [InlineData("sort", false)]
    [InlineData("sort", true)]
    [InlineData("filter", false)]
    [InlineData("filter", true)]
    [InlineData("page size", false)]
    [InlineData("page size", true)]
    [InlineData("gone", false)]
    [InlineData("gone", true)]
    [InlineData("source", false)]
    [InlineData("source", true)]
    public void WhatTakesTheRowAway_CommitsFirst(string what, bool rowEdit)
    {
        SynchronizationContext.SetSynchronizationContext(null); // the test runner has put its own in place: a new source captures it
        var item = rowEdit ? OpenRow(7, "new") : Open(7, "new");
        if (what == "sort") _source.ToggleSort(_source.Columns[0]);
        else if (what == "filter") _source.SetColumnFilter(_source.Columns[0], new FilterDescription(_source.Columns[0]) { SelectedValues = new HashSet<string> { "5" } });
        else if (what == "page size") _source.Virtualization.PageSize = 20;
        else if (what == "source") _source.VirtualSource = new FakeVirtualSource(5);
        else
        {
            _rows.Count = 5;
            _source.Refresh();
        }

        Assert.False(_edit.IsEditing);
        Assert.False(_edit.IsRowEditing);
        Assert.Equal("new", item.Name);
        Assert.Same(item, Assert.Single(_changed).Item);
        if (rowEdit) Assert.True(Assert.Single(_ended).Committed);
    }

    [Fact]
    public void ASortFromTheHandlerOfAnEditThatEndsForACount_IsNotOverwrittenByThatCount()
    {
        Open(7, "new");
        _edit.CellValueChanged += (_, _) =>
        {
            _rows.Count = 400;
            _source.ToggleSort(_source.Columns[0]);
        };
        _rows.Count = 5;
        _source.Refresh();
        Assert.Equal(400, _source.RowCount);
        Assert.False(_edit.IsEditing);
        Show(0);
        Assert.Equal("Row 0", Cache.Name(0));
    }

    [Fact]
    public void ARefusedValue_IsCanceled_WhenTheRowGoes()
    {
        _edit.CellValidator = (_, _, value) => value is "bad" ? CellValidationResult.Error("no") : CellValidationResult.Valid;
        var item = Open(7, "bad");
        _source.ToggleSort(_source.Columns[0]);
        Assert.False(_edit.IsEditing);
        Assert.Equal("Row 7", item.Name);
    }
}
