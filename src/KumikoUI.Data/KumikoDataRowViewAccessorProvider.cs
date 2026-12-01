using System.Data;
using System.Globalization;
using KumikoUI.Core.Data;

namespace KumikoUI.Data;

/// <summary>
/// Reads and writes the columns of <see cref="DataRowView"/> rows (the items of a <see cref="DataView"/>, such as
/// <see cref="DataTable.DefaultView"/>) for the grid. <see cref="KumikoDataTable.Use"/> registers it with
/// <see cref="KumikoAccessorRegistry"/>.
/// </summary>
/// <remarks>
/// <para>
/// The provider is schema-agnostic: one accessor per column name serves every table, and looks the column up on the
/// row it reads (<see cref="DataColumnCollection"/> matches the exact name first, then ignoring case). A column the
/// row's table does not have, a deleted row (unless the view shows deleted rows, <see cref="DataViewRowState.Deleted"/>) and a row no longer in a table
/// read as <c>null</c>; <see cref="DBNull.Value"/> reads as <c>null</c> too.
/// </para>
/// <para>
/// Writing assigns the value to the row through the view and ends the edit (<see cref="DataRowView.EndEdit"/>), so the
/// view raises <c>ListChanged</c> and the grid shows the change. A value that is not of the column's
/// <see cref="DataColumn.DataType"/> is converted with <see cref="KumikoValueConverter"/> in the table's
/// <see cref="DataTable.Locale"/>; <c>null</c>, and blank text for a column that is not text, store
/// <see cref="DBNull.Value"/>. When the table refuses the value (a read-only column, a <c>null</c> in a column that
/// does not allow it, a unique or foreign-key constraint, a value that does not convert) the edit is canceled, the
/// row keeps its value and the exception's message is the cell's edit error. An edit the app started itself
/// (<see cref="DataRowView.BeginEdit"/>, or a row added with <see cref="DataView.AddNew"/>) is left open for the app to
/// end or cancel.
/// </para>
/// </remarks>
public sealed class KumikoDataRowViewAccessorProvider : IKumikoAccessorProvider
{
    private KumikoDataRowViewAccessorProvider()
    {
    }

    /// <summary>The provider instance <see cref="KumikoDataTable.Use"/> registers.</summary>
    public static KumikoDataRowViewAccessorProvider Instance { get; } = new();

    /// <summary>
    /// Returns an accessor for the column <paramref name="propertyName"/> when <paramref name="itemType"/> is
    /// <see cref="DataRowView"/> (or derives from it), otherwise null. The accessor's
    /// <see cref="KumikoPropertyAccessor.PropertyType"/> is <see cref="object"/>, because the same accessor serves
    /// tables whose columns of that name have different types.
    /// </summary>
    /// <param name="itemType">The item type the grid resolves a column for.</param>
    /// <param name="propertyName">The column name (one path segment).</param>
    /// <returns>The accessor, or null when the item type is not a <see cref="DataRowView"/>.</returns>
    public KumikoPropertyAccessor? GetAccessor(Type itemType, string propertyName)
    {
        ArgumentNullException.ThrowIfNull(itemType);
        ArgumentNullException.ThrowIfNull(propertyName);
        if (propertyName.Length == 0 || !typeof(DataRowView).IsAssignableFrom(itemType)) return null;

        return new KumikoPropertyAccessor(
            propertyName,
            typeof(object),
            item => GetValue((DataRowView)item, propertyName),
            (item, value) => SetValue((DataRowView)item, propertyName, value));
    }

    /// <summary>The value of the column <paramref name="name"/> of <paramref name="view"/>, or null.</summary>
    internal static object? GetValue(DataRowView view, string name)
    {
        var row = view.Row;
        if (row.Table is not { } table || FindColumn(table, name) is not { } column) return null;
        // A deleted row only has its original values, which count only in a view that shows deleted rows.
        if (row.RowState == DataRowState.Deleted && (view.DataView.RowStateFilter & DataViewRowState.Deleted) == 0)
            return null;

        object value;
        try
        {
            value = view[column.Ordinal];
        }
        catch (Exception ex) when (ex is DeletedRowInaccessibleException or RowNotInTableException or VersionNotFoundException)
        {
            return null;
        }
        return value is DBNull ? null : value;
    }

    /// <summary>
    /// Writes <paramref name="value"/> to the column <paramref name="name"/> of <paramref name="view"/>, converted to the
    /// column's type, and ends the edit; throws (after canceling the edit) when the table refuses it.
    /// </summary>
    internal static void SetValue(DataRowView view, string name, object? value)
    {
        var row = view.Row;
        var table = row.Table ?? throw new RowNotInTableException();
        var column = FindColumn(table, name)
                     ?? throw new ArgumentException(string.Format(CultureInfo.CurrentCulture, "Column '{0}' does not belong to table {1}.", name, table.TableName), nameof(name));

        object stored = ToColumnValue(value, column, table.Locale);
        // An edit the app began (BeginEdit, or AddNew's pending row) is the app's to end.
        bool ownsEdit = !view.IsEdit && !view.IsNew;
        try
        {
            view[column.Ordinal] = stored;
            if (ownsEdit) view.EndEdit();
        }
        catch
        {
            if (ownsEdit && view.IsEdit) view.CancelEdit();
            throw;
        }
    }

    /// <summary>The column named <paramref name="name"/>, or null (also when several differ only in case).</summary>
    internal static DataColumn? FindColumn(DataTable table, string name)
    {
        try
        {
            return table.Columns[name];
        }
        catch (ArgumentException)
        {
            return null; // two columns whose names differ only in case, neither an exact match
        }
    }

    /// <summary>
    /// <paramref name="value"/> as the column stores it: <see cref="DBNull.Value"/> for null and for blank text in a
    /// column that is not text, the value itself when it already has the column's type, otherwise the value converted
    /// with <see cref="KumikoValueConverter"/> (a failure throws <see cref="FormatException"/> with the converter's
    /// message). Types the converter does not handle are passed on, and the column converts them itself.
    /// </summary>
    internal static object ToColumnValue(object? value, DataColumn column, CultureInfo culture)
    {
        if (value is null or DBNull) return DBNull.Value;
        var type = column.DataType;
        if (type.IsInstanceOfType(value)) return value;
        if (value is string text && string.IsNullOrWhiteSpace(text) && type != typeof(string)) return DBNull.Value;
        if (!IsConvertible(type)) return value;

        if (!KumikoValueConverter.TryConvert(value, type, culture, out var converted, out var error))
            throw new FormatException(error);
        return converted ?? DBNull.Value;
    }

    /// <summary>Whether <see cref="KumikoValueConverter"/> converts to <paramref name="type"/>.</summary>
    private static bool IsConvertible(Type type) =>
        type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(Guid)
        || type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(DateOnly)
        || type == typeof(TimeOnly) || type == typeof(TimeSpan);
}
