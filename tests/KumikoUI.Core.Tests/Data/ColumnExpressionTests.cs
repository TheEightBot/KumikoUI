using KumikoUI.Core.Data;
using KumikoUI.Core.Data.Expressions;

namespace KumikoUI.Core.Tests.Data;

/// <summary>
/// The column expression engine (#378): tokenizing, precedence, literals, null handling, numeric promotion, strings,
/// comparisons, logic, dates, parse errors with positions, and evaluation errors reported rather than thrown.
/// </summary>
public class ColumnExpressionTests
{
    public sealed class Address
    {
        public string? City { get; set; }
    }

    public sealed class Line
    {
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public double Weight { get; set; }
        public int? Discount { get; set; }
        public string? First { get; set; }
        public string? Last { get; set; }
        public bool Active { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public TimeSpan Duration { get; set; }
        public Address? Address { get; set; }
        public string? Not { get; set; }
        public long Big { get; set; }
    }

    private static readonly Line Sample = new()
    {
        Quantity = 3,
        UnitPrice = 2.50m,
        Weight = 1.5,
        First = "Ada",
        Last = "Lovelace",
        Active = true,
        Start = new DateTime(2026, 1, 1),
        End = new DateTime(2026, 1, 11),
        Duration = TimeSpan.FromHours(2),
        Address = new Address { City = "London" },
        Not = "keyword",
        Big = long.MaxValue,
    };

    private static object? Eval(string text, object? item = null)
    {
        var value = ColumnExpression.Parse(text).Evaluate(item ?? Sample, out var error);
        Assert.Null(error);
        return value;
    }

    private static string EvalError(string text, object? item = null)
    {
        var value = ColumnExpression.Parse(text).Evaluate(item ?? Sample, out var error);
        Assert.Null(value);
        Assert.NotNull(error);
        return error!;
    }

    // ── Literals ──────────────────────────────────────────────────

    [Fact]
    public void IntegerLiterals_AreTheSmallestTypeThatHoldsThem()
    {
        Assert.Equal(42, Eval("42"));
        Assert.Equal(3_000_000_000L, Eval("3000000000"));
        Assert.Equal(decimal.Parse("99999999999999999999", System.Globalization.CultureInfo.InvariantCulture), Eval("99999999999999999999"));
    }

    [Fact]
    public void FractionLiterals_AreDecimal_ExponentLiterals_AreDouble()
    {
        Assert.Equal(2.5m, Eval("2.5"));
        Assert.Equal(1500d, Eval("1.5e3"));
        Assert.Equal(0.015d, Eval("1.5E-2"));
    }

    [Theory]
    [InlineData("'single'", "single")]
    [InlineData("\"double\"", "double")]
    [InlineData(@"'it\'s'", "it's")]
    [InlineData(@"'a\\b'", @"a\b")]
    [InlineData(@"'tab\there'", "tab\there")]
    [InlineData(@"""say \""hi\""""", "say \"hi\"")]
    public void StringLiterals_SupportBothQuotesAndEscapes(string text, string expected) =>
        Assert.Equal(expected, Eval(text));

    [Fact]
    public void Keywords_IgnoreCase()
    {
        Assert.Equal(true, Eval("TRUE"));
        Assert.Equal(false, Eval("False"));
        Assert.Null(Eval("NULL"));
        Assert.Equal(true, Eval("true AND NOT false"));
    }

    // ── Precedence and associativity ──────────────────────────────

    [Theory]
    [InlineData("1 + 2 * 3", 7)]
    [InlineData("(1 + 2) * 3", 9)]
    [InlineData("10 - 4 - 3", 3)]       // left-associative
    [InlineData("100 / 10 / 5", 2)]
    [InlineData("2 * 3 % 4", 2)]        // * and % share a level, left to right
    [InlineData("-2 * 3", -6)]
    [InlineData("-(2 + 3)", -5)]
    [InlineData("1 - -1", 2)]
    [InlineData("+4", 4)]
    public void Arithmetic_FollowsTheUsualPrecedence(string text, int expected) =>
        Assert.Equal((decimal)expected, Convert.ToDecimal(Eval(text)));

    [Fact]
    public void ComparisonsBindTighterThanLogic_AndLogicTighterThanTheConditional()
    {
        Assert.Equal(true, Eval("1 + 1 == 2 && 3 > 2"));
        Assert.Equal(true, Eval("false || 1 < 2 && true"));    // && before ||
        Assert.Equal(false, Eval("(false || true) && false"));
        Assert.Equal("yes", Eval("1 < 2 ? 'yes' : 'no'"));
        Assert.Equal("b", Eval("false ? 'a' : true ? 'b' : 'c'")); // right-associative
        Assert.Equal(true, Eval("not (1 > 2)"));
        Assert.Contains("Boolean", EvalError("not 1 > 2")); // unary binds tightest: not(1) is not a Boolean
    }

    [Fact]
    public void Coalesce_SitsBetweenOrAndTheConditional()
    {
        Assert.Equal(5m, Convert.ToDecimal(Eval("Discount ?? 5")));
        Assert.Equal("x", Eval("null ?? null ?? 'x'"));
        Assert.Equal("set", Eval("Discount ?? 0 == 0 ? 'set' : 'unset'"));
    }

    // ── Property paths ────────────────────────────────────────────

    [Fact]
    public void Paths_ReadNestedProperties_AndNullIntermediatesReadAsNull()
    {
        Assert.Equal("London", Eval("Address.City"));
        Assert.Null(Eval("Address.City", new Line()));
        Assert.Equal("London", Eval("[Address.City]"));
        Assert.Equal("keyword", Eval("[Not]"));
    }

    [Fact]
    public void Paths_AreCollectedOnce_InOrderOfFirstUse()
    {
        var expression = ColumnExpression.Parse("Quantity * UnitPrice + Quantity + Address.City");
        Assert.Equal(new[] { "Quantity", "UnitPrice", "Address.City" }, expression.Paths);
    }

    [Fact]
    public void AnUnknownProperty_IsAnEvaluationError_NotAnException()
    {
        string error = EvalError("Quantity * Missing");
        Assert.Contains("Missing", error);
        Assert.Contains(nameof(Line), error);
    }

    [Fact]
    public void OneExpression_EvaluatesAcrossItemTypes()
    {
        var expression = ColumnExpression.Parse("City");
        Assert.Equal("Paris", expression.Evaluate(new Address { City = "Paris" }, out var e1));
        Assert.Null(e1);
        Assert.Null(expression.Evaluate(new Line(), out var e2));
        Assert.NotNull(e2);
    }

    // ── Numbers ───────────────────────────────────────────────────

    [Fact]
    public void IntegralAndDecimalOperands_AreExactInDecimal()
    {
        Assert.Equal(7.50m, Eval("Quantity * UnitPrice"));
        Assert.IsType<decimal>(Eval("Quantity + 1"));
        Assert.Equal(0.3m, Eval("0.1 + 0.2")); // exact, unlike double
    }

    [Fact]
    public void AFloatingPointOperand_MakesTheResultDouble()
    {
        Assert.Equal(4.5d, Eval("Quantity * Weight"));
        Assert.IsType<double>(Eval("Weight + 1"));
    }

    [Fact]
    public void DecimalOverflow_FallsBackToDouble()
    {
        var value = Eval("Big * Big * Big * Big");
        Assert.IsType<double>(value);
        Assert.True((double)value! > 1e70);
    }

    [Fact]
    public void DivisionByZero_IsReported_ForExactNumbers_AndInfinity_ForDouble()
    {
        Assert.Equal("Division by zero", EvalError("Quantity / 0"));
        Assert.Equal("Division by zero", EvalError("Quantity % 0"));
        Assert.Equal(double.PositiveInfinity, Eval("Weight / 0"));
    }

    [Fact]
    public void ArithmeticWithNull_IsNull()
    {
        Assert.Null(Eval("Discount * 2"));
        Assert.Null(Eval("-Discount"));
        Assert.Null(Eval("null + 1"));
    }

    // ── Strings ───────────────────────────────────────────────────

    [Fact]
    public void Plus_WithAString_Concatenates_NullAsEmpty_NumbersInvariant()
    {
        Assert.Equal("Ada Lovelace", Eval("First + ' ' + Last"));
        Assert.Equal("Qty 3 @ 2.50", Eval("'Qty ' + Quantity + ' @ ' + UnitPrice"));
        Assert.Equal("x", Eval("'x' + null"));
        Assert.Equal("1.5", Eval("'' + Weight"));
    }

    [Fact]
    public void StringsCompareOrdinally()
    {
        Assert.Equal(true, Eval("First == 'Ada'"));
        Assert.Equal(false, Eval("First == 'ada'"));
        Assert.Equal(true, Eval("'a' < 'b'"));
        Assert.Equal(true, Eval("First != Last"));
        Assert.Equal(true, Eval("First <> Last"));
    }

    [Fact]
    public void ArithmeticOnText_IsAnError() =>
        Assert.Contains("'*'", EvalError("First * 2"));

    // ── Comparisons and logic ─────────────────────────────────────

    [Fact]
    public void NumbersCompareByValue_AcrossTypes()
    {
        Assert.Equal(true, Eval("Quantity == 3.0"));
        Assert.Equal(true, Eval("Quantity = 3"));
        Assert.Equal(true, Eval("Weight < UnitPrice"));
        Assert.Equal(true, Eval("UnitPrice >= 2.5"));
        Assert.Equal(true, Eval("Quantity <= 3"));
    }

    [Fact]
    public void NullEqualsOnlyNull_AndOrderingWithNullIsFalse()
    {
        Assert.Equal(true, Eval("Discount == null"));
        Assert.Equal(false, Eval("Quantity == null"));
        Assert.Equal(true, Eval("Quantity != null"));
        Assert.Equal(false, Eval("Discount < 5"));
        Assert.Equal(false, Eval("Discount >= 5"));
    }

    [Fact]
    public void IncomparableValues_AreAnError() =>
        Assert.Contains("compare", EvalError("First < 3"));

    [Fact]
    public void Logic_ShortCircuits_AndTreatsNullAsFalse()
    {
        Assert.Equal(false, Eval("false && Missing > 1")); // the right side is never read
        Assert.Equal(true, Eval("true || Missing > 1"));
        Assert.Equal(false, Eval("null && true"));
        Assert.Equal(true, Eval("!null"));
        Assert.Equal("no", Eval("null ? 'yes' : 'no'"));
        Assert.Equal(true, Eval("Active and Quantity > 1"));
    }

    [Fact]
    public void LogicOnNonBooleans_IsAnError()
    {
        Assert.Contains("Boolean", EvalError("Quantity && true"));
        Assert.Contains("Boolean", EvalError("!Quantity"));
        Assert.Contains("Boolean", EvalError("First ? 1 : 2"));
    }

    // ── Dates ─────────────────────────────────────────────────────

    [Fact]
    public void Dates_SubtractToTimeSpans_AndTakeTimeSpansAdded()
    {
        Assert.Equal(TimeSpan.FromDays(10), Eval("End - Start"));
        Assert.Equal(new DateTime(2026, 1, 1, 2, 0, 0), Eval("Start + Duration"));
        Assert.Equal(new DateTime(2025, 12, 31, 22, 0, 0), Eval("Start - Duration"));
        Assert.Equal(TimeSpan.FromHours(4), Eval("Duration + Duration"));
        Assert.Equal(TimeSpan.FromHours(-2), Eval("-Duration"));
        Assert.Equal(true, Eval("End > Start"));
    }

    // ── Parse errors ──────────────────────────────────────────────

    [Theory]
    [InlineData("", 0)]
    [InlineData("   ", 3)]
    [InlineData("1 +", 3)]
    [InlineData("(1 + 2", 6)]
    [InlineData("1 2", 2)]
    [InlineData("Quantity #", 9)]
    [InlineData("'open", 0)]
    [InlineData("[Address", 0)]
    [InlineData("[]", 0)]
    [InlineData("a ? b", 5)]
    [InlineData("Address.", 8)]
    [InlineData("Sum(Quantity)", 3)]
    [InlineData("12abc", 0)]
    [InlineData(@"'bad \q'", 5)]
    [InlineData(")", 0)]
    public void ParseErrors_ThrowWithThePosition(string text, int position)
    {
        var ex = Assert.Throws<KumikoExpressionException>(() => ColumnExpression.Parse(text));
        Assert.Equal(position, ex.Position);
        Assert.Equal(text, ex.Expression);
        Assert.Contains(ex.Reason, ex.Message);
        Assert.Contains($"position {position}", ex.Message);
    }

    [Fact]
    public void DeepNesting_IsRefused_NotAStackOverflow()
    {
        string nested = new string('(', 1000) + "1" + new string(')', 1000);
        Assert.Throws<KumikoExpressionException>(() => ColumnExpression.Parse(nested));
        string chain = string.Join(" + ", Enumerable.Repeat("1", 1000));
        Assert.Throws<KumikoExpressionException>(() => ColumnExpression.Parse(chain));
        Assert.Throws<KumikoExpressionException>(() => ColumnExpression.Parse(new string('-', 1000) + "1"));
        Assert.Equal(100m, Convert.ToDecimal(Eval(string.Join(" + ", Enumerable.Repeat("1", 100)))));
    }

    // ── Thread safety ─────────────────────────────────────────────

    [Fact]
    public void OneParsedExpression_EvaluatesFromManyThreadsAtOnce()
    {
        var expression = ColumnExpression.Parse("Quantity * UnitPrice + (Address.City == null ? 0 : 1)");
        var lines = Enumerable.Range(0, 2000).Select(i => new Line { Quantity = i, UnitPrice = 2m, Address = i % 2 == 0 ? null : new Address { City = "x" } }).ToArray();
        var results = new object?[lines.Length];
        Parallel.For(0, lines.Length, i => results[i] = expression.Evaluate(lines[i], out _));
        for (int i = 0; i < lines.Length; i++)
            Assert.Equal(i * 2m + (i % 2), results[i]);
    }
}
