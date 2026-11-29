![KumikoUI](https://raw.githubusercontent.com/TheEightBot/KumikoUI/main/images/logo.png)

# KumikoUI.Data

[![NuGet](https://img.shields.io/nuget/v/KumikoUI.Data.svg)](https://www.nuget.org/packages/KumikoUI.Data)
[![Downloads](https://img.shields.io/nuget/dt/KumikoUI.Data.svg)](https://www.nuget.org/packages/KumikoUI.Data)
[![License: MIT](https://img.shields.io/github/license/TheEightBot/KumikoUI.svg)](https://github.com/TheEightBot/KumikoUI/blob/main/LICENSE)

KumikoUI.Data shows `DataTable` data in a KumikoUI grid. Bind a `DataView` (the table's `DefaultView`, or a view with its own `RowFilter` and `Sort`) and its cells read, sort, filter, group, summarize and edit like any other row; rows added to, deleted from and edited in the table appear at once. It works with every KumikoUI host (.NET MAUI, Uno Platform, or your own) and targets `net10.0`.

It is a separate package so that apps that do not use `System.Data` do not carry it: KumikoUI.Core has no reference to it. The package itself uses no reflection and is trimming and Native AOT safe.

Use the same version as your other KumikoUI packages: they are released together. Release notes: [CHANGELOG](https://github.com/TheEightBot/KumikoUI/blob/main/CHANGELOG.md).

## Quick start

```csharp
using System.Data;
using KumikoUI.Core.Models;
using KumikoUI.Data;

// Once at startup: registers the DataRowView accessor with KumikoAccessorRegistry.
KumikoDataTable.Use();

var table = new DataTable("Orders");
table.Columns.Add("Customer", typeof(string));
table.Columns.Add("Qty", typeof(int));
table.Columns.Add("Shipped", typeof(DateTime));
table.Rows.Add("Alice", 3, new DateTime(2026, 3, 1));

// One column per DataColumn (or declare them: PropertyName is the column name).
var source = new KumikoSource();
source.SetColumns(KumikoDataTable.ColumnsFor(table));
source.SetItems(table.DefaultView);   // in an app: grid.ItemsSource = table.DefaultView

table.Rows.Add("Bob", 1, DBNull.Value);   // appears in the grid at once
```

In an app, add `KumikoDataTable.ColumnsFor(table)` to the grid's `Columns` and set `ItemsSource` to `table.DefaultView`. A `DataTable` itself is not a list, so bind its view.

## What you get

- **Cells.** A column's `PropertyName` names the `DataColumn` (exact name first, then ignoring case). `DBNull` shows as an empty cell; a column the table does not have reads as empty. One accessor serves every table, whatever its schema.
- **Live updates.** The grid observes the view's `ListChanged` event: added and deleted rows, edits made in code, the view's own `Sort` and `RowFilter`, and `Clear` / `Load` / `Merge` appear in the grid.
- **Editing.** An edit is converted to the column's `DataType` in the table's `Locale` (blank text stores `DBNull`), written to the row and committed with `EndEdit`. When the table refuses it (a read-only column, a null where `AllowDBNull` is false, a unique or foreign-key constraint, text that is not a number) the edit is canceled and the table's message shows as the cell's error. Column errors the app sets with `DataRow.SetColumnError` show as validation errors. An edit the app began itself (`BeginEdit`, or a row from `AddNew`) is left for the app to end.
- **Columns.** `ColumnsFor(table)` maps `ColumnName` to `PropertyName` and `Key`, `Caption` to `Header`, `DataType` to the column type (Boolean, Numeric with `N0` or `N2`, DateTime, Date, Time, else Text), a nullable Boolean to a three-state check box, `ReadOnly` and computed (`Expression`) columns to read-only columns and `MappingType.Hidden` to a hidden column, and skips binary (`byte[]`) columns.

## Things to know

- **Selection follows the `DataRowView`.** A `DataView` keeps its `DataRowView` objects while their rows stay in the table, also when its `Sort` or `RowFilter` changes, so the selection and the current cell survive edits, additions, re-sorting and deletions of other rows. Rows that leave the view leave the selection, and `Clear` followed by a reload creates new `DataRowView`s, so the selection is lost then.
- **Row drag and drop** (`AllowRowDragDrop`) does not apply: a `DataView` cannot insert an existing row at another position, so `ReorderRow` returns `NotSupportedSource` and leaves the rows alone.
- **Generated columns** (`AutoGenerateColumns`) do not apply to `DataRowView` rows, whose columns depend on the table: use `ColumnsFor`.
- **Trimming and Native AOT.** Reading, editing, sorting and filtering in the grid publish without warnings. In `System.Data` itself, setting `DataView.RowFilter` and creating computed columns (`DataColumn.Expression`) are marked `RequiresUnreferencedCode`, so an app that uses them in a trimmed or Native AOT publish gets that warning from its own call (filter in the grid instead, with column filters or `SetFilter`).

## Documentation

- [Data binding in the README](https://github.com/TheEightBot/KumikoUI#datatable-and-dataview)
- [Full documentation and samples](https://github.com/TheEightBot/KumikoUI#readme)
- [Versioning policy](https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md)
- [Issues](https://github.com/TheEightBot/KumikoUI/issues)
