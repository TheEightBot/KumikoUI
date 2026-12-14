using System.Globalization;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Rendering;

/// <summary>Declarative conditional formatting: value rules, color scales, data bars and icon sets (#369).</summary>
public class ConditionalFormattingTests
{
    private static readonly KumikoColor Red = new(200, 10, 10);
    private static readonly KumikoColor Green = new(10, 200, 10);
    private static readonly KumikoColor Blue = new(10, 10, 200);
    private static readonly KumikoColor Yellow = new(220, 220, 10);

    private static KumikoComparer Comparer => KumikoComparer.Default;

    private static bool Matches(KumikoValueRule rule, object? value, string? text = null, KumikoComparer? comparer = null) =>
        rule.Matches(value, text ?? (value?.ToString() ?? string.Empty), comparer ?? Comparer);

    private static KumikoValueRule Rule(KumikoRuleOperator op, object? value = null, object? value2 = null) =>
        new() { Operator = op, Value = value, Value2 = value2 };

    // ── Value rule matching ──

    [Theory]
    [InlineData(KumikoRuleOperator.Greater, 100000, 100001, true)]
    [InlineData(KumikoRuleOperator.Greater, 100000, 100000, false)]
    [InlineData(KumikoRuleOperator.GreaterOrEqual, 100000, 100000, true)]
    [InlineData(KumikoRuleOperator.Less, 100000, 99999, true)]
    [InlineData(KumikoRuleOperator.LessOrEqual, 100000, 100000, true)]
    [InlineData(KumikoRuleOperator.LessOrEqual, 100000, 100001, false)]
    [InlineData(KumikoRuleOperator.Equal, 5, 5, true)]
    [InlineData(KumikoRuleOperator.Equal, 5, 6, false)]
    [InlineData(KumikoRuleOperator.NotEqual, 5, 6, true)]
    [InlineData(KumikoRuleOperator.NotEqual, 5, 5, false)]
    public void Operators_OnIntegers(KumikoRuleOperator op, int rule, int cell, bool expected) =>
        Assert.Equal(expected, Matches(Rule(op, rule), cell));

    [Theory]
    [InlineData("100000", 100000.5, true)]      // a text from XAML is converted to the cell's number type
    [InlineData("100000", 99999.99, false)]
    [InlineData("1e5", 100001.0, true)]
    public void AXamlText_IsComparedAsANumber_AgainstNumericCells(string rule, double cell, bool expected) =>
        Assert.Equal(expected, Matches(Rule(KumikoRuleOperator.Greater, rule), cell));

    [Fact]
    public void Numbers_OfDifferentTypes_CompareByValue()
    {
        Assert.True(Matches(Rule(KumikoRuleOperator.Equal, 5m), 5));
        Assert.True(Matches(Rule(KumikoRuleOperator.Greater, 5), 5.5m));
        Assert.True(Matches(Rule(KumikoRuleOperator.Less, 5.5), (long)5));
        Assert.True(Matches(Rule(KumikoRuleOperator.Equal, "5"), 5.0f));
    }

    [Fact]
    public void Between_IncludesBothBounds_AndNeedsBoth()
    {
        var rule = Rule(KumikoRuleOperator.Between, 10, 20);

        Assert.True(Matches(rule, 10));
        Assert.True(Matches(rule, 15));
        Assert.True(Matches(rule, 20));
        Assert.False(Matches(rule, 9));
        Assert.False(Matches(rule, 21));
        Assert.False(Matches(Rule(KumikoRuleOperator.Between, 10), 15)); // no upper bound
    }

    [Fact]
    public void Dates_AreConvertedFromText()
    {
        var rule = Rule(KumikoRuleOperator.Less, "2024-01-15");

        Assert.True(Matches(rule, new DateTime(2024, 1, 14)));
        Assert.False(Matches(rule, new DateTime(2024, 1, 15)));
        Assert.True(Matches(Rule(KumikoRuleOperator.Equal, "2024-01-15"), new DateOnly(2024, 1, 15)));
        Assert.True(Matches(Rule(KumikoRuleOperator.Greater, "13:30"), new TimeOnly(14, 0)));
        Assert.True(Matches(Rule(KumikoRuleOperator.Greater, "1.00:00:00"), TimeSpan.FromHours(30)));
    }

    private enum Level { Low, Mid, High }

    [Fact]
    public void BooleansAndEnums_AreConvertedFromText()
    {
        Assert.True(Matches(Rule(KumikoRuleOperator.Equal, "true"), true));
        Assert.False(Matches(Rule(KumikoRuleOperator.Equal, "true"), false));
        Assert.True(Matches(Rule(KumikoRuleOperator.Equal, "high"), Level.High));
        Assert.True(Matches(Rule(KumikoRuleOperator.NotEqual, "High"), Level.Low));
    }

    [Fact]
    public void Text_UsesTheGridsComparer_IgnoringCaseByDefault()
    {
        Assert.True(Matches(Rule(KumikoRuleOperator.Equal, "oslo"), "Oslo"));
        Assert.True(Matches(Rule(KumikoRuleOperator.Contains, "SLO"), "Oslo"));
        Assert.True(Matches(Rule(KumikoRuleOperator.StartsWith, "os"), "Oslo"));
        Assert.True(Matches(Rule(KumikoRuleOperator.EndsWith, "LO"), "Oslo"));
        Assert.False(Matches(Rule(KumikoRuleOperator.StartsWith, "lo"), "Oslo"));

        var strict = new KumikoComparer(CultureInfo.InvariantCulture, CompareOptions.None);
        Assert.False(Matches(Rule(KumikoRuleOperator.Equal, "oslo"), "Oslo", comparer: strict));
        Assert.False(Matches(Rule(KumikoRuleOperator.Contains, "SLO"), "Oslo", comparer: strict));
        Assert.True(Matches(Rule(KumikoRuleOperator.Contains, "slo"), "Oslo", comparer: strict));
    }

    [Fact]
    public void TextOperators_ReadTheDisplayText_NotTheValue()
    {
        var rule = Rule(KumikoRuleOperator.StartsWith, "$");

        Assert.True(rule.Matches(1234.5m, "$1,234.50", Comparer));
        Assert.False(rule.Matches(1234.5m, "1,234.50", Comparer));
    }

    [Fact]
    public void Blank_IsNullOrWhiteSpaceText()
    {
        var blank = Rule(KumikoRuleOperator.IsBlank);
        var filled = Rule(KumikoRuleOperator.IsNotBlank);

        Assert.True(Matches(blank, null, ""));
        Assert.True(Matches(blank, "", ""));
        Assert.True(Matches(blank, "   ", "   "));
        Assert.False(Matches(blank, "x"));
        Assert.False(Matches(blank, 0, "0"));
        Assert.True(Matches(filled, 0, "0"));
        Assert.False(Matches(filled, null, ""));
        Assert.False(Matches(filled, " ", " "));
    }

    [Fact]
    public void ANullCellValue_OnlyEqualsANullRuleValue()
    {
        Assert.True(Matches(Rule(KumikoRuleOperator.Equal), null, ""));
        Assert.False(Matches(Rule(KumikoRuleOperator.Equal, 5), null, ""));
        Assert.True(Matches(Rule(KumikoRuleOperator.NotEqual, 5), null, ""));
        Assert.False(Matches(Rule(KumikoRuleOperator.Greater, 5), null, ""));
        Assert.False(Matches(Rule(KumikoRuleOperator.Less, 5), null, ""));
    }

    [Fact]
    public void ValuesOfAnotherKind_DoNotMatch_ExceptNotEqual()
    {
        var text = "abc";

        Assert.False(Matches(Rule(KumikoRuleOperator.Greater, 5), text));
        Assert.False(Matches(Rule(KumikoRuleOperator.Equal, 5), text));
        Assert.True(Matches(Rule(KumikoRuleOperator.NotEqual, 5), text));
        Assert.False(Matches(Rule(KumikoRuleOperator.Equal, "nonsense"), 5));
    }

    [Fact]
    public void Predicate_WinsOverTheOperator()
    {
        var rule = new KumikoValueRule { Operator = KumikoRuleOperator.Equal, Value = 1, Predicate = v => v is int i && i % 2 == 0 };

        Assert.True(Matches(rule, 4));
        Assert.False(Matches(rule, 1));
    }

    [Fact]
    public void ChangingTheRuleValue_ConvertsAgain()
    {
        var rule = Rule(KumikoRuleOperator.Greater, "10");
        Assert.True(Matches(rule, 11));

        rule.Value = "20";

        Assert.False(Matches(rule, 11));
        Assert.True(Matches(rule, 21));
    }

    // ── Rendering ──

    private static RenderHarness Grid(Action<RenderHarness>? configure = null) =>
        RenderHarness.Create(rows: 10, width: 600, height: 400, configure: configure);

    private static IEnumerable<DrawOp> TextOf(RecordingDrawingContext ctx, string text) => ctx.Texts.Where(o => o.Text == text);

    [Fact]
    public void NoRules_ChangeNothing()
    {
        var baseline = Grid().Render();
        var h = Grid(g => g.Column("Salary").FormatRules.Clear());

        Assert.Equal(baseline.Ops.Count, h.Render().Ops.Count);
        Assert.Equal(0, h.Column("Salary").FormatRules.Count);
    }

    [Fact]
    public void AValueRule_StylesOnlyTheMatchingCells()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoValueRule
        {
            Operator = KumikoRuleOperator.GreaterOrEqual, Value = "1050", Style = new KumikoCellStyle { TextColor = Red },
        }));

        var ctx = h.Render();

        for (int i = 0; i < 10; i++)
        {
            var text = Assert.Single(TextOf(ctx, (1000 + i * 10).ToString(CultureInfo.CurrentCulture)));
            Assert.Equal(i >= 5 ? Red : h.Style.CellTextColor, text.Color);
        }
    }

    [Fact]
    public void AValueRule_CanSetTheBackground_AndTheFont()
    {
        var bold = new KumikoFont("Default", 15, bold: true);
        var h = Grid(g => g.Column("Age").FormatRules.Add(new KumikoValueRule
        {
            Operator = KumikoRuleOperator.Equal, Value = 20, Style = new KumikoCellStyle { BackgroundColor = Yellow, Font = bold },
        }));

        var ctx = h.Render();

        Assert.Equal(2, ctx.Fills.Count(f => f.Color == Yellow)); // rows 0 and 5
        Assert.All(TextOf(ctx, "20"), t => Assert.Equal(bold, t.Font));
    }

    [Fact]
    public void Precedence_ResolverBeatsRulesBeatsTheColumnStyle()
    {
        var h = Grid(g =>
        {
            var salary = g.Column("Salary");
            salary.CellStyle = new KumikoCellStyle { TextColor = Blue, BackgroundColor = Blue };
            salary.FormatRules.Add(new KumikoValueRule
            {
                Operator = KumikoRuleOperator.GreaterOrEqual, Value = 1000, Style = new KumikoCellStyle { TextColor = Green, BackgroundColor = Green },
            });
            g.Style.CellStyleResolver = (item, col) =>
                col.PropertyName == "Salary" && ((RenderHarness.Person)item).Name == "P02" ? new KumikoCellStyle { TextColor = Red } : null;
        });

        var ctx = h.Render();

        Assert.Equal(Red, Assert.Single(TextOf(ctx, "1020")).Color);        // the resolver's text color
        Assert.Equal(Green, Assert.Single(TextOf(ctx, "1030")).Color);      // the rule's text color
        Assert.Equal(10, ctx.Fills.Count(f => f.Color == Green && Math.Abs(f.Rect.X - 400) < 0.01f)); // rule background, also under the resolver
        Assert.DoesNotContain(ctx.Fills, f => f.Color == Blue);              // the column style loses every member
    }

    [Fact]
    public void ARuleMemberThatIsNotSet_FallsThroughToTheColumnStyle()
    {
        var h = Grid(g =>
        {
            var salary = g.Column("Salary");
            salary.CellStyle = new KumikoCellStyle { BackgroundColor = Blue };
            salary.FormatRules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.Equal, Value = 1000, Style = new KumikoCellStyle { TextColor = Red } });
        });

        var ctx = h.Render();

        Assert.Equal(Red, Assert.Single(TextOf(ctx, "1000")).Color);
        Assert.Equal(10, ctx.Fills.Count(f => f.Color == Blue));
    }

    [Fact]
    public void TheRowStyle_IsWeakerThanRules()
    {
        var h = Grid(g =>
        {
            g.Style.RowStyleResolver = _ => new KumikoRowStyle { TextColor = Blue };
            g.Column("Salary").FormatRules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.Equal, Value = 1000, Style = new KumikoCellStyle { TextColor = Red } });
        });

        var ctx = h.Render();

        Assert.Equal(Red, Assert.Single(TextOf(ctx, "1000")).Color);
        Assert.Equal(Blue, Assert.Single(TextOf(ctx, "1010")).Color);
    }

    [Fact]
    public void TheFirstRuleThatSetsAMember_WinsIt()
    {
        var h = Grid(g =>
        {
            var rules = g.Column("Salary").FormatRules;
            rules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.GreaterOrEqual, Value = 1050, Style = new KumikoCellStyle { TextColor = Red } });
            rules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.GreaterOrEqual, Value = 1000, Style = new KumikoCellStyle { TextColor = Green, BackgroundColor = Yellow } });
        });

        var ctx = h.Render();

        Assert.Equal(Red, Assert.Single(TextOf(ctx, "1050")).Color);         // both match: the first one's text color
        Assert.Equal(Green, Assert.Single(TextOf(ctx, "1040")).Color);
        Assert.Equal(10, ctx.Fills.Count(f => f.Color == Yellow));           // the background only the second one sets
    }

    [Fact]
    public void StopIfTrue_EndsEvaluationOnlyWhenTheRuleApplied()
    {
        var h = Grid(g =>
        {
            var rules = g.Column("Salary").FormatRules;
            rules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.GreaterOrEqual, Value = 1050, StopIfTrue = true, Style = new KumikoCellStyle { TextColor = Red } });
            rules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.GreaterOrEqual, Value = 1000, Style = new KumikoCellStyle { BackgroundColor = Yellow } });
        });

        var ctx = h.Render();

        Assert.Equal(5, ctx.Fills.Count(f => f.Color == Yellow));            // rows 0..4 only: rows 5..9 stopped at the first rule
    }

    [Fact]
    public void ApplyToRow_StylesTheWholeRow_AndTheResolverStillWins()
    {
        var h = Grid(g =>
        {
            g.Column("Age").FormatRules.Add(new KumikoValueRule
            {
                Operator = KumikoRuleOperator.Equal, Value = 20, ApplyToRow = true,
                Style = new KumikoCellStyle { BackgroundColor = Yellow, TextColor = Red },
            });
            g.Style.RowStyleResolver = item =>
                ((RenderHarness.Person)item).Name == "P05" ? new KumikoRowStyle { BackgroundColor = Blue } : null;
        });

        var ctx = h.Render();

        Assert.NotEmpty(RenderHarness.RowBackgrounds(ctx, h.RowTop(0), 600).Where(f => f.Color == Yellow));
        Assert.Empty(RenderHarness.RowBackgrounds(ctx, h.RowTop(1), 600).Where(f => f.Color == Yellow));
        // Row 5 matches too, but the resolver's background wins; the rule's text color fills in what the resolver left out
        Assert.NotEmpty(RenderHarness.RowBackgrounds(ctx, h.RowTop(5), 600).Where(f => f.Color == Blue));
        Assert.Equal(Red, Assert.Single(TextOf(ctx, "P05")).Color);
        Assert.Equal(Red, Assert.Single(TextOf(ctx, "P00")).Color);          // every cell of the row, not only the Age cell
        Assert.Equal(h.Style.CellTextColor, Assert.Single(TextOf(ctx, "P01")).Color);
    }

    [Fact]
    public void ARowRule_DoesNotStyleItsOwnCellAsACellRule()
    {
        var h = Grid(g => g.Column("Age").FormatRules.Add(new KumikoValueRule
        {
            Operator = KumikoRuleOperator.Equal, Value = 20, ApplyToRow = true, Style = new KumikoCellStyle { BackgroundColor = Yellow },
        }));

        var ctx = h.Render();

        // Only the row backgrounds (full-width), no extra per-cell fill
        Assert.All(ctx.Fills.Where(f => f.Color == Yellow), f => Assert.True(f.Rect.Width >= 600));
    }

    [Fact]
    public void ARowRuleBorder_IsTheRowsBorder()
    {
        var h = Grid(g => g.Column("Age").FormatRules.Add(new KumikoValueRule
        {
            Operator = KumikoRuleOperator.Equal, Value = 20, ApplyToRow = true,
            Style = new KumikoCellStyle { BorderColor = Red, BorderSides = KumikoBorderSides.Bottom },
        }));

        var ctx = h.Render();

        Assert.Equal(2, ctx.Ops.Count(o => o.Kind == DrawOpKind.FillRect && o.Color == Red && o.Rect.Width > 500)); // rows 0 and 5
    }

    // ── Color scales ──

    [Fact]
    public void AColorScale_RunsFromTheMinimumToTheMaximumOfTheColumn()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoColorScaleRule { MinColor = new KumikoColor(0, 0, 0), MaxColor = new KumikoColor(200, 100, 50) }));

        var ctx = h.Render();
        var fills = ctx.Fills.Where(f => Math.Abs(f.Rect.X - 400) < 0.01f && Math.Abs(f.Rect.Width - 150) < 0.01f).OrderBy(f => f.Rect.Y).ToList();

        Assert.Equal(10, fills.Count);
        Assert.Equal(new KumikoColor(0, 0, 0), fills[0].Color);
        Assert.Equal(new KumikoColor(200, 100, 50), fills[9].Color);
        var middle = fills.Single(f => Math.Abs(f.Rect.Y - h.RowTop(5)) < 0.01f).Color; // 1050: 5/9 of the range
        Assert.InRange(middle.R, 109, 113);
        Assert.InRange(middle.G, 54, 57);
    }

    [Fact]
    public void AThreeColorScale_PassesThroughTheMiddleColor()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoColorScaleRule
        {
            MinColor = Red, MidColor = Yellow, MaxColor = Green, Minimum = 1000, Maximum = 1080,
        }));

        var ctx = h.Render();
        KumikoColor At(int row) => ctx.Fills.Single(f => Math.Abs(f.Rect.X - 400) < 0.01f && Math.Abs(f.Rect.Y - h.RowTop(row)) < 0.01f && Math.Abs(f.Rect.Width - 150) < 0.01f).Color;

        Assert.Equal(Red, At(0));
        Assert.Equal(Yellow, At(4));   // 1040 is halfway between 1000 and 1080
        Assert.Equal(Green, At(8));    // 1080
        Assert.Equal(Green, At(9));    // above the maximum: cut to it
    }

    [Fact]
    public void ColorScaleBounds_CanBeSetAboveOrBelowTheData()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoColorScaleRule
        {
            MinColor = new KumikoColor(0, 0, 0), MaxColor = new KumikoColor(100, 100, 100), Minimum = 0, Maximum = 2000,
        }));

        var ctx = h.Render();

        var first = ctx.Fills.Single(f => Math.Abs(f.Rect.X - 400) < 0.01f && Math.Abs(f.Rect.Y - h.RowTop(0)) < 0.01f && Math.Abs(f.Rect.Width - 150) < 0.01f);
        Assert.Equal(50, first.Color.R); // 1000 of 0..2000
    }

    [Fact]
    public void ColorScale_IgnoresCellsThatAreNotNumbers()
    {
        var h = Grid(g => g.Column("City").FormatRules.Add(new KumikoColorScaleRule { MinColor = Red, MaxColor = Green }));

        Assert.DoesNotContain(h.Render().Fills, f => f.Color == Red || f.Color == Green);
    }

    [Fact]
    public void ColorScale_OnAColumnWithOneValue_UsesTheMiddle()
    {
        var h = Grid(g =>
        {
            foreach (var p in g.People) p.Salary = 500;
            g.Source.Refresh();
            g.Column("Salary").FormatRules.Add(new KumikoColorScaleRule { MinColor = new KumikoColor(0, 0, 0), MaxColor = new KumikoColor(100, 100, 100) });
        });

        var fill = h.Render().Fills.First(f => Math.Abs(f.Rect.X - 400) < 0.01f && Math.Abs(f.Rect.Width - 150) < 0.01f);
        Assert.Equal(50, fill.Color.R);
    }

    // ── Column ranges ──

    [Fact]
    public void TheRange_IsTheColumnsOverTheRowsInTheView()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoColorScaleRule()));
        h.Render();
        var salary = h.Column("Salary");
        Assert.True(salary.HasRange);
        Assert.Equal(1000, salary.RangeMin);
        Assert.Equal(1090, salary.RangeMax);

        h.Source.SetFilter(p => ((RenderHarness.Person)p).Age >= 23); // rows 3, 4, 8, 9: 1030, 1040, 1080, 1090
        h.Render();

        Assert.Equal(1030, salary.RangeMin);
        Assert.Equal(1090, salary.RangeMax);
    }

    [Fact]
    public void TheRange_IsRecomputedAfterAnItemChange_AndNotOnEveryFrame()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoColorScaleRule()));
        h.Render();
        var salary = h.Column("Salary");

        // A sentinel survives frames of unchanged data: nothing is scanned
        salary.RangeMax = 12345;
        h.Render();
        h.Render();
        Assert.Equal(12345, salary.RangeMax);

        h.People[0].Salary = 7000m;
        h.Source.Refresh();
        h.Render();

        Assert.Equal(7000, salary.RangeMax);
    }

    [Fact]
    public void AColumnWithoutRangeRules_IsNeverScanned()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.Greater, Value = 1 }));

        h.Render();

        Assert.False(h.Column("Salary").HasRange);
        Assert.Equal(-1, h.Column("Salary").RangeVersion);
    }

    [Fact]
    public void ExplicitBounds_NeedNoScan()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoColorScaleRule { Minimum = 0, Maximum = 100 }));

        h.Render();

        Assert.False(h.Column("Salary").NeedsRange);
        Assert.Equal(-1, h.Column("Salary").RangeVersion);
    }

    [Fact]
    public void AColumnWithNoNumbers_HasNoRange_AndDrawsNoScale()
    {
        var h = Grid(g => g.Column("City").FormatRules.Add(new KumikoColorScaleRule()));

        h.Render();

        Assert.False(h.Column("City").HasRange);
    }

    // ── Data bars ──

    [Fact]
    public void ADataBar_IsDrawnBehindTheText_InProportionToTheValue()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoDataBarRule { FillColor = Yellow }));

        var ctx = h.Render();
        var bars = ctx.Fills.Where(f => f.Color == Yellow).OrderBy(f => f.Rect.Y).ToList();

        Assert.Equal(9, bars.Count);                         // the lowest value is an empty bar: nothing is drawn
        Assert.Equal(148, bars[^1].Rect.Width, 2);           // the highest: the column's width less 2
        Assert.True(bars[5].Rect.Width > bars[4].Rect.Width);
        int barIndex = bars[^1].Index;
        Assert.True(barIndex < TextOf(ctx, "1090").Single().Index, "the bar goes under the text");
    }

    // ── Icon sets ──

    [Fact]
    public void AnIconSet_DrawsOneIconPerNumericCell_ByLevel()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoIconSetRule { IconSet = KumikoIconSet.Arrows3 }));

        var ctx = h.Render();

        // 10 rows, 0..100 percent in steps of 11.1: rows 0-2 low, 3-6 middle (66.7 is under 67), 7-9 high
        var arrows = ctx.Polygons.OrderBy(p => p.Rect.Y).ToList();
        Assert.Equal(10, arrows.Count);
        Assert.Equal(3, arrows.Count(a => a.Color == new KumikoColor(214, 66, 60)));
        Assert.Equal(4, arrows.Count(a => a.Color == new KumikoColor(236, 168, 32)));
        Assert.Equal(3, arrows.Count(a => a.Color == new KumikoColor(52, 160, 84)));
    }

    [Fact]
    public void AnIconSet_TakesRoomFromTheText_AndCanHideTheValue()
    {
        var plain = Grid().Render();
        var withIcon = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoIconSetRule())).Render();
        var iconOnly = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoIconSetRule { ShowValue = false })).Render();

        float PlainX(string t) => TextOf(plain, t).Single().Rect.X;
        float IconX(string t) => TextOf(withIcon, t).Single().Rect.X;

        Assert.True(IconX("1020") > PlainX("1020") + 10f);
        Assert.Empty(TextOf(iconOnly, "1020"));
        Assert.Empty(iconOnly.Polygons.Where(p => p.Rect.Width <= 0));
    }

    [Theory]
    [InlineData(KumikoIconSet.Circles3)]
    [InlineData(KumikoIconSet.Flags3)]
    public void TheOtherIconSets_Draw(KumikoIconSet set)
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoIconSetRule { IconSet = set }));

        var ctx = h.Render();

        if (set == KumikoIconSet.Circles3) Assert.Equal(10, ctx.Ops.Count(o => o.Kind == DrawOpKind.FillRoundRect && o.Rect.Width == o.Rect.Height));
        else Assert.Equal(10, ctx.Polygons.Count());
    }

    [Fact]
    public void IconThresholds_AreAPercentOfTheRange()
    {
        var rule = new KumikoIconSetRule();
        rule.Thresholds.Clear();
        rule.Thresholds.Add(10);
        rule.Thresholds.Add(90);

        Assert.Equal(0, rule.LevelAt(0.05));
        Assert.Equal(1, rule.LevelAt(0.10));
        Assert.Equal(1, rule.LevelAt(0.89));
        Assert.Equal(2, rule.LevelAt(0.90));
        Assert.Equal(2, rule.LevelAt(1.0));
        Assert.Equal(0, rule.LevelAt(-3));
    }

    [Fact]
    public void ThresholdsOfTheWrongCount_FallBackToTheDefaults()
    {
        var rule = new KumikoIconSetRule();
        rule.Thresholds.Add(99);

        Assert.Equal(1, rule.LevelAt(0.5));
        Assert.Equal(2, rule.LevelAt(0.7));
        Assert.Equal(0, rule.LevelAt(0.3));
    }

    [Fact]
    public void AnIconSet_IsAnnounced_ToScreenReaders()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoIconSetRule()));
        h.Render();
        var salary = h.Column("Salary");

        Assert.Equal("1000, Low", h.Source.GetCellAnnouncementText(0, salary));
        Assert.Equal("1050, Medium", h.Source.GetCellAnnouncementText(5, salary));
        Assert.Equal("1090, High", h.Source.GetCellAnnouncementText(9, salary));
        Assert.Equal("P03", h.Source.GetCellAnnouncementText(3, h.Column("Name")));
    }

    [Fact]
    public void TheAnnouncedLevel_FollowsTheGridsLanguage()
    {
        var h = Grid(g =>
        {
            g.Column("Salary").FormatRules.Add(new KumikoIconSetRule());
            g.Source.Strings = KumikoStrings.ForCulture(new CultureInfo("de"));
        });
        h.Render();

        Assert.Equal("1000 (Niedrig)", h.Source.GetCellAnnouncementText(0, h.Column("Salary")));
    }

    [Fact]
    public void ACellWithoutAnIcon_IsAnnouncedAsBefore()
    {
        var h = Grid(g => g.Column("Salary").FormatRules.Add(new KumikoIconSetRule { Minimum = 2000, Maximum = 3000 }));
        h.Render();

        // Below the range: still a (low) icon; a blank cell has none
        h.People[1].Salary = 0;
        Assert.Equal("1000, Low", h.Source.GetCellAnnouncementText(0, h.Column("Salary")));
        Assert.Equal("P01", h.Source.GetCellAnnouncementText(1, h.Column("Name")));
    }

    // ── DisableConditionalColors ──

    [Fact]
    public void DisableConditionalColors_TurnsScalesAndBarsOff_ButNotValueRulesOrIcons()
    {
        var h = Grid(g =>
        {
            g.Style.DisableConditionalColors = true;
            var rules = g.Column("Salary").FormatRules;
            rules.Add(new KumikoColorScaleRule { MinColor = Red, MaxColor = Green });
            rules.Add(new KumikoDataBarRule { FillColor = Yellow });
            rules.Add(new KumikoIconSetRule());
            rules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.Equal, Value = 1000, Style = new KumikoCellStyle { TextColor = Blue } });
        });

        var ctx = h.Render();

        Assert.DoesNotContain(ctx.Fills, f => f.Color == Red || f.Color == Green || f.Color == Yellow);
        Assert.Equal(10, ctx.Polygons.Count());
        Assert.Equal(Blue, Assert.Single(TextOf(ctx, "1000")).Color);
    }

    // ── The rule list ──

    [Fact]
    public void ChangingTheRules_RaisesPropertyChanged_SoTheGridRepaints()
    {
        var column = new KumikoColumn { PropertyName = "Salary" };
        var names = new List<string?>();
        column.PropertyChanged += (_, e) => names.Add(e.PropertyName);

        var rule = new KumikoValueRule();
        column.FormatRules.Add(rule);
        rule.Value = 5;
        rule.Style = new KumikoCellStyle { TextColor = Red };
        column.FormatRules.Remove(rule);
        rule.Value = 6; // detached: no longer reported
        column.FormatRules.Add(new KumikoColorScaleRule());
        column.FormatRules.Clear();

        Assert.Equal(6, names.Count(n => n == nameof(KumikoColumn.FormatRules)));
    }

    [Fact]
    public void ANullRule_IsRejected_AndAColumnStartsWithNone()
    {
        var column = new KumikoColumn();

        Assert.Empty(column.FormatRules);
        Assert.Throws<ArgumentNullException>(() => column.FormatRules.Add(null!));
    }

    [Fact]
    public void RuleStyle_IsNeverNull()
    {
        var rule = new KumikoValueRule { Style = null! };

        Assert.NotNull(rule.Style);
    }

    [Fact]
    public void ARuleStyle_IsNeverWrittenInto()
    {
        var ruleStyle = new KumikoCellStyle { TextColor = Red };
        var columnStyle = new KumikoCellStyle { BackgroundColor = Blue };
        var h = Grid(g =>
        {
            var salary = g.Column("Salary");
            salary.CellStyle = columnStyle;
            salary.FormatRules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.Equal, Value = 1000, Style = ruleStyle });
        });

        h.Render();

        Assert.Null(ruleStyle.BackgroundColor);
        Assert.Null(columnStyle.TextColor);
        Assert.Equal(Blue, columnStyle.BackgroundColor);
    }

    [Fact]
    public void RulesFromXamlStyleText_ConvertedOncePerType()
    {
        // The same rule object serves two columns of different types
        var rule = new KumikoValueRule { Operator = KumikoRuleOperator.Greater, Value = "5" };

        Assert.True(rule.Matches(6, "6", Comparer));
        Assert.True(rule.Matches(6.5m, "6.5", Comparer));
        Assert.False(rule.Matches(4L, "4", Comparer));
    }

    [Fact]
    public void FrozenColumnsAndRows_GetRules_TooAndNothingBleeds()
    {
        var h = Grid(g =>
        {
            g.Column("Salary").FreezeMode = ColumnFreezeMode.Right;
            g.Source.FrozenRowCount = 1;
            g.Column("Salary").FormatRules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.Equal, Value = 1000, Style = new KumikoCellStyle { TextColor = Red } });
        });

        var ctx = h.Render();

        Assert.Equal(Red, Assert.Single(TextOf(ctx, "1000")).Color);
    }

    // ── Measuring ──

    private static float RowHeightWith(KumikoCellStyle? ruleStyle)
    {
        var h = Grid(g =>
        {
            g.Style.RowHeightMode = KumikoRowHeightMode.Auto;
            var city = g.Column("City");
            city.TextWrap = KumikoTextWrap.Word;
            city.Width = 100;
            foreach (var p in g.People) p.City = "a city with quite a long name";
            g.Source.SetItems(g.People);
            if (ruleStyle != null)
                city.FormatRules.Add(new KumikoValueRule { Operator = KumikoRuleOperator.IsNotBlank, Style = ruleStyle });
        });
        h.Render();
        return h.Source.RowLayout.GetRowHeight(0, h.Style);
    }

    // The recording context measures every font alike, so the font path (the same style object) is covered through padding.
    [Fact]
    public void AutoRowHeight_MeasuresThePaddingARuleSets()
    {
        float plain = RowHeightWith(null);

        float widePadding = RowHeightWith(new KumikoCellStyle { Padding = 30f });
        float colorOnly = RowHeightWith(new KumikoCellStyle { TextColor = Red });

        Assert.True(widePadding > plain, $"{widePadding} > {plain}");
        Assert.Equal(plain, colorOnly);
    }

    [Fact]
    public void TheTooltipsTruncationTest_UsesTheRulesFontAndPadding()
    {
        // Text that fits the cell in the grid's font but not with a rule's wide padding
        var h = Grid(g => g.Column("City").Width = 150);
        var input = new KumikoUI.Core.Input.KumikoInputController { CellTooltipMode = KumikoUI.Core.Input.KumikoTooltipMode.WhenTruncated };
        h.Renderer.InputController = input;
        h.Source.Columns.Single(c => c.PropertyName == "City").FormatRules.Add(
            new KumikoValueRule { Operator = KumikoRuleOperator.IsNotBlank, Style = new KumikoCellStyle { Padding = 60f } });
        h.Render();

        input.HandlePointer(new KumikoUI.Core.Input.KumikoPointerEventArgs
        {
            X = 250 + 75, Y = h.RowTop(0) + 18, Action = KumikoUI.Core.Input.InputAction.Hover,
            Button = KumikoUI.Core.Input.PointerButton.None,
        }, h.Scroll, h.Selection, h.Style, h.Source);
        input.TooltipTimerElapsed();
        h.Render();

        Assert.True(input.Tooltip.IsVisible, "\"Oslo\" is cut off by a 60 px padding on a 150 px column");
    }
}
