using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace SampleApp.Shared;

/// <summary>One row of the Filter Popup page.</summary>
public sealed class FilterPopupRow
{
    /// <summary>The customer's name.</summary>
    public string Name { get; set; } = "";

    /// <summary>A two-letter state code, relabeled with the state's name in the filter popup.</summary>
    public string State { get; set; } = "";

    /// <summary>A status; the popup lists Active first and hides Internal.</summary>
    public string Status { get; set; } = "";

    /// <summary>An order amount.</summary>
    public int Amount { get; set; }
}

/// <summary>
/// What the Filter Popup page shows, shared by the MAUI and Uno samples: rows, the <c>FilterValuesLoading</c> handler that
/// relabels the State column's codes and reorders and hides Status values, and a range popup for the Amount column.
/// </summary>
public static class FilterPopupDemo
{
    private static readonly string[] Names = { "Ada", "Grace", "Linus", "Margaret", "Alan", "Barbara", "Edsger", "Donald" };
    private static readonly string[] States = { "NY", "CA", "TX", "WA" };
    private static readonly string[] Statuses = { "Archived", "Active", "Pending", "Internal", "Active" };

    private static readonly Dictionary<string, string> StateNames = new()
    {
        ["NY"] = "New York", ["CA"] = "California", ["TX"] = "Texas", ["WA"] = "Washington",
    };

    /// <summary>Builds the page's rows.</summary>
    public static List<FilterPopupRow> CreateRows() =>
        Enumerable.Range(1, 60).Select(i => new FilterPopupRow
        {
            Name = $"{Names[i % Names.Length]} {i}",
            State = States[i % States.Length],
            Status = Statuses[i % Statuses.Length],
            Amount = i * 17 % 900,
        }).ToList();

    /// <summary>
    /// The <c>FilterValuesLoading</c> handler: State shows "New York" for "NY" (the filter still holds the code), Status
    /// lists Active first then the rest as they are, without Internal.
    /// </summary>
    /// <param name="sender">The data source.</param>
    /// <param name="e">The value list being built.</param>
    public static void OnFilterValuesLoading(object? sender, KumikoFilterValuesLoadingEventArgs e)
    {
        switch (e.Column.PropertyName)
        {
            case nameof(FilterPopupRow.State):
                foreach (var value in e.Values)
                    if (StateNames.TryGetValue(value.Value, out var name))
                        value.DisplayText = name;
                break; // the popup sorts by the new text

            case nameof(FilterPopupRow.Status):
                for (int i = e.Values.Count - 1; i >= 0; i--)
                    if (e.Values[i].Value == "Internal")
                        e.Values.RemoveAt(i);
                var active = e.Values.FirstOrDefault(v => v.Value == "Active");
                if (active != null)
                {
                    e.Values.Remove(active);
                    e.Values.Insert(0, active);
                }
                e.KeepOrder = true; // Active first, then the order the popup would have used
                break;
        }
    }

    /// <summary>The factory for the Amount column: a drawn list of ranges instead of the value list.</summary>
    /// <param name="context">What the grid gives a column's <c>FilterPopupFactory</c>.</param>
    /// <returns>The popup.</returns>
    public static DrawnComponent? CreateRangePopup(KumikoFilterPopupContext context) => new RangePopup(context);

    /// <summary>
    /// A filter popup of the app's own: three ranges of the amount and "Any amount". A click, or Up, Down and Enter,
    /// applies the range as numeric conditions through the context, which closes the popup; Escape closes it.
    /// </summary>
    public sealed class RangePopup : DrawnComponent
    {
        private static readonly (string Label, double? Min, double? Max)[] Ranges =
        {
            ("Under 100", null, 100),
            ("100 to 499", 100, 500),
            ("500 and over", 500, null),
            ("Any amount", null, null),
        };

        private readonly KumikoFilterPopupContext _context;
        private readonly KumikoPaint _fill = new() { IsAntiAlias = true };
        private readonly KumikoPaint _border = new() { IsAntiAlias = true, StrokeWidth = 1f };
        private readonly KumikoPaint _text;
        private readonly float _rowHeight;
        private int _hover;

        /// <summary>Creates the popup for the Amount column.</summary>
        /// <param name="context">What the grid gave the column's <c>FilterPopupFactory</c>.</param>
        public RangePopup(KumikoFilterPopupContext context)
        {
            _context = context;
            _text = new KumikoPaint { IsAntiAlias = true, Font = context.Style.CellFont };
            _rowHeight = context.Style.CellFont.Size * 2.2f; // the style's fonts already follow the system's text size
            Bounds = new KumikoRect(0, 0, context.Style.CellFont.Size * 13f, _rowHeight * Ranges.Length + 8);
            // Start on the range the column is filtered to, else on "Any amount"
            _hover = Array.FindIndex(Ranges, r => Matches(r, context.ActiveFilter));
            if (_hover < 0) _hover = Ranges.Length - 1;
        }

        private static bool Matches((string Label, double? Min, double? Max) range, FilterDescription? filter)
        {
            if (filter?.Condition1 == null) return range.Min == null && range.Max == null;
            double? min = null, max = null;
            foreach (var condition in new[] { filter.Condition1, filter.Condition2 })
            {
                if (condition?.Value is not double value) continue;
                if (condition.NumericOperator == NumericFilterOperator.GreaterThanOrEqual) min = value;
                else if (condition.NumericOperator == NumericFilterOperator.LessThan) max = value;
            }
            return min == range.Min && max == range.Max;
        }

        private KumikoRect RowRect(int i) => new(Bounds.X + 4, Bounds.Y + 4 + i * _rowHeight, Bounds.Width - 8, _rowHeight);

        private int RowAt(float x, float y)
        {
            for (int i = 0; i < Ranges.Length; i++)
            {
                var row = RowRect(i);
                if (x >= row.X && x <= row.Right && y >= row.Y && y < row.Bottom) return i;
            }
            return -1;
        }

        private void Choose(int index)
        {
            var (_, min, max) = Ranges[index];
            if (min == null && max == null)
            {
                _context.Apply(null);
                return;
            }

            var filter = new FilterDescription(_context.Column) { Combination = FilterCombination.And };
            if (min != null)
                filter.Condition1 = new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThanOrEqual, Value = min.Value };
            if (max != null)
            {
                var upper = new FilterCondition { NumericOperator = NumericFilterOperator.LessThan, Value = max.Value };
                if (filter.Condition1 == null) filter.Condition1 = upper;
                else filter.Condition2 = upper;
            }
            _context.Apply(filter);
        }

        /// <inheritdoc />
        public override void OnDraw(IDrawingContext ctx)
        {
            var style = _context.Style;
            _fill.Color = style.BackgroundColor;
            _border.Color = style.HeaderBorderColor;
            ctx.FillRoundRect(Bounds, 6f, _fill);
            ctx.DrawRoundRect(Bounds, 6f, _border);

            _text.Color = style.CellTextColor;
            for (int i = 0; i < Ranges.Length; i++)
            {
                var row = RowRect(i);
                if (i == _hover)
                {
                    _fill.Color = style.AccentColor.WithAlpha(40);
                    ctx.FillRoundRect(row, 4f, _fill);
                }
                ctx.DrawTextInRect(Ranges[i].Label, new KumikoRect(row.X + 8, row.Y, row.Width - 16, row.Height), _text,
                    KumikoTextAlignment.Left, KumikoVerticalAlignment.Center);
            }
        }

        /// <inheritdoc />
        public override bool OnPointerMove(KumikoPointerEventArgs e)
        {
            int hover = RowAt(e.X, e.Y);
            if (hover >= 0 && hover != _hover) { _hover = hover; InvalidateVisual(); }
            return true;
        }

        /// <inheritdoc />
        public override bool OnPointerDown(KumikoPointerEventArgs e) => true;

        /// <inheritdoc />
        public override bool OnPointerUp(KumikoPointerEventArgs e)
        {
            int row = RowAt(e.X, e.Y);
            if (row >= 0) Choose(row);
            return true;
        }

        /// <inheritdoc />
        public override bool OnKeyDown(KumikoKeyEventArgs e)
        {
            switch (e.Key)
            {
                case KumikoKey.Down: _hover = Math.Min(Ranges.Length - 1, _hover + 1); InvalidateVisual(); return true;
                case KumikoKey.Up: _hover = Math.Max(0, _hover - 1); InvalidateVisual(); return true;
                case KumikoKey.Enter: Choose(_hover); return true;
                case KumikoKey.Escape: _context.Close(); return true;
            }
            return false;
        }
    }
}
