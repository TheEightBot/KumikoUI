using System.ComponentModel;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>
/// Defines column types for data binding and rendering dispatch.
/// </summary>
public enum KumikoColumnType
{
    /// <summary>Plain text column.</summary>
    Text,
    /// <summary>Numeric column with numeric formatting.</summary>
    Numeric,
    /// <summary>Boolean column rendered as a checkbox.</summary>
    Boolean,
    /// <summary>Date/time column with date formatting.</summary>
    Date,
    /// <summary>Custom template column.</summary>
    Template,
    /// <summary>Image column.</summary>
    Image,
    /// <summary>Drop-down combo box column.</summary>
    ComboBox,
    /// <summary>Scroll-picker column.</summary>
    Picker,
    /// <summary>
    /// Read-only numeric column drawn as a progress bar. Configure it with
    /// <see cref="KumikoColumn.ProgressMinimum"/>, <see cref="KumikoColumn.ProgressMaximum"/>,
    /// <see cref="KumikoColumn.ProgressShowText"/>, <see cref="KumikoColumn.ProgressFillColor"/> and
    /// <see cref="KumikoColumn.Format"/>. Sorts and filters as numbers.
    /// </summary>
    ProgressBar,
    /// <summary>
    /// A column of row check boxes bound to the grid's <see cref="KumikoSelectionModel"/>, with a tri-state check-all
    /// box in its header. Use <see cref="KumikoSelectionColumn"/>, which applies the column's defaults. It has no
    /// cell text, is never edited, sorted or filtered, and is left out of copy.
    /// </summary>
    Selection,
    /// <summary>
    /// A time of day: <see cref="TimeOnly"/>, <see cref="TimeSpan"/> or the time part of a <see cref="DateTime"/>.
    /// Shown with <see cref="KumikoColumn.Format"/> ("t", the culture's short time, when it is not set) and
    /// edited in a <see cref="DrawnTimePicker"/> (<see cref="KumikoColumn.Use24HourTime"/>,
    /// <see cref="KumikoColumn.TimeMinuteStep"/>). Sorts earliest first on the first tap and filters by the
    /// time of day, to the minute.
    /// </summary>
    Time,
    /// <summary>
    /// A date with a time of day: <see cref="DateTime"/> or <see cref="DateTimeOffset"/>. Shown with
    /// <see cref="KumikoColumn.Format"/> ("g", the culture's short date and time, when it is not set) and edited in a
    /// <see cref="DrawnDatePicker"/> with its time row. Sorts newest first on the first tap and filters by the
    /// date and time, to the minute.
    /// </summary>
    DateTime,
    /// <summary>
    /// A column of chevrons that open and close the details of rows (<see cref="KumikoRowDetails"/>). Use
    /// <see cref="KumikoRowDetailsColumn"/>, which applies the column's defaults. It has no cell text, is never edited,
    /// sorted or filtered, and is left out of copy.
    /// </summary>
    RowDetailsToggle,

    /// <summary>
    /// Link-styled text (#375): drawn in <see cref="KumikoStyle.HyperlinkColor"/> with an underline, with a hand cursor over the
    /// text. A tap on the text, or Enter or Space on the current cell, raises <c>HyperlinkTapped</c> and then opens the cell's
    /// URI through the host's <c>UriLauncher</c> (<c>http</c>, <c>https</c>, <c>mailto</c> and <c>tel</c> only). The URI is the cell's value,
    /// or <see cref="KumikoColumn.HyperlinkUriPath"/> or <see cref="KumikoColumn.HyperlinkUriSelector"/> when the text
    /// differs from the link. Sorts, filters, searches and copies as text; it has no editor.
    /// </summary>
    Hyperlink,

    /// <summary>
    /// A small chart of a series of numbers (#401): a line, columns or win/loss bars, chosen by
    /// <see cref="KumikoColumn.SparklineKind"/>. The value is a <c>double[]</c>, a list of numbers or any other
    /// enumerable of numbers; <see cref="double.NaN"/> is a gap. Read-only: it has no editor, and it does not sort
    /// (unless the column has a <see cref="KumikoColumn.CustomComparer"/>), filter, search or total. Copying and
    /// exporting give a description of the series, such as "5 values, first 1, last 9, low 1, high 9"
    /// (<see cref="KumikoStrings.SparklineDescription"/>), which a screen reader announces too.
    /// </summary>
    Sparkline
}
