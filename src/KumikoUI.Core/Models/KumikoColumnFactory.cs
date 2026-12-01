using KumikoUI.Core.Data;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>
/// Builds <see cref="KumikoColumn"/> definitions from the properties of an item type, as the grid does when it
/// generates columns (<see cref="KumikoAutoGenerateColumnsMode"/>).
/// </summary>
/// <remarks>
/// <para>The property type picks the column type:</para>
/// <list type="table">
/// <listheader><term>Property type</term><description>Column</description></listheader>
/// <item><term><see cref="bool"/></term><description><see cref="KumikoColumnType.Boolean"/>; three-state for <c>bool?</c></description></item>
/// <item><term>integer, floating-point and <see cref="decimal"/> types</term><description><see cref="KumikoColumnType.Numeric"/>, right-aligned</description></item>
/// <item><term><see cref="DateTime"/>, <see cref="DateTimeOffset"/></term><description><see cref="KumikoColumnType.DateTime"/></description></item>
/// <item><term><see cref="DateOnly"/></term><description><see cref="KumikoColumnType.Date"/></description></item>
/// <item><term><see cref="TimeOnly"/>, <see cref="TimeSpan"/></term><description><see cref="KumikoColumnType.Time"/></description></item>
/// <item><term>an enum</term><description><see cref="KumikoColumnType.ComboBox"/> offering the enum's values</description></item>
/// <item><term><see cref="string"/>, <see cref="char"/>, <see cref="Guid"/></term><description><see cref="KumikoColumnType.Text"/></description></item>
/// </list>
/// <para>Nullable value types map like their underlying type. Any other type (collections, byte arrays, other
/// classes and structs) gets no column; declare one with a <see cref="KumikoColumn.ValueAccessor"/> or a custom renderer
/// instead. The header is the property's <c>[Display]</c> short name, else its name, else the property name; a
/// <c>[DisplayFormat]</c> format becomes <see cref="KumikoColumn.Format"/>; a property without a public setter, or marked
/// <c>[Editable(false)]</c> or <c>[ReadOnly(true)]</c>, gets a read-only column.</para>
/// </remarks>
public static class KumikoColumnFactory
{
    /// <summary>
    /// Returns a column for every property of <paramref name="itemType"/> that can have one
    /// (<see cref="KumikoColumnMetadataRegistry.GetColumns"/>), in column order: properties with a <c>[Display(Order)]</c>
    /// first, by order, then the rest in declaration order. Properties marked as not generated are left out.
    /// </summary>
    public static IReadOnlyList<KumikoColumn> FromType(Type itemType)
    {
        ArgumentNullException.ThrowIfNull(itemType);
        return GetGeneratedMetadata(itemType)
            .Select(Create)
            .Where(c => c != null)
            .Select(c => c!)
            .ToList();
    }

    /// <summary>
    /// Returns a column for every key of dictionary rows (string-keyed dictionaries, including
    /// <see cref="System.Dynamic.ExpandoObject"/>) and every dynamic member of <see cref="System.Dynamic.DynamicObject"/>
    /// rows, for schema-less data whose keys are only known at run time.
    /// </summary>
    /// <remarks>
    /// The keys are the union of the keys of the first <paramref name="sampleSize"/> rows, in the order they are first
    /// seen; rows of other types and null rows are skipped (and count toward the sample). Each column's header and
    /// <see cref="KumikoColumn.PropertyName"/> are the key. The runtime type of the first non-null value of a key picks
    /// <see cref="KumikoColumn.ColumnType"/> and alignment with the mapping in the remarks of
    /// <see cref="KumikoColumnFactory"/>; a key whose values are all null, or whose first value has a type without a
    /// mapping, gets a <see cref="KumikoColumnType.Text"/> column. <see cref="KumikoColumn.ValueType"/> is left null, so an
    /// edit converts to the type of the value it replaces; set it on the returned columns where rows may hold no value.
    /// Reflection-free: works under Native AOT and full trimming. Modify the columns as needed and add them to the grid.
    /// </remarks>
    /// <param name="rows">The rows to sample; usually the grid's items.</param>
    /// <param name="sampleSize">How many rows, from the start, to read keys and types from. At least 1.</param>
    public static IReadOnlyList<KumikoColumn> FromDictionaries(IEnumerable<object?> rows, int sampleSize = 100)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleSize, 1);

        var keys = new List<string>();
        var types = new Dictionary<string, Type?>(StringComparer.OrdinalIgnoreCase);
        int sampled = 0;
        foreach (object? row in rows)
        {
            if (sampled++ >= sampleSize) break;
            if (row is null) continue;

            IEnumerable<KeyValuePair<string, object?>> entries;
            if (row is System.Dynamic.DynamicObject dynamicRow)
                entries = KumikoDynamicObjectAccessorProvider.GetEntries(dynamicRow);
            else if (!KumikoDictionaryAccessorProvider.TryGetEntries(row, out entries))
                continue;

            foreach (var (key, value) in entries)
            {
                if (string.IsNullOrEmpty(key)) continue;
                if (!types.TryGetValue(key, out var known))
                {
                    keys.Add(key);
                    types[key] = value?.GetType();
                }
                else if (known is null && value is not null)
                {
                    types[key] = value.GetType();
                }
            }
        }

        var columns = new List<KumikoColumn>(keys.Count);
        foreach (string key in keys)
        {
            var type = types[key];
            var column = type is null ? null : Create(new KumikoColumnMetadata(key, type));
            columns.Add(column ?? new KumikoColumn { Header = key, PropertyName = key });
        }
        return columns;
    }

    /// <summary>
    /// Returns the column for one property, or null when its type cannot be shown in a column (see the remarks of
    /// <see cref="KumikoColumnFactory"/>). <see cref="KumikoColumnMetadata.AutoGenerate"/> is not checked here.
    /// </summary>
    public static KumikoColumn? Create(KumikoColumnMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        var type = Nullable.GetUnderlyingType(metadata.PropertyType) ?? metadata.PropertyType;
        bool isNullable = type != metadata.PropertyType;

        var column = new KumikoColumn
        {
            Header = metadata.ShortName ?? metadata.DisplayName ?? metadata.PropertyName,
            PropertyName = metadata.PropertyName,
            IsReadOnly = metadata.IsReadOnly,
            Format = NormalizeFormat(metadata.Format),
        };

        if (type == typeof(bool))
        {
            column.ColumnType = KumikoColumnType.Boolean;
            column.IsThreeState = isNullable;
        }
        else if (type.IsEnum)
        {
            if (metadata.EnumValues is { Count: > 0 } values)
            {
                column.ColumnType = KumikoColumnType.ComboBox;
                column.EditorItems = values;
            }
        }
        else if (IsNumeric(type))
        {
            column.ColumnType = KumikoColumnType.Numeric;
            column.TextAlignment = KumikoTextAlignment.Right;
        }
        else if (type == typeof(DateTime) || type == typeof(DateTimeOffset))
        {
            column.ColumnType = KumikoColumnType.DateTime;
        }
        else if (type == typeof(DateOnly))
        {
            column.ColumnType = KumikoColumnType.Date;
        }
        else if (type == typeof(TimeSpan) || type == typeof(TimeOnly))
        {
            column.ColumnType = KumikoColumnType.Time;
        }
        else if (type != typeof(string) && type != typeof(char) && type != typeof(Guid))
        {
            return null;
        }

        return column;
    }

    /// <summary>The metadata of the properties that get a generated column, in column order.</summary>
    internal static List<KumikoColumnMetadata> GetGeneratedMetadata(Type itemType)
    {
        var all = KumikoColumnMetadataRegistry.GetColumns(itemType);
        var result = new List<(KumikoColumnMetadata Metadata, int Index)>(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is { AutoGenerate: true } metadata)
                result.Add((metadata, i));
        }

        // Stable: an explicit order first, ascending, then declaration order.
        result.Sort(static (a, b) =>
        {
            int byOrder = (a.Metadata.Order ?? int.MaxValue).CompareTo(b.Metadata.Order ?? int.MaxValue);
            return byOrder != 0 ? byOrder : a.Index.CompareTo(b.Index);
        });
        return result.ConvertAll(static r => r.Metadata);
    }

    /// <summary>"{0:C2}" and "C2" give "C2"; a composite format with other text, or none, gives null.</summary>
    internal static string? NormalizeFormat(string? format)
    {
        if (string.IsNullOrWhiteSpace(format)) return null;
        if (!format.Contains('{')) return format;

        // Exactly one placeholder for argument 0, with an optional alignment and a format: {0[,alignment][:format]}
        if (!format.StartsWith("{0", StringComparison.Ordinal) || !format.EndsWith('}')) return null;
        string inner = format[2..^1];
        int colon = inner.IndexOf(':');
        string alignment = colon < 0 ? inner : inner[..colon];
        if (alignment.Length > 0 && (alignment[0] != ',' || !int.TryParse(alignment.AsSpan(1), out _))) return null;
        if (colon < 0) return null;
        string result = inner[(colon + 1)..];
        return result.Length == 0 || result.Contains('{') || result.Contains('}') ? null : result;
    }

    private static bool IsNumeric(Type type) =>
        type == typeof(int) || type == typeof(long) || type == typeof(decimal) || type == typeof(double)
        || type == typeof(float) || type == typeof(short) || type == typeof(byte) || type == typeof(uint)
        || type == typeof(ulong) || type == typeof(ushort) || type == typeof(sbyte);
}
