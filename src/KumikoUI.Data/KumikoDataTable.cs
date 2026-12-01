using System.Data;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Data;

/// <summary>
/// Binds <see cref="DataTable"/> data to a KumikoUI grid: <see cref="Use"/> once at startup, then a
/// <see cref="DataView"/> (<see cref="DataTable.DefaultView"/>, or a view with its own <see cref="DataView.RowFilter"/>
/// and <see cref="DataView.Sort"/>) as the grid's <c>ItemsSource</c>, with columns from <see cref="ColumnsFor"/> or
/// declared by hand (<see cref="KumikoColumn.PropertyName"/> is the <see cref="DataColumn.ColumnName"/>).
/// </summary>
/// <remarks>
/// <para>
/// The grid observes the view's <c>ListChanged</c> event, so rows added to, deleted from and edited in the table or
/// the view appear at once, as do changes to the view's own sort and filter. Edits made in the grid are written to
/// the row (see <see cref="KumikoDataRowViewAccessorProvider"/>), and the table's <see cref="DataRow.RowError"/> and
/// column errors show as the row's validation errors (<see cref="System.ComponentModel.IDataErrorInfo"/>).
/// </para>
/// <para>
/// The grid keeps the selection and the current cell by item reference. A <see cref="DataView"/> keeps its
/// <see cref="DataRowView"/> objects while the rows stay in the table, also when its sort or filter changes, so those
/// survive edits, additions, deletions of other rows and re-sorting; rows that leave the view (filtered out, deleted,
/// or dropped by <see cref="DataTable.Clear"/>, <see cref="DataTable.Load(IDataReader)"/> or
/// <see cref="DataSet.Merge(DataTable)"/>) leave the selection. Row reordering by drag does not apply to a
/// <see cref="DataView"/> (it cannot insert an existing row at a position).
/// </para>
/// </remarks>
public static class KumikoDataTable
{
    private static readonly object s_gate = new();
    private static bool s_registered;

    /// <summary>
    /// Registers <see cref="KumikoDataRowViewAccessorProvider.Instance"/> for <see cref="DataRowView"/> rows with
    /// <see cref="KumikoAccessorRegistry"/>. Call it once at startup, before a grid shows a <see cref="DataView"/>;
    /// calling it again does nothing. Generated columns (<c>AutoGenerateColumns</c>) do not apply to
    /// <see cref="DataRowView"/> rows, whose columns depend on the table: use <see cref="ColumnsFor"/>.
    /// </summary>
    public static void Use()
    {
        lock (s_gate)
        {
            if (s_registered) return;
            KumikoAccessorRegistry.Register(typeof(DataRowView), KumikoDataRowViewAccessorProvider.Instance);
            // The CLR properties of DataRowView (Row, IsNew, RowVersion...) are not the table's columns.
            KumikoColumnMetadataRegistry.Register(typeof(DataRowView), NoColumnMetadata.Instance);
            s_registered = true;
        }
    }

    /// <summary>
    /// Returns a column for every <see cref="DataColumn"/> of <paramref name="table"/> that can be shown, in the
    /// table's column order. Add them to the grid's <c>Columns</c> (or pass them to <see cref="KumikoSource.SetColumns"/>)
    /// and change any of them first if needed.
    /// </summary>
    /// <remarks>
    /// <para>Each column maps as follows:</para>
    /// <list type="table">
    /// <listheader><term><see cref="DataColumn"/></term><description><see cref="KumikoColumn"/></description></listheader>
    /// <item><term><see cref="DataColumn.ColumnName"/></term><description><see cref="KumikoColumn.PropertyName"/> and <see cref="KumikoColumn.Key"/></description></item>
    /// <item><term><see cref="DataColumn.Caption"/></term><description><see cref="KumikoColumn.Header"/></description></item>
    /// <item><term><see cref="DataColumn.DataType"/></term><description><see cref="KumikoColumn.ColumnType"/>, as for generated
    /// columns (<see cref="KumikoColumnFactory"/>): <see cref="bool"/> Boolean, numbers Numeric (right-aligned, format
    /// <c>N0</c> for whole numbers and <c>N2</c> for <see cref="decimal"/>, <see cref="double"/> and <see cref="float"/>),
    /// <see cref="DateTime"/> and <see cref="DateTimeOffset"/> DateTime, <see cref="DateOnly"/> Date, <see cref="TimeSpan"/>
    /// and <see cref="TimeOnly"/> Time, anything else Text</description></item>
    /// <item><term><see cref="DataColumn.AllowDBNull"/> on a <see cref="bool"/> column</term><description><see cref="KumikoColumn.IsThreeState"/> (null shows as the indeterminate state)</description></item>
    /// <item><term><see cref="DataColumn.ReadOnly"/>, or a computed column (<see cref="DataColumn.Expression"/>)</term><description><see cref="KumikoColumn.IsReadOnly"/></description></item>
    /// <item><term><see cref="DataColumn.ColumnMapping"/> <see cref="MappingType.Hidden"/></term><description><see cref="KumikoColumn.IsVisible"/> false</description></item>
    /// </list>
    /// <para>A <see cref="byte"/> array column (binary data) gets no column.</para>
    /// </remarks>
    /// <param name="table">The table whose columns to describe.</param>
    /// <returns>The columns, one per displayable <see cref="DataColumn"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="table"/> is null.</exception>
    public static IReadOnlyList<KumikoColumn> ColumnsFor(DataTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var columns = new List<KumikoColumn>(table.Columns.Count);
        foreach (DataColumn dataColumn in table.Columns)
        {
            if (CreateColumn(dataColumn) is { } column) columns.Add(column);
        }
        return columns;
    }

    /// <summary>The grid column for <paramref name="dataColumn"/>, or null for binary data.</summary>
    internal static KumikoColumn? CreateColumn(DataColumn dataColumn)
    {
        var type = dataColumn.DataType;
        if (type == typeof(byte[])) return null;

        bool isReadOnly = dataColumn.ReadOnly || !string.IsNullOrEmpty(dataColumn.Expression);
        var metadata = new KumikoColumnMetadata(dataColumn.ColumnName, type)
        {
            DisplayName = dataColumn.Caption,
            IsReadOnly = isReadOnly,
            Format = NumberFormat(type),
        };

        // The same type-to-column mapping as generated columns; types it shows no column for become Text columns.
        var column = KumikoColumnFactory.Create(metadata) ?? new KumikoColumn
        {
            Header = metadata.DisplayName ?? metadata.PropertyName,
            PropertyName = metadata.PropertyName,
            IsReadOnly = isReadOnly,
        };
        column.Key = dataColumn.ColumnName;
        if (type == typeof(bool)) column.IsThreeState = dataColumn.AllowDBNull;
        if (dataColumn.ColumnMapping == MappingType.Hidden) column.IsVisible = false;
        if (column.ColumnType == KumikoColumnType.Numeric) column.TextAlignment = KumikoTextAlignment.Right;
        return column;
    }

    /// <summary><c>N0</c> for whole numbers, <c>N2</c> for decimal and floating-point numbers, otherwise null.</summary>
    private static string? NumberFormat(Type type) => Type.GetTypeCode(type) switch
    {
        TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32
            or TypeCode.Int64 or TypeCode.UInt64 when !type.IsEnum => "N0",
        TypeCode.Single or TypeCode.Double or TypeCode.Decimal => "N2",
        _ => null,
    };

    /// <summary>Answers "no generated columns" for <see cref="DataRowView"/>.</summary>
    private sealed class NoColumnMetadata : IKumikoColumnMetadataProvider
    {
        public static readonly NoColumnMetadata Instance = new();

        public IReadOnlyList<KumikoColumnMetadata>? GetColumns(Type itemType) =>
            typeof(DataRowView).IsAssignableFrom(itemType) ? Array.Empty<KumikoColumnMetadata>() : null;
    }
}
