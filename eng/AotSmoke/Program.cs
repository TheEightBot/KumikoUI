using KumikoUI.Core;
using KumikoUI.Core.Data;
using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Data;
using KumikoUI.Export.Excel;
using KumikoUI.SkiaSharp;
using SkiaSharp;

// Exercises the grid engine end to end under Native AOT: columns resolved through generated accessors, sorting,
// filtering, grouping, summaries, selection and one frame rendered to an SKSurface. Any failed check exits non-zero.

const int RowCount = 200;
const int Width = 640;
const int Height = 360;

var items = Enumerable.Range(0, RowCount).Select(i => new Employee
{
    Name = $"Employee {i:000}",
    Department = (i % 4) switch { 0 => "Sales", 1 => "Support", 2 => "Engineering", _ => "Finance" },
    Salary = 40_000 + (i * 37 % 60) * 1_000,
    Hired = new DateTime(2020, 1, 1).AddDays(i),
    Active = i % 3 != 0,
}).ToList();

var name = new KumikoColumn { Header = "Name", PropertyName = nameof(Employee.Name), Width = 140 };
var department = new KumikoColumn { Header = "Department", PropertyName = nameof(Employee.Department), Width = 120 };
var salary = new KumikoColumn
{
    Header = "Salary", PropertyName = nameof(Employee.Salary), Width = 100,
    ColumnType = KumikoColumnType.Numeric, Format = "C0",
};
var hired = new KumikoColumn
{
    Header = "Hired", PropertyName = nameof(Employee.Hired), Width = 100,
    ColumnType = KumikoColumnType.Date, Format = "yyyy-MM-dd",
};
var active = new KumikoColumn
{
    Header = "Active", PropertyName = nameof(Employee.Active), Width = 70, ColumnType = KumikoColumnType.Boolean,
};
// A column with an explicit delegate instead of a property name: needs no accessor at all.
var initials = new KumikoColumn
{
    Header = "Initials", Width = 80,
    ValueAccessor = item => ((Employee)item).Name[..1],
};

var source = new KumikoSource();
source.SetColumns(new[] { name, department, salary, hired, active, initials });
source.SetItems(items);

Check(source.RowCount == RowCount, $"expected {RowCount} rows, got {source.RowCount}");
Check(Equals(source.GetCellValue(5, name), "Employee 005"), "generated accessor read the Name property");
Check(Equals(source.GetCellValue(5, initials), "E"), "column delegate read the initials");

// Sort descending by salary: the first row holds the maximum.
source.SetSort(salary, KumikoSortDirection.Descending);
var maxSalary = items.Max(e => e.Salary);
Check(Equals(source.GetCellValue(0, salary), maxSalary), "descending sort puts the highest salary first");

// Filter to one department.
source.SetColumnFilter(department, new FilterDescription(department)
{
    Condition1 = new FilterCondition { TextOperator = TextFilterOperator.Equals, Value = "Engineering" },
});
Check(source.RowCount == items.Count(e => e.Department == "Engineering"), "text filter keeps only Engineering rows");

// Group, summarize and render, with a selection.
source.AddGroupDescription(new GroupDescription(nameof(Employee.Department)));
source.AddTableSummaryRow(new TableSummaryRow
{
    Name = "Total", Title = "Total", Position = SummaryPosition.Bottom,
    Columns = { new SummaryColumnDescription(nameof(Employee.Salary), SummaryType.Sum) },
});
Check(source.IsGroupingActive, "grouping is active");

// CSV export (#323): the filtered, grouped rows streamed to a stream, read through the generated accessors.
// A console app has no synchronization context: block instead of awaiting, so the rest of the smoke stays on the
// thread the source is attached to.
using var csvStream = new MemoryStream();
source.ExportToCsvAsync(csvStream, csv: new KumikoCsvOptions { EmitByteOrderMark = false }).GetAwaiter().GetResult();
string csvText = System.Text.Encoding.UTF8.GetString(csvStream.ToArray());
Check(csvText == source.ExportToCsvString(), "the streamed CSV equals the CSV string");
var csvLines = csvText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
int engineers = items.Count(e => e.Department == "Engineering");
Check(csvLines.Length == 1 + 1 + engineers + 1, "CSV has a header, a group header, the filtered rows and the table summary");
Check(csvLines[0] == "Name,Department,Salary,Hired,Active,Initials", "CSV header row");
Check(csvLines[1].StartsWith("Department: Engineering (", StringComparison.Ordinal), "CSV group header row");

// Excel export (#324): the same rows as an .xlsx workbook, written through ZipArchive and read back here.
using var xlsxStream = new MemoryStream();
source.ExportToExcelAsync(xlsxStream, xlsx: new KumikoXlsxOptions { SheetName = "Engineering", UseGridColors = true, Title = "AOT smoke" })
    .GetAwaiter().GetResult();
using (var zip = new System.IO.Compression.ZipArchive(new MemoryStream(xlsxStream.ToArray()), System.IO.Compression.ZipArchiveMode.Read))
{
    Check(zip.GetEntry("xl/styles.xml") != null && zip.GetEntry("docProps/core.xml") != null, "the workbook has its styles and document properties");
    using var sheetReader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
    string sheetXml = sheetReader.ReadToEnd();
    Check(sheetXml.Split("<row ").Length - 1 == csvLines.Length, "the sheet has as many rows as the CSV");
    Check(sheetXml.Contains("<t>Name</t>", StringComparison.Ordinal), "the sheet has the header row");
    Check(sheetXml.Contains("<t>Department: Engineering (", StringComparison.Ordinal), "the sheet has the group header row");
    Check(sheetXml.Contains("outlineLevel=\"1\"", StringComparison.Ordinal), "grouped rows are outlined");
    Check(sheetXml.Contains("t=\"b\"", StringComparison.Ordinal), "booleans are typed");
    Check(sheetXml.Contains("state=\"frozen\"", StringComparison.Ordinal) && sheetXml.Contains("<autoFilter ", StringComparison.Ordinal),
        "the header is frozen and filterable");
}

// Save the layout as JSON (System.Text.Json source generation) and restore it onto a fresh source.
source.SetDisplayIndex(active, 0);
string layoutJson = KumikoLayoutState.Capture(source).ToJson();
var restored = new KumikoSource();
restored.SetColumns(new[]
{
    new KumikoColumn { Header = "Name", PropertyName = nameof(Employee.Name) },
    new KumikoColumn { Header = "Department", PropertyName = nameof(Employee.Department) },
    new KumikoColumn { Header = "Salary", PropertyName = nameof(Employee.Salary), ColumnType = KumikoColumnType.Numeric },
    new KumikoColumn { Header = "Hired", PropertyName = nameof(Employee.Hired), ColumnType = KumikoColumnType.Date },
    new KumikoColumn { Header = "Active", PropertyName = nameof(Employee.Active), ColumnType = KumikoColumnType.Boolean },
});
restored.SetItems(items);
KumikoLayoutState.FromJson(layoutJson).ApplyTo(restored);
Check(restored.Columns[0].PropertyName == nameof(Employee.Active), "the restored layout keeps the column order");
Check(restored.RowCount == source.RowCount, "the restored layout keeps the sort, filter and grouping");
Check(KumikoLayoutState.Capture(restored).ToJson() == layoutJson, "the layout JSON round-trips");

var style = new KumikoStyle();
var scroll = new ScrollState { ViewportWidth = Width, ViewportHeight = Height };
var selection = new KumikoSelectionModel(source);
selection.HandleRowSelection(1, shift: false, control: false);

using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
Check(surface is not null, "SKSurface could be created (SkiaSharp native library loaded)");
surface!.Canvas.Clear(SKColors.White);
using (var ctx = new SkiaDrawingContext(surface.Canvas))
{
    new KumikoRenderer().Render(ctx, source, scroll, selection, style);
}

// The frame must contain more than the white background.
using var snapshot = surface.Snapshot();
using var bitmap = SKBitmap.FromImage(snapshot);
var distinct = new HashSet<uint>();
for (var y = 0; y < Height && distinct.Count < 8; y += 3)
{
    for (var x = 0; x < Width && distinct.Count < 8; x += 3)
    {
        distinct.Add((uint)bitmap.GetPixel(x, y));
    }
}

Check(distinct.Count > 1, "the rendered frame is not blank");

// Generated columns (#315): metadata from the [KumikoGridItem] generator, DataAnnotations read at compile time.
var generatedColumns = KumikoColumnFactory.FromType(typeof(Employee));
Check(generatedColumns.Select(c => c.PropertyName).SequenceEqual(new[] { "Salary", "Name", "Department", "Hired", "Active" }),
    "generated columns follow [Display(Order)], then declaration order");
Check(generatedColumns[0].Header == "Pay" && generatedColumns[0].Format == "C0" && generatedColumns[0].ColumnType == KumikoColumnType.Numeric,
    "generated Salary column uses [Display] and [DisplayFormat]");
Check(generatedColumns[3].ColumnType == KumikoColumnType.DateTime && generatedColumns[4].ColumnType == KumikoColumnType.Boolean,
    "generated DateTime and Boolean columns");

// DataTable rows (#362): a DataView read through the DataRowView provider, edited, sorted and filtered by the grid,
// with the view's ListChanged reaching the source.
KumikoDataTable.Use();
var table = new System.Data.DataTable("Orders");
table.Columns.Add("Id", typeof(int));
table.Columns.Add("Customer", typeof(string));
table.Columns.Add("Qty", typeof(int));
for (int i = 0; i < 50; i++) table.Rows.Add(i, $"Customer {i % 5}", i % 7);
var tableSource = new KumikoSource();
var tableColumns = KumikoDataTable.ColumnsFor(table);
tableSource.SetColumns(tableColumns);
tableSource.SetItems(table.DefaultView);
var qtyColumn = tableColumns.Single(c => c.PropertyName == "Qty");
var customerColumn = tableColumns.Single(c => c.PropertyName == "Customer");
Check(qtyColumn.ColumnType == KumikoColumnType.Numeric && qtyColumn.Format == "N0", "ColumnsFor maps an int column to a Numeric N0 column");
Check(tableSource.RowCount == 50 && Equals(tableSource.GetCellValue(3, customerColumn), "Customer 3"), "DataRowView cells read through the provider");
Check(tableSource.SetCellValue(0, qtyColumn, "40") && Equals(table.Rows[0]["Qty"], 40), "a DataRowView edit converts and writes the value");
Check(!tableSource.SetCellValue(0, qtyColumn, "not a number") && Equals(table.Rows[0]["Qty"], 40), "a value that does not convert is refused");
tableSource.SetSort(qtyColumn, KumikoSortDirection.Descending);
Check(Equals(tableSource.GetCellValue(0, qtyColumn), 40), "the grid sorts DataRowView cells");
tableSource.SetColumnFilter(customerColumn, new FilterDescription(customerColumn)
{
    Condition1 = new FilterCondition { TextOperator = TextFilterOperator.Equals, Value = "Customer 1" },
});
Check(tableSource.RowCount == 10, "the grid filters DataRowView cells");
table.Rows.Add(50, "Customer 1", 1);
Check(tableSource.RowCount == 11, "a row added to the table appears (ListChanged)");
// DataView.RowFilter (and DataColumn.Expression) are RequiresUnreferencedCode in System.Data; the view's Sort is not.
tableSource.ClearSort();
table.DefaultView.Sort = "Id DESC";
Check(Equals(tableSource.GetCellValue(0, tableColumns.Single(c => c.PropertyName == "Id")), 50),
    "the view's own Sort applies (ListChanged reset)");

Console.WriteLine($"AOT smoke OK: {source.RowCount} visible rows, {distinct.Count}+ distinct colors in the frame.");
return 0;

static void Check(bool condition, string what)
{
    if (!condition)
    {
        Console.Error.WriteLine($"AOT smoke FAILED: {what}");
        Environment.Exit(1);
    }
}

/// <summary>A row type with generated accessors, as an app on Native AOT would declare it.</summary>
[KumikoGridItem]
internal sealed class Employee
{
    public string Name { get; set; } = "";

    public string Department { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Display(Name = "Pay", Order = 0)]
    [System.ComponentModel.DataAnnotations.DisplayFormat(DataFormatString = "{0:C0}")]
    public int Salary { get; set; }

    public DateTime Hired { get; set; }

    public bool Active { get; set; }
}
