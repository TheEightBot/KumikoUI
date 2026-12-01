using KumikoUI.Core;
using KumikoUI.Core.Data;
using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Data;
using KumikoUI.Export.Excel;
using KumikoUI.SkiaSharp;
using KumikoUI.SkiaSharp.Export;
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

// PDF export (#340): the same rows as paginated PDF pages drawn through SkiaSharp's PDF backend.
using (var pdfStream = new MemoryStream())
{
    source.ExportToPdfAsync(pdfStream, pdf: new KumikoPdfOptions
    {
        Header = "{title}",
        Metadata = new KumikoPdfMetadata { Title = "AOT smoke" },
        Style = KumikoPdfStyle.FromGridStyle(new KumikoStyle()),
    }).GetAwaiter().GetResult();
    byte[] pdfBytes = pdfStream.ToArray();
    string pdfText = System.Text.Encoding.Latin1.GetString(pdfBytes);
    Check(pdfText.StartsWith("%PDF-", StringComparison.Ordinal), "the PDF starts with its header");
    Check(pdfText.TrimEnd().EndsWith("%%EOF", StringComparison.Ordinal), "the PDF is complete");
    Check(pdfText.Contains("/Type /Page", StringComparison.Ordinal) && pdfText.Contains("/FontFile", StringComparison.Ordinal),
        "the PDF has pages with an embedded font");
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

// DataAnnotations validation (#352): generated validators construct the attributes, so no attribute is read through
// reflection. An attribute whose constructor needs unreferenced code ([MaxLength]) is guarded by the reflection switch.
var order = new AnnotatedOrder();
var orderSource = new KumikoSource { Culture = System.Globalization.CultureInfo.InvariantCulture };
var orderCode = new KumikoColumn { Header = "Code", PropertyName = nameof(AnnotatedOrder.Code) };
var orderQuantity = new KumikoColumn { Header = "Qty", PropertyName = nameof(AnnotatedOrder.Quantity), ColumnType = KumikoColumnType.Numeric };
var orderShipped = new KumikoColumn { Header = "Shipped", PropertyName = nameof(AnnotatedOrder.Shipped), ColumnType = KumikoColumnType.Boolean };
var orderNote = new KumikoColumn { Header = "Note", PropertyName = nameof(AnnotatedOrder.Note) };
orderSource.SetColumns(new[] { orderCode, orderQuantity, orderShipped, orderNote });
orderSource.SetItems(new[] { order });
var session = new KumikoUI.Core.Editing.EditSession { AnnotationValidation = KumikoUI.Core.Editing.KumikoAnnotationValidation.On };
var refusals = new List<string>();
session.ValidationFailed += (_, e) => refusals.Add(e.Message ?? "");

bool CommitText(KumikoColumn column, string text)
{
    session.BeginEdit(0, orderSource.Columns.ToList().IndexOf(column), column, orderSource, new KumikoRect(0, 0, 100, 30));
    ((KumikoUI.Core.Components.DrawnTextBox)session.ActiveEditor!).Text = text;
    bool committed = session.CommitEdit(orderSource);
    if (!committed) session.CancelEdit();
    return committed;
}

Check(!KumikoUI.Core.Data.KumikoAccessorRegistry.IsReflectionPropertyAccessSupported, "reflection property access is off under Native AOT");
Check(!CommitText(orderQuantity, "0") && order.Quantity == 5, "[Range] refuses 0 before the item is written");
Check(refusals[^1] == "The field Quantity ordered must be between 1 and 99.", "[Range] message uses [Display(Name)]");
Check(!CommitText(orderCode, "") && refusals[^1] == "A code is required.", "[Required] refuses an empty code");
Check(!CommitText(orderCode, "abc") && refusals[^1] == "Codes are three digits.", "[RegularExpression] refuses letters");
Check(!CommitText(orderCode, "12345") && order.Code == "100", "[StringLength] refuses a long code");
session.ToggleBooleanCell(0, 2, orderShipped, orderSource);
Check(!order.Shipped && refusals[^1] == "Shipped needs a code over 100.", "a custom attribute refuses a Boolean toggle");
Check(CommitText(orderCode, "200") && order.Code == "200", "a valid code commits");
session.ToggleBooleanCell(0, 2, orderShipped, orderSource);
Check(order.Shipped, "the custom attribute accepts the toggle once the code allows it");
Check(CommitText(orderNote, "longer than five"), "[MaxLength] needs unreferenced code, so it is not checked under Native AOT");

// Dictionary, ExpandoObject and DynamicObject rows (#361): read by key through the built-in reflection-free providers
// (reflection property access is off in this publish), with columns built by FromDictionaries.
var expandoRow = new System.Dynamic.ExpandoObject();
var expandoEntries = (IDictionary<string, object?>)expandoRow;
expandoEntries["Product"] = "Widget";
expandoEntries["Qty"] = 7;
expandoEntries["Price"] = 2.5m;
var dictionaryRows = new List<object>
{
    new Dictionary<string, object?> { ["Product"] = "Bolt", ["Qty"] = 40, ["Price"] = 0.25m },
    new Dictionary<string, object?> { ["Product"] = "Nut", ["Qty"] = 12 },
    expandoRow,
    new SmokeBag { ["Product"] = "Gear", ["Qty"] = 3, ["Price"] = 9m },
};
var dictionaryColumns = KumikoColumnFactory.FromDictionaries(dictionaryRows);
Check(dictionaryColumns.Select(c => c.PropertyName).SequenceEqual(new[] { "Product", "Qty", "Price" }), "FromDictionaries finds the keys in order");
Check(dictionaryColumns[1].ColumnType == KumikoColumnType.Numeric, "FromDictionaries infers a numeric column");
var dictionarySource = new KumikoSource();
dictionarySource.SetColumns(dictionaryColumns);
dictionarySource.SetItems(dictionaryRows);
var qtyColumn = dictionaryColumns[1];
dictionarySource.SetSort(qtyColumn, KumikoSortDirection.Descending);
Check(Equals(dictionarySource.GetCellValue(0, dictionaryColumns[0]), "Bolt"), "dictionary rows sort by a key");
Check(dictionarySource.SetCellValue(0, qtyColumn, "41") && Equals(((Dictionary<string, object?>)dictionaryRows[0])["Qty"], 41),
    "an edit converts text to the entry's type");
qtyColumn.ValueType = typeof(int);
int gearRow = dictionarySource.IndexOfItem(dictionaryRows[3]);
Check(dictionarySource.SetCellValue(gearRow, qtyColumn, "5") && Equals(((SmokeBag)dictionaryRows[3])["Qty"], 5),
    "a DynamicObject member is written through TrySetMember");
Check(Equals(dictionarySource.GetCellValue(dictionarySource.IndexOfItem(expandoRow), dictionaryColumns[0]), "Widget"),
    "an ExpandoObject row reads by key");
dictionarySource.SetColumnFilter(qtyColumn, new FilterDescription(qtyColumn)
{
    Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 6.0 },
});
Check(dictionarySource.RowCount == 3, "dictionary rows filter by a numeric key");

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
var tableQtyColumn = tableColumns.Single(c => c.PropertyName == "Qty");
var customerColumn = tableColumns.Single(c => c.PropertyName == "Customer");
Check(tableQtyColumn.ColumnType == KumikoColumnType.Numeric && tableQtyColumn.Format == "N0", "ColumnsFor maps an int column to a Numeric N0 column");
Check(tableSource.RowCount == 50 && Equals(tableSource.GetCellValue(3, customerColumn), "Customer 3"), "DataRowView cells read through the provider");
Check(tableSource.SetCellValue(0, tableQtyColumn, "40") && Equals(table.Rows[0]["Qty"], 40), "a DataRowView edit converts and writes the value");
Check(!tableSource.SetCellValue(0, tableQtyColumn, "not a number") && Equals(table.Rows[0]["Qty"], 40), "a value that does not convert is refused");
tableSource.SetSort(tableQtyColumn, KumikoSortDirection.Descending);
Check(Equals(tableSource.GetCellValue(0, tableQtyColumn), 40), "the grid sorts DataRowView cells");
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

// Expression and unbound columns (#378): parsed and evaluated without runtime code generation, properties read
// through the generated accessors; sorted, grouped and summarized by key.
var bonus = new KumikoColumn { Header = "Bonus", Key = "Bonus", Expression = "Active ? Salary * 0.1 : 0", ColumnType = KumikoColumnType.Numeric };
var label = new KumikoColumn { Header = "Label", Key = "Label", Expression = "Name + ' (' + Department + ')'" };
var note = new KumikoColumn { Header = "Note", Key = "Note", IsUnbound = true };
var computed = new KumikoSource();
computed.SetColumns(new[] { name, bonus, label, note });
computed.SetItems(items);
note.SetUnboundValue(items[1], "first");
Check(Equals(computed.GetCellValue(1, bonus), items[1].Salary * 0.1m), "expression column computes in decimal through generated accessors");
Check(Equals(computed.GetCellValue(0, bonus), 0), "expression column takes the conditional's false branch");
Check(Equals(computed.GetCellValue(2, label), "Employee 002 (Engineering)"), "expression column concatenates text");
Check(Equals(computed.GetCellValue(1, note), "first"), "unbound column reads its stored value");
computed.SetSort(bonus, KumikoSortDirection.Descending);
Check(Equals(computed.GetCellValue(0, bonus), items.Where(e => e.Active).Max(e => e.Salary) * 0.1m), "sort by an expression column");
computed.AddGroupDescription(new GroupDescription("Bonus") { KeySelector = v => v is decimal d && d > 0 });
computed.AddTableSummaryRow(new TableSummaryRow { Name = "Bonus", Columns = { new SummaryColumnDescription("Bonus", SummaryType.Sum) } });
Check(Equals(computed.ComputedBottomSummaries[0].RawValues["Bonus"], items.Where(e => e.Active).Sum(e => e.Salary * 0.1m)),
    "summary of an expression column by its key");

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

/// <summary>A row type whose rules are DataAnnotations attributes (#352).</summary>
[KumikoGridItem]
internal sealed class AnnotatedOrder
{
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "A code is required.")]
    [System.ComponentModel.DataAnnotations.StringLength(4)]
    [System.ComponentModel.DataAnnotations.RegularExpression("^[0-9]+$", ErrorMessage = "Codes are three digits.")]
    public string Code { get; set; } = "100";

    [System.ComponentModel.DataAnnotations.Range(1, 99)]
    [System.ComponentModel.DataAnnotations.Display(Name = "Quantity ordered")]
    public int Quantity { get; set; } = 5;

    [ShippableAttribute]
    public bool Shipped { get; set; }

    // The attribute's own constructor needs unreferenced code, so applying it warns (IL2026) here, in the app's code;
    // that warning is the app's to judge and is suppressed. The generated validator adds none: it constructs the
    // attribute only behind the reflection feature switch, which the trimmer removes.
    [System.ComponentModel.DataAnnotations.MaxLength(5)]
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2026",
        Justification = "The smoke test checks that the generated validator adds no warning of its own.")]
    public string Note { get; set; } = "";
}

/// <summary>A custom rule that reads another property of the item through the validation context.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class ShippableAttribute : System.ComponentModel.DataAnnotations.ValidationAttribute
{
    protected override System.ComponentModel.DataAnnotations.ValidationResult? IsValid(
        object? value, System.ComponentModel.DataAnnotations.ValidationContext validationContext) =>
        value is true && validationContext.ObjectInstance is AnnotatedOrder { Code: "100" }
            ? new System.ComponentModel.DataAnnotations.ValidationResult($"{validationContext.DisplayName} needs a code over 100.")
            : System.ComponentModel.DataAnnotations.ValidationResult.Success;
}

/// <summary>A DynamicObject property bag, read through TryGetMember/TrySetMember without call sites.</summary>
internal sealed class SmokeBag : System.Dynamic.DynamicObject
{
    private readonly Dictionary<string, object?> _members = new();

    // The framework marks the DynamicObject constructor RequiresDynamicCode because a DynamicObject is usually used
    // through `dynamic` call sites. This row never is: KumikoUI calls TryGetMember/TrySetMember directly, which this
    // smoke test proves under Native AOT. An app with DynamicObject rows makes the same call for its own type.
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("AOT", "IL3050",
        Justification = "The row is only read through TryGetMember/TrySetMember, never through dynamic call sites.")]
    public SmokeBag()
    {
    }

    public object? this[string name]
    {
        get => _members[name];
        set => _members[name] = value;
    }

    public override IEnumerable<string> GetDynamicMemberNames() => _members.Keys;

    public override bool TryGetMember(System.Dynamic.GetMemberBinder binder, out object? result) =>
        _members.TryGetValue(binder.Name, out result);

    public override bool TrySetMember(System.Dynamic.SetMemberBinder binder, object? value)
    {
        _members[binder.Name] = value;
        return true;
    }
}
