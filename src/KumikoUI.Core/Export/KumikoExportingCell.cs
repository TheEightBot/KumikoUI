using KumikoUI.Core.Models;

namespace KumikoUI.Core.Export;

/// <summary>
/// One cell about to be written, handed to <see cref="KumikoExportOptions.ExportingCell"/> so an app can change what the
/// file holds for it: the value, the text, the style, or leave it empty.
/// </summary>
/// <remarks>
/// <para>
/// The same instance is passed for every cell of an export and reset before each call, so nothing is allocated per cell.
/// Read what you need inside the callback and do not keep the instance.
/// </para>
/// <para>
/// <b>Value and text.</b> A format writes either <see cref="Value"/> (a typed cell, for example a number or date in an
/// Excel sheet written with <see cref="KumikoExportValueMode.RawValue"/>) or <see cref="Text"/> (CSV, PDF and display-text
/// Excel cells). Setting only <see cref="Value"/> recomputes the text from the new value (invariant text in raw mode, the
/// column's formatted display text otherwise). Setting only <see cref="Text"/> makes the cell a text cell holding that
/// text, even in raw mode. Setting both writes both as given.
/// </para>
/// <para>
/// <b>Threading.</b> The callback runs where the values are read: on a thread-pool thread by default, and on the
/// calling thread with <see cref="KumikoExportOptions.ReadOnCallerThread"/>. A callback that touches UI state or objects
/// that are not thread-safe must set <c>ReadOnCallerThread</c>. A format may enumerate the rows more than once (the PDF
/// exporter does with <c>MeasurePageCount</c>), so a callback has to give the same answer for the same cell.
/// </para>
/// </remarks>
public sealed class KumikoExportingCell
{
    private object? _value;
    private string _text = string.Empty;

    internal KumikoExportingCell(string formatName) => FormatName = formatName;

    /// <summary>The kind of row the cell belongs to: the header, a data row, a group header, or a group or table summary row.</summary>
    public KumikoExportRowKind RowKind { get; private set; }

    /// <summary>The item of a <see cref="KumikoExportRowKind.Data"/> row; <see langword="null"/> for every other kind.</summary>
    public object? DataItem { get; private set; }

    /// <summary>
    /// The grid column of the cell, or <see langword="null"/> for a group key column
    /// (<see cref="KumikoExportGroupLayout.Columns"/>) and for the title of a group header row.
    /// </summary>
    public KumikoColumn? Column { get; private set; }

    /// <summary>The index of the cell's column in <see cref="KumikoExportSnapshot.Columns"/>.</summary>
    public int ColumnIndex { get; private set; }

    /// <summary>The name of the format being written: <c>CSV</c>, <c>Excel</c> or <c>PDF</c> (<see cref="IKumikoExporter.FormatName"/>).</summary>
    public string FormatName { get; }

    /// <summary>
    /// The cell's value as the column reads it, or <see langword="null"/>; for a header, group header or summary title
    /// the text. Assign a new value to replace it (see the remarks for how it relates to <see cref="Text"/>).
    /// </summary>
    public object? Value
    {
        get => _value;
        set => _value = value;
    }

    /// <summary>
    /// The text a text-based format writes. Never <see langword="null"/>; assigning <see langword="null"/> stores an
    /// empty string.
    /// </summary>
    public string Text
    {
        get => _text;
        set => _text = value ?? string.Empty;
    }

    /// <summary>
    /// The cell's look. Only written when <see cref="KumikoExportOptions.ApplyCellStyles"/> is set, and only by the
    /// Excel and PDF exporters (CSV ignores it); otherwise it starts as <see langword="null"/> and what is assigned is
    /// ignored. With <c>ApplyCellStyles</c> it starts as the style the grid would draw for a data cell: the cell
    /// resolver's style over the column's <see cref="KumikoColumn.CellStyle"/>, with the row resolver's style under both.
    /// That instance can be shared and reused, so assign a new <see cref="KumikoCellStyle"/> (or <see langword="null"/>
    /// for none) instead of changing it. A style replaces the whole look of the cell, so merge with the starting style
    /// (<see cref="KumikoCellStyle.Merge"/>) to keep parts of it.
    /// </summary>
    public KumikoCellStyle? Style { get; set; }

    /// <summary>
    /// Write an empty cell: no value and no text. The row and column structure does not change, so Excel's used range
    /// and the PDF's column bands stay as planned. A <see cref="Style"/> still applies to the empty cell.
    /// </summary>
    public bool Skip { get; set; }

    internal object? OriginalValue { get; private set; }

    internal string OriginalText { get; private set; } = string.Empty;

    internal void Begin(KumikoExportRowKind kind, object? dataItem, KumikoColumn? column, int columnIndex, object? value,
        string text, KumikoCellStyle? style)
    {
        RowKind = kind;
        DataItem = dataItem;
        Column = column;
        ColumnIndex = columnIndex;
        _value = value;
        _text = text;
        OriginalValue = value;
        OriginalText = text;
        Style = style;
        Skip = false;
    }
}
