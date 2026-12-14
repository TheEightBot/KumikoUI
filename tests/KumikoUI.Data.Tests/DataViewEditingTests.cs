using System.Data;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Data.Tests;

/// <summary>
/// Editing <see cref="DataRowView"/> cells through the grid's <see cref="EditSession"/> (#362): the table's exceptions
/// become the cell's edit error, and its column errors (<see cref="System.ComponentModel.IDataErrorInfo"/>) show.
/// </summary>
public class DataViewEditingTests
{
    private static readonly KumikoRect Bounds = new(0, 0, 150, 36);

    private static (EditSession Session, Core.Models.KumikoSource Source) Edit(DataTable table, string columnName, string text)
    {
        var source = TestTables.Source(table.DefaultView);
        var column = source.Columns.Single(c => c.PropertyName == columnName);
        column.ColumnType = Core.Models.KumikoColumnType.Text; // a text box editor for every column
        var session = new EditSession();
        Assert.True(session.BeginEdit(0, source.Columns.ToList().IndexOf(column), column, source, Bounds));
        ((DrawnTextBox)session.ActiveEditor!).Text = text;
        return (session, source);
    }

    [Fact]
    public void Commit_WritesTheConvertedValue()
    {
        var table = TestTables.Orders();
        var (session, source) = Edit(table, "Qty", "17");

        Assert.True(session.CommitEdit(source));

        Assert.Equal(17, table.Rows[0]["Qty"]);
    }

    [Fact]
    public void ReadOnlyColumn_ShowsTheTablesMessage()
    {
        // ColumnsFor makes a read-only DataColumn a read-only grid column; here the table becomes read-only later.
        var table = TestTables.Orders();
        var (session, source) = Edit(table, "Customer", "Zed");
        table.Columns["Customer"]!.ReadOnly = true;

        Assert.False(session.CommitEdit(source));

        Assert.Equal("Column 'Customer' is read only.", session.CurrentValidation!.ErrorMessage);
        Assert.Equal("Alice", table.Rows[0]["Customer"]);
    }

    [Fact]
    public void ConstraintViolation_ShowsTheTablesMessage()
    {
        var table = TestTables.Orders();
        var (session, source) = Edit(table, "Id", "2");

        Assert.False(session.CommitEdit(source));

        Assert.Contains("constrained to be unique", session.CurrentValidation!.ErrorMessage);
        Assert.Equal(1, table.Rows[0]["Id"]);
    }

    [Fact]
    public void TextThatDoesNotConvert_ShowsTheConvertersMessage()
    {
        var table = TestTables.Orders();
        var (session, source) = Edit(table, "Qty", "many");

        Assert.False(session.CommitEdit(source));

        Assert.False(string.IsNullOrEmpty(session.CurrentValidation!.ErrorMessage));
        Assert.Equal(3, table.Rows[0]["Qty"]);
    }

    [Fact]
    public void ColumnErrorsOfTheRow_ShowAsValidationErrors()
    {
        var table = TestTables.Orders();
        // The app validates in ColumnChanged and records the problem as a column error (IDataErrorInfo on DataRowView).
        table.ColumnChanged += (_, e) =>
        {
            if (e.Column?.ColumnName != "Qty") return;
            e.Row.SetColumnError(e.Column, e.Row[e.Column] is int qty && qty < 0 ? "Quantity cannot be negative" : "");
        };
        var (session, source) = Edit(table, "Qty", "-1");

        Assert.False(session.CommitEdit(source));

        Assert.Equal("Quantity cannot be negative", session.CurrentValidation!.ErrorMessage);
        Assert.Equal(3, table.Rows[0]["Qty"]); // the grid rolled the write back
    }

    // ── Row edits (#351): DataRowView is an IEditableObject ───────

    [Fact]
    public void RowEdit_KeepsTheDataRowInEdit_UntilTheRowCommitsOrIsCanceled()
    {
        var table = TestTables.Orders();
        var (session, source) = Edit(table, "Qty", "17");
        session.EditCommitUnit = KumikoEditCommitUnit.Row;
        object original = table.Rows[0]["Qty"];

        Assert.True(session.CommitEdit(source));
        Assert.True(table.DefaultView[0].IsEdit); // the accessor left the edit to the session
        Assert.Equal(17, table.DefaultView[0]["Qty"]);

        session.CancelRowEdit(source);
        Assert.False(table.DefaultView[0].IsEdit);
        Assert.Equal(original, table.Rows[0]["Qty"]);

        (session, source) = Edit(table, "Qty", "18");
        session.EditCommitUnit = KumikoEditCommitUnit.Row;
        Assert.True(session.CommitRowEdit(source));
        Assert.False(table.DefaultView[0].IsEdit);
        Assert.Equal(18, table.Rows[0]["Qty"]);
    }

    [Fact]
    public void RowEdit_AConstraintTheRowBreaks_RefusesTheRow()
    {
        var table = TestTables.Orders();
        var (session, source) = Edit(table, "Id", "2"); // taken
        session.EditCommitUnit = KumikoEditCommitUnit.Row;
        string? message = null;
        session.ValidationFailed += (_, e) => message = e.Result.ErrorMessage;

        Assert.True(session.CommitEdit(source)); // checked when the row ends
        Assert.False(session.CommitRowEdit(source));

        Assert.Contains("constrained to be unique", message);
        Assert.True(session.IsRowEditing);
        session.CancelRowEdit(source);
        Assert.Equal(1, table.Rows[0]["Id"]);
    }

    [Fact]
    public void AnEdit_IsUndoneAndRedone()
    {
        KumikoDataTable.Use();
        var table = new DataTable();
        table.Columns.Add("Qty", typeof(int));
        table.Rows.Add(DBNull.Value);
        var (session, source) = Edit(table, "Qty", "7");
        session.UndoStack.IsEnabled = true;
        Assert.True(session.CommitEdit(source));
        Assert.Equal(7, table.Rows[0]["Qty"]);

        Assert.True(session.UndoStack.Undo());
        Assert.Equal(DBNull.Value, table.Rows[0]["Qty"]);
        Assert.True(session.UndoStack.Redo());
        Assert.Equal(7, table.Rows[0]["Qty"]);
    }
}
