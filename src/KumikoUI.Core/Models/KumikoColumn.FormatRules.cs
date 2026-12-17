using System.Collections.ObjectModel;

namespace KumikoUI.Core.Models;

// Declarative conditional formatting (#369): the rules of this column and what the renderer needs from them.
public partial class KumikoColumn
{
    private FormatRuleList? _formatRules;

    /// <summary>
    /// The conditional formatting rules of this column, evaluated in order for each of its cells (#369). Empty by
    /// default, which changes nothing. The first rule that sets a style member wins it, so a more specific rule goes first;
    /// a rule with <see cref="KumikoFormatRule.StopIfTrue"/> ends the evaluation for the cell. A change to the list or to
    /// a rule repaints the grid. Precedence of the cell's style, strongest first: <see cref="KumikoStyle.CellStyleResolver"/>,
    /// these rules, <see cref="CellStyle"/>, the row's style (<see cref="KumikoStyle.RowStyleResolver"/>, then the rules
    /// with <see cref="KumikoValueRule.ApplyToRow"/>), the grid's style. Never null.
    /// </summary>
    public IList<KumikoFormatRule> FormatRules => _formatRules ??= new FormatRuleList(this);

    /// <summary>The number of rules, without creating the list.</summary>
    internal int FormatRuleCount => _formatRules?.Count ?? 0;

    /// <summary>The rule at <paramref name="index"/> of <see cref="FormatRules"/>.</summary>
    internal KumikoFormatRule FormatRuleAt(int index) => _formatRules![index];

    /// <summary>Whether a rule needs this column's lowest and highest value.</summary>
    internal bool NeedsRange { get; private set; }

    /// <summary>Whether a value rule styles the whole row.</summary>
    internal bool HasRowRules { get; private set; }

    /// <summary>Whether any rule asks the cell to draw an icon, so the announcement can name its level.</summary>
    internal bool HasIconRule { get; private set; }

    /// <summary>The lowest and highest numeric value of the column in the view, when <see cref="HasRange"/>.</summary>
    internal double RangeMin, RangeMax;

    /// <summary>Whether <see cref="RangeMin"/> and <see cref="RangeMax"/> hold a numeric range (the column has a number).</summary>
    internal bool HasRange;

    /// <summary>The source content version the range was computed for; -1 for none.</summary>
    internal int RangeVersion = -1;

    private void OnFormatRulesChanged()
    {
        bool needs = false, row = false, icon = false;
        int count = FormatRuleCount;
        for (int i = 0; i < count; i++)
        {
            var rule = _formatRules![i];
            needs |= rule.NeedsRange;
            row |= rule is KumikoValueRule { ApplyToRow: true };
            icon |= rule is KumikoIconSetRule;
        }
        if (NeedsRange != needs) RangeVersion = -1;
        NeedsRange = needs;
        HasRowRules = row;
        HasIconRule = icon;
        RaisePropertyChanged(nameof(FormatRules));
    }

    private sealed class FormatRuleList(KumikoColumn owner) : Collection<KumikoFormatRule>
    {
        protected override void InsertItem(int index, KumikoFormatRule item)
        {
            ArgumentNullException.ThrowIfNull(item);
            base.InsertItem(index, item);
            item.Changed += owner.OnFormatRulesChanged;
            owner.OnFormatRulesChanged();
        }

        protected override void SetItem(int index, KumikoFormatRule item)
        {
            ArgumentNullException.ThrowIfNull(item);
            this[index].Changed -= owner.OnFormatRulesChanged;
            base.SetItem(index, item);
            item.Changed += owner.OnFormatRulesChanged;
            owner.OnFormatRulesChanged();
        }

        protected override void RemoveItem(int index)
        {
            this[index].Changed -= owner.OnFormatRulesChanged;
            base.RemoveItem(index);
            owner.OnFormatRulesChanged();
        }

        protected override void ClearItems()
        {
            foreach (var rule in this) rule.Changed -= owner.OnFormatRulesChanged;
            base.ClearItems();
            owner.OnFormatRulesChanged();
        }
    }
}
