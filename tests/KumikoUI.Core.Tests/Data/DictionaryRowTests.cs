using System.Collections;
using System.ComponentModel;
using System.Dynamic;
using System.Globalization;
using KumikoUI.Core.Components;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Data;

/// <summary>
/// Dictionary, <see cref="ExpandoObject"/> and <see cref="DynamicObject"/> rows (#361, spec #107 track B): read, write,
/// view operations and editing by key with no app provider, <see cref="KumikoColumn.ValueType"/> conversion, provider
/// precedence and <see cref="KumikoColumnFactory.FromDictionaries"/>.
/// </summary>
public class DictionaryRowTests
{
    private static KumikoSource Source(IList items, params KumikoColumn[] columns)
    {
        var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
        source.SetColumns(columns);
        source.SetItems(items);
        return source;
    }

    private static KumikoColumn Col(string path) => new() { Header = path, PropertyName = path };

    private static Dictionary<string, object?> Row(string name, object? qty) =>
        new() { ["Name"] = name, ["Qty"] = qty };

    // ── Dictionary<string, object?> ───────────────────────────────

    [Fact]
    public void Dictionary_ReadsByKey_MissingKeyReadsNull()
    {
        var name = Col("Name");
        var missing = Col("Nope");
        var source = Source(new[] { Row("Ada", 3) }, name, Col("Qty"), missing);

        Assert.Equal("Ada", source.GetCellValue(0, name));
        Assert.Equal(3, source.GetCellValue(0, source.Columns[1]));
        Assert.Null(source.GetCellValue(0, missing));
        Assert.Equal("", source.GetCellDisplayText(0, missing));
    }

    [Fact]
    public void Dictionary_MatchesKeysIgnoringCase_ExactKeyFirst()
    {
        var row = new Dictionary<string, object?> { ["Name"] = "upper", ["name"] = "lower", ["City"] = "Oslo" };
        var exact = Col("name");
        var other = Col("CITY");
        var source = Source(new[] { row }, exact, other);

        Assert.Equal("lower", source.GetCellValue(0, exact));
        Assert.Equal("Oslo", source.GetCellValue(0, other));
    }

    [Fact]
    public void Dictionary_WithIgnoreCaseComparer_Reads()
    {
        var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) { ["Name"] = "Ada" };
        var name = Col("NAME");
        Assert.Equal("Ada", Source(new[] { row }, name).GetCellValue(0, name));
    }

    [Fact]
    public void Dictionary_WritesExistingKey_AddsMissingKey_KeepsTheKeysCase()
    {
        var row = Row("Ada", 3);
        var name = Col("name");
        var added = Col("Note");
        var source = Source(new[] { row }, name, added);

        Assert.True(source.SetCellValue(0, name, "Grace"));
        Assert.True(source.SetCellValue(0, added, "new"));

        Assert.Equal("Grace", row["Name"]);
        Assert.False(row.ContainsKey("name"));
        Assert.Equal("new", row["Note"]);
    }

    [Fact]
    public void Dictionary_Write_ConvertsToTheCurrentValuesType()
    {
        var row = Row("Ada", 3);
        var qty = Col("Qty");
        var source = Source(new[] { row }, qty);

        Assert.True(source.SetCellValue(0, qty, "42"));
        Assert.Equal(42, row["Qty"]);

        Assert.False(source.SetCellValue(0, qty, "many"));
        Assert.Equal(42, row["Qty"]);

        // Null is stored as it is.
        Assert.True(source.SetCellValue(0, qty, null));
        Assert.Null(row["Qty"]);
    }

    [Fact]
    public void Dictionary_NestedDictionaryPath_ReadsAndWrites()
    {
        var address = new Dictionary<string, object?> { ["City"] = "Oslo" };
        var row = new Dictionary<string, object?> { ["Name"] = "Ada", ["Address"] = address };
        var noAddress = new Dictionary<string, object?> { ["Name"] = "Bob" };
        var city = Col("Address.City");
        var source = Source(new[] { row, noAddress }, city);

        Assert.Equal("Oslo", source.GetCellValue(0, city));
        Assert.Null(source.GetCellValue(1, city));

        Assert.True(source.SetCellValue(0, city, "Bergen"));
        Assert.Equal("Bergen", address["City"]);
        Assert.False(source.SetCellValue(1, city, "Nowhere"));
    }

    [Fact]
    public void Dictionary_KeyNamedLikeADictionaryProperty_ReadsTheEntry()
    {
        var row = new Dictionary<string, object?> { ["Count"] = "entry" };
        var count = Col("Count");
        var keys = Col("Keys");
        var source = Source(new[] { row }, count, keys);

        Assert.Equal("entry", source.GetCellValue(0, count));
        Assert.Null(source.GetCellValue(0, keys));
    }

    // ── Other dictionary shapes ───────────────────────────────────

    [Fact]
    public void ReadOnlyDictionary_ReadsByKey_RefusesWrites()
    {
        var row = new ReadOnlyRow(new Dictionary<string, object?> { ["Name"] = "Ada" });
        var name = Col("name");
        var source = Source(new[] { row }, name);

        Assert.Equal("Ada", source.GetCellValue(0, name));
        Assert.False(source.SetCellValue(0, name, "Grace"));
        Assert.Equal("Ada", row["Name"]);
    }

    [Fact]
    public void NonGenericDictionary_HashtableAndBoxedValueDictionary_ReadAndWrite()
    {
        var table = new Hashtable { ["Name"] = "Ada", ["Qty"] = 1 };
        var typed = new Dictionary<string, int> { ["Qty"] = 5 };
        var name = Col("NAME");
        var qty = Col("Qty");

        var tableSource = Source(new[] { table }, name, qty);
        Assert.Equal("Ada", tableSource.GetCellValue(0, name));
        Assert.True(tableSource.SetCellValue(0, qty, "7"));
        Assert.Equal(7, table["Qty"]);
        Assert.True(tableSource.SetCellValue(0, name, "Grace"));
        Assert.Equal("Grace", table["Name"]);
        Assert.False(table.ContainsKey("NAME"));

        var typedSource = Source(new[] { typed }, Col("Qty"));
        Assert.Equal(5, typedSource.GetCellValue(0, typedSource.Columns[0]));
        Assert.True(typedSource.SetCellValue(0, typedSource.Columns[0], "9"));
        Assert.Equal(9, typed["Qty"]);
        Assert.False(typedSource.SetCellValue(0, typedSource.Columns[0], "nine"));
    }

    // ── ExpandoObject ─────────────────────────────────────────────

    [Fact]
    public void Expando_ReadsAndWritesByKey()
    {
        dynamic expando = new ExpandoObject();
        expando.Name = "Ada";
        expando.Qty = 3;
        var name = Col("name");
        var qty = Col("Qty");
        var source = Source(new object[] { expando }, name, qty);

        Assert.Equal("Ada", source.GetCellValue(0, name));
        Assert.True(source.SetCellValue(0, qty, "8"));
        Assert.Equal(8, (int)expando.Qty);
    }

    [Fact]
    public void Expando_RaisesPropertyChangedForIndexerWrites_AndTheGridShowsTheChange()
    {
        var expando = new ExpandoObject();
        IDictionary<string, object?> entries = expando;
        entries["Name"] = "Ada";
        var raised = new List<string?>();
        ((INotifyPropertyChanged)expando).PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        var name = Col("Name");
        var source = Source(new object[] { expando }, name);
        Assert.Equal("Ada", source.GetCellDisplayText(0, name));

        entries["Name"] = "Grace";

        Assert.Contains("Name", raised);
        Assert.Equal("Grace", source.GetCellDisplayText(0, name));
    }

    // ── View operations ───────────────────────────────────────────

    private static List<Dictionary<string, object?>> Orders() => new()
    {
        new() { ["Region"] = "N", ["Amount"] = 30m, ["Mixed"] = 3 },
        new() { ["Region"] = "S", ["Amount"] = 10m, ["Mixed"] = "text" },
        new() { ["Region"] = "N", ["Amount"] = 20m },
        new() { ["Region"] = "S", ["Amount"] = 40m, ["Mixed"] = 2.5 },
    };

    [Fact]
    public void Dictionary_Sorts_IncludingMixedRuntimeTypesAndMissingKeys()
    {
        var amount = new KumikoColumn { PropertyName = "Amount", ColumnType = KumikoColumnType.Numeric };
        var mixed = Col("Mixed");
        var source = Source(Orders(), amount, mixed);

        source.SetSort(amount, KumikoSortDirection.Ascending);
        Assert.Equal(new object?[] { 10m, 20m, 30m, 40m },
            Enumerable.Range(0, 4).Select(r => source.GetCellValue(r, amount)));

        var ex = Record.Exception(() => source.SetSort(mixed, KumikoSortDirection.Descending));
        Assert.Null(ex);
        Assert.Equal(4, source.RowCount);
    }

    [Fact]
    public void Dictionary_Filters_Groups_AndSummarizes()
    {
        var region = Col("Region");
        var amount = new KumikoColumn { PropertyName = "Amount", ColumnType = KumikoColumnType.Numeric };
        var source = Source(Orders(), region, amount);

        source.SetColumnFilter(amount, new FilterDescription(amount)
        {
            Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = 15.0 },
        });
        Assert.Equal(3, source.RowCount);

        source.SetColumnFilter(amount, null);
        source.AddTableSummaryRow(new TableSummaryRow("Totals")
        {
            Columns = { new SummaryColumnDescription("Amount", SummaryType.Sum) },
        });
        Assert.Equal(100m, Assert.Single(source.ComputedBottomSummaries).GetRawValue("Amount", SummaryType.Sum));

        source.AddGroupDescription(new GroupDescription("Region"));
        Assert.True(source.IsGroupingActive);
        var headers = Enumerable.Range(0, source.RowCount)
            .Select(source.GetGroupHeaderInfo)
            .Where(h => h != null)
            .ToList();
        Assert.Equal(new object?[] { "N", "S" }, headers.Select(h => h!.Key));
        Assert.All(headers, h => Assert.Equal(2, h!.ItemCount));
    }

    // ── ValueType and editing ─────────────────────────────────────

    private static bool CommitText(KumikoSource source, int column, string text, out EditSession session)
    {
        session = new EditSession();
        Assert.True(session.BeginEdit(0, column, source.Columns[column], source, new KumikoRect(0, 30, 120, 30)));
        ((DrawnTextBox)session.ActiveEditor!).Text = text;
        return session.CommitEdit(source);
    }

    [Fact]
    public void ValueType_ConvertsEditedTextInAnObjectTypedCell()
    {
        var row = new Dictionary<string, object?> { ["Qty"] = null };
        var qty = new KumikoColumn { PropertyName = "Qty", ValueType = typeof(int) };
        var source = Source(new[] { row }, qty);

        Assert.True(CommitText(source, 0, "42", out _));

        Assert.Equal(42, Assert.IsType<int>(row["Qty"]));
    }

    [Fact]
    public void ValueType_InvalidText_GivesTheConvertersLocalizedMessage()
    {
        var row = new Dictionary<string, object?> { ["Qty"] = "n/a" };
        var qty = new KumikoColumn { PropertyName = "Qty", ValueType = typeof(int) };
        var source = Source(new[] { row }, qty);
        source.Strings = new KumikoStrings { EnterNumber = "Zahl eingeben." };

        Assert.False(CommitText(source, 0, "many", out var session));

        Assert.Equal("Zahl eingeben.", session.CurrentValidation!.ErrorMessage);
        Assert.Equal("n/a", row["Qty"]);
    }

    [Fact]
    public void ValueType_Nullable_TakesEmptyTextAsNull()
    {
        var row = new Dictionary<string, object?> { ["Qty"] = 5 };
        var qty = new KumikoColumn { PropertyName = "Qty", ValueType = typeof(int?) };
        var source = Source(new[] { row }, qty);

        Assert.True(CommitText(source, 0, "", out _));

        Assert.True(row.ContainsKey("Qty"));
        Assert.Null(row["Qty"]);
    }

    [Fact]
    public void ValueType_AppliesToProgrammaticWrites_AndADeclaredTypeStillWins()
    {
        var row = new Dictionary<string, object?>();
        var when = new KumikoColumn { PropertyName = "When", ValueType = typeof(DateOnly) };
        var source = Source(new[] { row }, when);
        Assert.True(source.SetCellValue(0, when, "2024-03-15"));
        Assert.Equal(new DateOnly(2024, 3, 15), row["When"]);

        var poco = new GenEmployee { Age = 1 };
        var age = new KumikoColumn { PropertyName = "Age", ValueType = typeof(string) };
        var pocoSource = Source(new[] { poco }, age);
        Assert.True(pocoSource.SetCellValue(0, age, "33"));
        Assert.Equal(33, poco.Age);
    }

    [Fact]
    public void WithoutValueType_AnEditConvertsToTheCurrentValuesType()
    {
        var row = new Dictionary<string, object?> { ["Qty"] = 5 };
        var source = Source(new[] { row }, Col("Qty"));

        Assert.True(CommitText(source, 0, "12", out _));

        Assert.Equal(12, Assert.IsType<int>(row["Qty"]));
    }

    [Fact]
    public void ValueType_RaisesPropertyChanged()
    {
        var column = new KumikoColumn();
        var raised = new List<string?>();
        column.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        column.ValueType = typeof(int);

        Assert.Equal(new[] { nameof(KumikoColumn.ValueType) }, raised);
    }

    // ── DynamicObject ─────────────────────────────────────────────

    [Fact]
    public void DynamicObject_ReadsAndWritesMembers_WithoutCallSites()
    {
        var bag = new DynamicRowBag { ["Name"] = "Ada", ["Qty"] = 3 };
        var name = Col("Name");
        var qty = Col("Qty");
        var missing = Col("Nope");
        var source = Source(new[] { bag }, name, qty, missing);

        Assert.Equal("Ada", source.GetCellValue(0, name));
        Assert.Null(source.GetCellValue(0, missing));
        Assert.True(source.SetCellValue(0, qty, "9"));

        Assert.Equal(9, bag["Qty"]);
        // The binders come from KumikoUI itself, never from a language runtime binder that builds call sites.
        Assert.NotEmpty(bag.BinderTypes);
        Assert.All(bag.BinderTypes, t => Assert.Equal(typeof(KumikoColumn).Assembly, t.Assembly));
    }

    [Fact]
    public void DynamicObject_MatchesMemberNamesIgnoringCase()
    {
        var bag = new DynamicRowBag(caseSensitive: true) { ["Name"] = "Ada" };
        var name = Col("NAME");
        var source = Source(new[] { bag }, name);

        Assert.Equal("Ada", source.GetCellValue(0, name));
        Assert.True(source.SetCellValue(0, name, "Grace"));
        Assert.Equal("Grace", bag["Name"]);
        Assert.False(bag.Has("NAME"));
    }

    [Fact]
    public void DynamicObject_ClrPropertyWinsOverADynamicMember()
    {
        var bag = new DynamicRowBag { ["Title"] = "dynamic" };
        bag.Title = "clr";
        var title = Col("Title");

        Assert.Equal("clr", Source(new[] { bag }, title).GetCellValue(0, title));
    }

    [Fact]
    public void DynamicObject_RefusedWrite_FailsTheEdit()
    {
        var bag = new DynamicRowBag { ["Name"] = "Ada" };
        bag.IsReadOnly = true;
        var name = Col("Name");
        var source = Source(new[] { bag }, name);

        Assert.False(CommitText(source, 0, "Grace", out var session));
        Assert.False(string.IsNullOrEmpty(session.CurrentValidation!.ErrorMessage));
        Assert.Equal("Ada", bag["Name"]);
    }

    // ── Precedence ────────────────────────────────────────────────

    [Fact]
    public void Precedence_TypeProvider_ThenAddProvider_ThenDictionary_ThenReflection()
    {
        KumikoAccessorRegistry.Register(typeof(TypeProvidedRow), new FixedProvider("type provider"));
        KumikoAccessorRegistry.AddProvider(new FixedProvider("global provider", typeof(GlobalProvidedRow)));

        var column = Col("Count");
        var source = Source(new IDictionary<string, object?>[]
        {
            new TypeProvidedRow { ["Count"] = "entry" },
            new GlobalProvidedRow { ["Count"] = "entry" },
            new Dictionary<string, object?> { ["Count"] = "entry" },
        }, column);

        Assert.Equal("type provider", source.GetCellValue(0, column));
        Assert.Equal("global provider", source.GetCellValue(1, column));
        Assert.Equal("entry", source.GetCellValue(2, column));
    }

    [Fact]
    public void Providers_AreReflectionFree_AndIgnoreOtherTypes()
    {
        Assert.Null(KumikoDictionaryAccessorProvider.Instance.GetAccessor(typeof(GenEmployee), "Name"));
        Assert.Null(KumikoDynamicObjectAccessorProvider.Instance.GetAccessor(typeof(Dictionary<string, object?>), "Name"));

        var accessor = KumikoDictionaryAccessorProvider.Instance.GetAccessor(typeof(Dictionary<string, object?>), "Name")!;
        Assert.Equal(typeof(object), accessor.PropertyType);
        Assert.True(accessor.CanRead && accessor.CanWrite);
        Assert.False(KumikoDictionaryAccessorProvider.Instance.GetAccessor(typeof(ReadOnlyRow), "Name")!.CanWrite);
    }

    // ── KumikoColumnFactory.FromDictionaries ──────────────────────

    [Fact]
    public void FromDictionaries_UnionOfKeysInFirstSeenOrder_WithTypesFromTheFirstNonNullValue()
    {
        dynamic expando = new ExpandoObject();
        expando.Name = "Cy";
        expando.Joined = new DateTime(2024, 1, 2);
        var rows = new List<object?>
        {
            new Dictionary<string, object?> { ["Name"] = "Ada", ["Qty"] = null, ["Active"] = true },
            null,
            "not a row",
            new Dictionary<string, object?> { ["qty"] = 4, ["Price"] = 2.5m, ["Born"] = new DateOnly(1990, 1, 1) },
            expando,
            new DynamicRowBag { ["Tags"] = new List<string>(), ["Day"] = DayOfWeek.Monday, ["Span"] = TimeSpan.FromHours(1) },
        };

        var columns = KumikoColumnFactory.FromDictionaries(rows);

        Assert.Equal(new[] { "Name", "Qty", "Active", "Price", "Born", "Joined", "Tags", "Day", "Span" },
            columns.Select(c => c.PropertyName));
        Assert.Equal(columns.Select(c => c.PropertyName), columns.Select(c => c.Header));
        Assert.Equal(KumikoColumnType.Text, columns[0].ColumnType);
        Assert.Equal(KumikoColumnType.Numeric, columns[1].ColumnType);
        Assert.Equal(KumikoTextAlignment.Right, columns[1].TextAlignment);
        Assert.Equal(KumikoColumnType.Boolean, columns[2].ColumnType);
        Assert.Equal(KumikoColumnType.Numeric, columns[3].ColumnType);
        Assert.Equal(KumikoColumnType.Date, columns[4].ColumnType);
        Assert.Equal(KumikoColumnType.DateTime, columns[5].ColumnType);
        Assert.Equal(KumikoColumnType.Text, columns[6].ColumnType);
        Assert.Equal(KumikoColumnType.Text, columns[7].ColumnType);
        Assert.Equal(KumikoColumnType.Time, columns[8].ColumnType);
        Assert.All(columns, c => Assert.Null(c.ValueType));
    }

    [Fact]
    public void FromDictionaries_ReadsOnlyTheSample_AndAllNullKeysAreText()
    {
        var rows = new object?[]
        {
            new Dictionary<string, object?> { ["A"] = null },
            new Dictionary<string, object?> { ["B"] = 1 },
        };

        var columns = KumikoColumnFactory.FromDictionaries(rows, sampleSize: 1);

        var only = Assert.Single(columns);
        Assert.Equal("A", only.PropertyName);
        Assert.Equal(KumikoColumnType.Text, only.ColumnType);
        Assert.Throws<ArgumentOutOfRangeException>(() => KumikoColumnFactory.FromDictionaries(rows, 0));
        Assert.Empty(KumikoColumnFactory.FromDictionaries(Array.Empty<object?>()));
    }

    [Fact]
    public void FromDictionaries_ColumnsBindTheRows()
    {
        var rows = Orders();
        var columns = KumikoColumnFactory.FromDictionaries(rows);
        var source = Source(rows, columns.ToArray());

        Assert.Equal(new[] { "Region", "Amount", "Mixed" }, source.Columns.Select(c => c.PropertyName));
        Assert.Equal("N", source.GetCellValue(0, source.Columns[0]));
        Assert.Equal(30m, source.GetCellValue(0, source.Columns[1]));
    }
}

/// <summary>A dictionary that only implements <see cref="IReadOnlyDictionary{TKey, TValue}"/>.</summary>
internal sealed class ReadOnlyRow : IReadOnlyDictionary<string, object?>
{
    private readonly Dictionary<string, object?> _entries;

    public ReadOnlyRow(Dictionary<string, object?> entries) => _entries = entries;

    public object? this[string key] => _entries[key];
    public IEnumerable<string> Keys => _entries.Keys;
    public IEnumerable<object?> Values => _entries.Values;
    public int Count => _entries.Count;
    public bool ContainsKey(string key) => _entries.ContainsKey(key);
    public bool TryGetValue(string key, out object? value) => _entries.TryGetValue(key, out value);
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => _entries.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>A dynamic property bag that records the binders it is called with.</summary>
internal sealed class DynamicRowBag : DynamicObject
{
    private readonly Dictionary<string, object?> _members;

    public DynamicRowBag(bool caseSensitive = true) =>
        _members = new Dictionary<string, object?>(caseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);

    public List<Type> BinderTypes { get; } = new();

    public bool IsReadOnly { get; set; }

    /// <summary>An ordinary CLR property, which wins over a dynamic member of the same name.</summary>
    public string Title { get; set; } = "";

    public object? this[string name]
    {
        get => _members[name];
        set => _members[name] = value;
    }

    public bool Has(string name) => _members.ContainsKey(name);

    public override IEnumerable<string> GetDynamicMemberNames() => _members.Keys;

    public override bool TryGetMember(GetMemberBinder binder, out object? result)
    {
        BinderTypes.Add(binder.GetType());
        return _members.TryGetValue(binder.Name, out result);
    }

    public override bool TrySetMember(SetMemberBinder binder, object? value)
    {
        BinderTypes.Add(binder.GetType());
        if (IsReadOnly) return false;
        _members[binder.Name] = value;
        return true;
    }
}

internal sealed class TypeProvidedRow : Dictionary<string, object?>
{
}

internal sealed class GlobalProvidedRow : Dictionary<string, object?>
{
}

/// <summary>Answers every property of one type (or of the type it is registered for) with a fixed value.</summary>
internal sealed class FixedProvider : IKumikoAccessorProvider
{
    private readonly string _value;
    private readonly Type? _onlyFor;

    public FixedProvider(string value, Type? onlyFor = null)
    {
        _value = value;
        _onlyFor = onlyFor;
    }

    public KumikoPropertyAccessor? GetAccessor(Type itemType, string propertyName) =>
        _onlyFor == null || _onlyFor == itemType
            ? new KumikoPropertyAccessor(propertyName, typeof(string), _ => _value, null)
            : null;
}
