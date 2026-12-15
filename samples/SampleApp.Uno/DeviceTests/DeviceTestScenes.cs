#if KUMIKO_DEVICE_TESTS
#pragma warning disable KUMIKOEXP001, KUMIKOEXP002
using System.Collections;
using System.Globalization;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Uno;
using SampleApp.Shared;

namespace SampleApp.Uno.DeviceTests;

/// <summary>Builds the grids the device tests act on, and sets their options by name. Only what a driver asks for is turned on.</summary>
internal static class DeviceTestScenes
{
    /// <summary>The columns a scene may have, by key. Widths are fixed, so a driver sees the same layout on each target.</summary>
    private static KumikoColumn Column(string key) => key switch
    {
        "id" => new() { Header = "Id", PropertyName = nameof(DeviceTestRow.Id), ColumnType = KumikoColumnType.Numeric, Width = 60, IsReadOnly = true },
        "name" => new() { Header = "Name", PropertyName = nameof(DeviceTestRow.Name), Width = 140 },
        "dept" => new()
        {
            Header = "Department", PropertyName = nameof(DeviceTestRow.Department), Width = 130, ColumnType = KumikoColumnType.ComboBox,
            EditorItems = new[] { "Design", "Engineering", "Marketing", "Sales", "Support" },
        },
        "salary" => new()
        {
            Header = "Salary", PropertyName = nameof(DeviceTestRow.Salary), ColumnType = KumikoColumnType.Numeric, Format = "N0", Width = 100,
            TextAlignment = KumikoTextAlignment.Right,
        },
        "hired" => new() { Header = "Hired", PropertyName = nameof(DeviceTestRow.Hired), ColumnType = KumikoColumnType.Date, Format = "yyyy-MM-dd", Width = 120 },
        "active" => new() { Header = "Active", PropertyName = nameof(DeviceTestRow.Active), ColumnType = KumikoColumnType.Boolean, Width = 80 },
        "quantity" => new() { Header = "Quantity", PropertyName = nameof(DeviceTestRow.Quantity), ColumnType = KumikoColumnType.Numeric, Width = 90 },
        "notes" => new() { Header = "Notes", PropertyName = nameof(DeviceTestRow.Notes), Width = 120 },
        "site" => new() { Header = "Site", PropertyName = nameof(DeviceTestRow.Site), ColumnType = KumikoColumnType.Hyperlink, Width = 200, IsReadOnly = true },
        "trend" => new() { Header = "Trend", PropertyName = nameof(DeviceTestRow.Trend), ColumnType = KumikoColumnType.Sparkline, Width = 120, IsReadOnly = true },
        "wrapped" => new()
        {
            Header = "A header of several words that wraps", PropertyName = nameof(DeviceTestRow.Name), Width = 110, Key = "wrapped",
            HeaderTextWrap = KumikoTextWrap.Word,
        },
        "details" => (KumikoColumn)new KumikoRowDetailsColumn(), // the cast makes KumikoColumn the type of every new() above
        "hidden" => new() { Header = "Hidden notes", PropertyName = nameof(DeviceTestRow.Notes), Key = "hidden", IsVisible = false },
        _ => throw new ArgumentException($"No column '{key}'"),
    };

    /// <summary>The items and columns of a scene. <paramref name="source"/> picks the data behind the grid.</summary>
    public static FrameworkElement Create(string source, int rows, string[] columns, IReadOnlyDictionary<string, string> options)
    {
        FrameworkElement view;
        if (source is "folders" or "staff")
        {
            view = source == "folders"
                ? new KumikoTreeGrid { ChildrenPath = "Children", ItemsSource = TreeGridData.Folders() }
                : new KumikoTreeGrid { IdPath = "Id", ParentIdPath = "ManagerId", RootParentId = 0, IsExpandedByDefault = true, ItemsSource = TreeGridData.Staff() };
            var tree = (KumikoTreeGrid)view;
            tree.AllowSorting = true;
            tree.AllowFiltering = true;
            tree.GridDescription = "Device test tree";
            tree.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 240 });
            if (source == "folders")
                tree.Columns.Add(new KumikoColumn { Header = "Size", PropertyName = "Size", ColumnType = KumikoColumnType.Numeric, Width = 100 });
            else
                tree.Columns.Add(new KumikoColumn { Header = "Title", PropertyName = "Title", Width = 180 });
            return view;
        }

        var grid = new KumikoDataGrid { AllowSorting = true, AllowFiltering = true, GridDescription = "Device test grid" };
        if (source is "remote" or "virtual")
        {
            grid.Columns.Add(new KumikoColumn { Header = "Order", PropertyName = "Id", ColumnType = KumikoColumnType.Numeric, Width = 90, IsReadOnly = true });
            grid.Columns.Add(new KumikoColumn { Header = "Customer", PropertyName = "Customer", Width = 140 });
            grid.Columns.Add(new KumikoColumn { Header = "Region", PropertyName = "Region", Width = 110 });
            grid.Columns.Add(new KumikoColumn { Header = "Total", PropertyName = "Total", ColumnType = KumikoColumnType.Numeric, Format = "N2", Width = 110 });
        }
        else
        {
            foreach (string key in columns) grid.Columns.Add(Column(key));
            if (columns.Contains("details")) grid.RowDetailsRenderer = new KumikoFieldListRowDetails { Columns = grid.Columns.Where(c => !c.IsVisible).ToList() };
        }
        foreach (var (name, value) in options) Set(grid, name, value);
        switch (source)
        {
            case "remote": grid.RemoteSource = new RemoteQueryOrderService(rows) { Latency = TimeSpan.FromMilliseconds(50) }; break;
            case "virtual": grid.VirtualSource = new VirtualOrderService(); break;
            default: grid.ItemsSource = DeviceTestRow.CreateMany(rows); break;
        }
        // A pin needs the items
        foreach (var (name, value) in options) SetLate(grid, name, value);
        return grid;
    }

    private static bool Bool(string value) => bool.Parse(value);

    private static double Number(string value) => double.Parse(value, CultureInfo.InvariantCulture);

    private static T Enum<T>(string value) where T : struct, Enum => System.Enum.Parse<T>(value);

    private static KumikoColumn Find(KumikoDataGrid grid, string header) =>
        grid.Columns.FirstOrDefault(c => c.Header == header) ?? throw new ArgumentException($"No column with header '{header}'");

    /// <summary>Sets one option. A column's option is <c>Header.Option</c>.</summary>
    public static void Set(KumikoDataGrid grid, string name, string value)
    {
        int dot = name.IndexOf('.');
        if (dot > 0)
        {
            SetColumn(Find(grid, name[..dot]), name[(dot + 1)..], value);
            return;
        }
        switch (name)
        {
            case "AccessibilityTreeMode": grid.AccessibilityTreeMode = Enum<KumikoUI.Core.Accessibility.KumikoAccessibilityTreeMode>(value); break;
            case "AllowCellClearing": grid.AllowCellClearing = Bool(value); break;
            case "AllowColumnFreezing": grid.AllowColumnFreezing = Bool(value); break;
            case "AllowGroupingByDrag": grid.AllowGroupingByDrag = Bool(value); break;
            case "AllowHeaderKeyboardNavigation": grid.AllowHeaderKeyboardNavigation = Bool(value); break;
            case "AllowPasting": grid.AllowPasting = Bool(value); break;
            case "AllowRowDragDrop": grid.AllowRowDragDrop = Bool(value); break;
            case "AllowRowResize": grid.AllowRowResize = Bool(value); break;
            case "AllowSearchPanel": grid.AllowSearchPanel = Bool(value); break;
            case "AllowZoomGestures": grid.AllowZoomGestures = Bool(value); break;
            case "AnnounceChanges": grid.AnnounceChanges = Bool(value); break;
            case "AutoHeaderHeight": grid.AutoHeaderHeight = Bool(value); break;
            case "Bands":
                grid.ColumnBands.Add(new KumikoColumnBand { Key = "person", Header = "Person" });
                grid.ColumnBands.Add(new KumikoColumnBand { Key = "work", Header = "Work" });
                foreach (var column in grid.Columns)
                {
                    if (column.Header is "Name" or "Department") column.BandKey = "person";
                    else if (column.Header is "Salary" or "Quantity") column.BandKey = "work";
                }
                break;
            case "CellTooltipMode": grid.CellTooltipMode = Enum<KumikoUI.Core.Input.KumikoTooltipMode>(value); break;
            case "EditTriggers": grid.EditTriggers = Enum<EditTrigger>(value); break;
            case "FilterPanelVisibility": grid.FilterPanelVisibility = Enum<KumikoFilterPanelVisibility>(value); break;
            case "FollowSystemTheme": grid.FollowSystemTheme = Bool(value); break;
            case "FormatRules":
                Find(grid, "Salary").FormatRules.Add(new KumikoValueRule
                {
                    Operator = KumikoRuleOperator.GreaterOrEqual, Value = 1050m, Style = new KumikoCellStyle { BackgroundColor = new KumikoColor(1, 200, 100) },
                });
                Find(grid, "Quantity").FormatRules.Add(new KumikoDataBarRule { FillColor = new KumikoColor(2, 100, 200) });
                break;
            case "FrozenBottomRowCount": grid.FrozenBottomRowCount = (int)Number(value); break;
            case "FrozenRowCount": grid.FrozenRowCount = (int)Number(value); break;
            case "GridDescription": grid.GridDescription = value; break;
            case "GridSelectionMode": grid.GridSelectionMode = Enum<KumikoSelectionMode>(value); break;
            case "GridSelectionUnit": grid.GridSelectionUnit = Enum<KumikoSelectionUnit>(value); break;
            case "GroupBy": grid.DataSource.SetGroupDescriptions(value.Length == 0 ? null : value.Split(',').Select(p => new GroupDescription(p, Header(grid, p)))); break;
            case "HeaderHeight": grid.GridStyle = new KumikoStyle { HeaderHeight = (float)Number(value) }; break;
            case "IsColumnMenuEnabled": grid.IsColumnMenuEnabled = Bool(value); break;
            case "IsRowMenuEnabled": grid.IsRowMenuEnabled = Bool(value); break;
            case "IsUndoEnabled": grid.IsUndoEnabled = Bool(value); break;
            case "LockedRows": // the rows whose id is in the list cannot be edited
                var locked = value.Split(',').Select(int.Parse).ToHashSet();
                grid.CellReadOnlyResolver = (item, _) => item is DeviceTestRow row && locked.Contains(row.Id);
                break;
            case "MaxZoom": grid.MaxZoom = Number(value); break;
            case "NewRowPosition":
                grid.NewRowPosition = Enum<KumikoNewRowPosition>(value);
                // Full trimming takes the constructor away that the grid would find by itself
                if (OperatingSystem.IsBrowser()) grid.AddingNewItem += (_, e) => e.NewItem = new DeviceTestRow();
                break;
            case "PageSize": grid.PageSize = (int)Number(value); break;
            case "PageSizeOptions": grid.PageSizeOptions = value.Split(',').Select(int.Parse).ToList(); break;
            case "PagerPosition": grid.PagerPosition = Enum<KumikoPagerPosition>(value); break;
            case "EditCommitUnit": grid.EditCommitUnit = Enum<KumikoEditCommitUnit>(value); break;
            case "ShowColumnMenuButton": grid.ShowColumnMenuButton = Bool(value); break;
            case "ShowFilterRow": grid.ShowFilterRow = Bool(value); break;
            case "ShowGroupPanel": grid.ShowGroupPanel = Bool(value); break;
            case "ShowRowDragHandle": grid.ShowRowDragHandle = Bool(value); break;
            case "ShowSelectionColumn": grid.ShowSelectionColumn = Bool(value); break;
            case "ShowSkeletonRows": grid.ShowSkeletonRows = Bool(value); break;
            case "TextScale": grid.TextScale = Number(value); break;
            case "TextScaling": grid.TextScaling = Enum<KumikoTextScaling>(value); break;
            case "TooltipDelay": grid.TooltipDelay = TimeSpan.FromMilliseconds(Number(value)); break;
            case "Zoom": grid.ZoomFactor = Number(value); break;
            case "Culture":
                grid.DataSource.Strings = value.Length == 0 ? KumikoStrings.Default : KumikoStrings.ForCulture(CultureInfo.GetCultureInfo(value));
                break;
            case "PinTop" or "PinBottom": break; // SetLate
            default: throw new ArgumentException($"No option '{name}'");
        }
    }

    private static string Header(KumikoDataGrid grid, string property) => grid.Columns.First(c => c.PropertyName == property).Header;

    private static void SetLate(KumikoDataGrid grid, string name, string value)
    {
        if (name is not ("PinTop" or "PinBottom")) return;
        var items = ((IEnumerable)grid.ItemsSource!).Cast<object>().ToList();
        foreach (string index in value.Split(','))
            grid.Pin(items[int.Parse(index, CultureInfo.InvariantCulture)], name == "PinTop" ? KumikoPinPosition.Top : KumikoPinPosition.Bottom);
    }

    private static void SetColumn(KumikoColumn column, string option, string value)
    {
        switch (option)
        {
            case "FreezeMode": column.FreezeMode = Enum<ColumnFreezeMode>(value); break;
            case "IsReadOnly": column.IsReadOnly = Bool(value); break;
            case "SparklineKind": column.SparklineKind = Enum<KumikoSparklineKind>(value); break;
            case "ValueFlash": column.ValueFlash = Enum<KumikoValueFlashMode>(value); break;
            case "Width": column.Width = (float)Number(value); break;
            case "FilterPopup": column.FilterPopupFactory = FilterPopupDemo.CreateRangePopup; break;
            default: throw new ArgumentException($"No column option '{option}'");
        }
    }
}
#endif
