using System.Data;
using KumikoUI.Core.Models;
using KumikoUI.Data;
using SampleApp.Shared;

namespace SampleApp.Maui;

/// <summary>
/// Data table (#362): a <see cref="DataTable"/> shown through its <see cref="DataView"/> with the KumikoUI.Data package
/// (<see cref="KumikoDataTable.Use"/> runs in <c>MauiProgram</c>). The columns come from
/// <see cref="KumikoDataTable.ColumnsFor"/>; the buttons change the table in code, and the grid follows through the
/// view's <c>ListChanged</c>. Edits made in the grid are written to the rows.
/// </summary>
public partial class DataTablePage : ContentPage
{
    private readonly DataTable _table = DataTableData.Orders();
    private readonly DataView _view;

    public DataTablePage()
    {
        InitializeComponent();
        _view = _table.DefaultView;

        foreach (var column in KumikoDataTable.ColumnsFor(_table))
        {
            column.Width = column.PropertyName switch
            {
                "Customer" or "Product" => 140,
                "Ordered" => 160,
                _ => 100,
            };
            kumiko.Columns.Add(column);
        }
        kumiko.ItemsSource = _view;

        _table.RowChanged += (_, _) => UpdateStatus();
        _table.RowDeleted += (_, _) => UpdateStatus();
        UpdateStatus();
    }

    private void OnAddClicked(object? sender, EventArgs e) => DataTableData.AddOrder(_table);

    private void OnDeleteClicked(object? sender, EventArgs e)
    {
        if (kumiko.SelectedItem is DataRowView row) row.Row.Delete();
    }

    private void OnIncrementClicked(object? sender, EventArgs e)
    {
        if ((kumiko.SelectedItem as DataRowView ?? (_view.Count > 0 ? _view[0] : null)) is { } row)
            row.Row["Qty"] = (row.Row["Qty"] as int? ?? 0) + 1;
    }

    // The view's own sort: the view raises a reset, and the selection stays on its rows.
    private void OnSortClicked(object? sender, EventArgs e)
    {
        _view.Sort = _view.Sort switch
        {
            "" => "Qty DESC",
            "Qty DESC" => "Customer, Ordered",
            _ => "",
        };
        sortButton.Text = "View sort: " + (_view.Sort.Length == 0 ? "none" : _view.Sort);
    }

    private void OnRejectClicked(object? sender, EventArgs e)
    {
        _table.RejectChanges();
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        int added = 0, modified = 0, deleted = 0;
        foreach (DataRow row in _table.Rows)
        {
            switch (row.RowState)
            {
                case DataRowState.Added: added++; break;
                case DataRowState.Modified: modified++; break;
                case DataRowState.Deleted: deleted++; break;
            }
        }
        statusLabel.Text = $"{_view.Count} rows in the view; pending changes: {added} added, {modified} modified, {deleted} deleted";
    }
}
