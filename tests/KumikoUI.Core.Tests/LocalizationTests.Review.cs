using System.Globalization;
using System.Text.RegularExpressions;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests;

/// <summary>Mechanical checks from the review of the shipped translations: counts, spacing, punctuation and stale allow-list entries.</summary>
public partial class LocalizationTests
{
    /// <summary>The counts every count-carrying string is formatted with: zero, one, two, a few and a number that is one in some plural rules (21).</summary>
    private static readonly int[] ReviewCounts = { 0, 1, 2, 5, 21 };

    /// <summary>
    /// Strings whose count can be 0 or 1 at run time, with the index of the count placeholder. They carry no
    /// plural API, so a language whose plural forms depend on the number must put the count after a label
    /// ("Rows: {0}") instead of in front of a noun ("{0} rows").
    /// </summary>
    private static readonly (string Property, int[] CountIndexes)[] CountsThatMayBeZeroOrOne =
    {
        (nameof(KumikoStrings.AccessibleGroupHeader), new[] { 2 }),
        (nameof(KumikoStrings.AccessibleGridHint), new[] { 0, 1 }),
        (nameof(KumikoStrings.AccessibleGridHintWithCell), new[] { 0, 1 }),
        (nameof(KumikoStrings.AllRowsSelected), new[] { 0 }),
        (nameof(KumikoStrings.AnnounceLoadMoreCompleted), new[] { 0 }),
        (nameof(KumikoStrings.AnnounceRemoteLoaded), new[] { 0 }),
        (nameof(KumikoStrings.AnnounceFilterApplied), new[] { 2 }),
        (nameof(KumikoStrings.AnnounceFilterRemoved), new[] { 1 }),
        (nameof(KumikoStrings.AnnounceMenuOpened), new[] { 1 }),
        (nameof(KumikoStrings.SearchMatchTotal), new[] { 0 }),
        (nameof(KumikoStrings.SparklineDescription), new[] { 0 }),
    };

    /// <summary>Languages whose noun forms change with the number (one or other, and zero in French and Portuguese).</summary>
    private static readonly string[] PluralSensitiveLanguages = { "de", "es", "fr", "it", "pt-BR" };

    /// <summary>Count strings that are only ever shown for zero or more than one; French and Portuguese still treat zero as singular.</summary>
    private static readonly string[] SingularAtZero = { "fr", "pt-BR" };

    public static TheoryData<string> PluralSensitiveCultures()
    {
        var data = new TheoryData<string>();
        foreach (var name in PluralSensitiveLanguages) data.Add(name);
        return data;
    }

    private static readonly Regex CountBeforeWord = new(@"\{\d+\}\s+\p{L}", RegexOptions.Compiled);

    [Theory]
    [MemberData(nameof(PluralSensitiveCultures))]
    public void CountStrings_InPluralSensitiveLanguages_PutTheCountAfterALabel(string name)
    {
        var table = Table(name);
        foreach (var (property, indexes) in CountsThatMayBeZeroOrOne)
        {
            var text = (string)typeof(KumikoStrings).GetProperty(property)!.GetValue(table)!;
            foreach (var index in indexes)
            {
                var placeholder = "{" + index + "}";
                int at = text.IndexOf(placeholder, StringComparison.Ordinal);
                Assert.True(at >= 0, $"{name}: {property} lacks {placeholder}");
                var after = text[(at + placeholder.Length)..];
                Assert.False(Regex.IsMatch(after, @"^\s+\p{L}"),
                    $"{name}: {property} puts a noun after the count {placeholder} (\"{text}\"), which reads wrongly for 1; write \"label: {{n}}\"");
            }
        }
    }

    [Theory]
    [MemberData(nameof(PluralSensitiveCultures))]
    public void ZeroValuesAndZeroCells_AreNotPluralNouns_WhereZeroIsSingular(string name)
    {
        var table = Table(name);
        foreach (var text in new[] { table.FilterRowValueCount, table.AnnounceCellsPasted })
        {
            if (!SingularAtZero.Contains(name)) continue;
            Assert.False(CountBeforeWord.IsMatch(text), $"{name}: \"{text}\" counts a noun, but zero is singular here");
        }
    }

    [Theory]
    [MemberData(nameof(ShippedCultures))]
    public void CountStrings_FormatForZeroOneTwoFiveAndTwentyOne(string name)
    {
        var table = Table(name);
        var culture = CultureInfo.InvariantCulture;
        foreach (var (property, indexes) in CountsThatMayBeZeroOrOne)
        {
            var text = (string)typeof(KumikoStrings).GetProperty(property)!.GetValue(table)!;
            foreach (int count in ReviewCounts)
            {
                var args = new object[] { "A", "B", "C", "D", "E" };
                foreach (var index in indexes) args[index] = count.ToString(culture);
                var formatted = string.Format(culture, text, args);

                foreach (var index in indexes)
                    Assert.True(formatted.Contains(count.ToString(culture), StringComparison.Ordinal),
                        $"{name}: {property} for {count} reads \"{formatted}\"");
                Assert.DoesNotContain("{", formatted);
            }
        }
    }

    [Fact]
    public void CountStrings_ReadNaturally_InGerman()
    {
        var de = Table("de");
        Assert.Equal("Zeilen: 1, Spalten: 21", string.Format(CultureInfo.InvariantCulture, de.AccessibleGridHint, 1, 21));
        Assert.Equal("Treffer: 0", string.Format(CultureInfo.InvariantCulture, de.SearchMatchTotal, 0));
        Assert.Equal("Alle Zeilen ausgewählt: 1", string.Format(CultureInfo.InvariantCulture, de.AllRowsSelected, 1));
    }

    [Fact]
    public void CountStrings_ReadNaturally_InFrenchAndPortugueseForZeroAndOne()
    {
        var fr = Table("fr");
        var pt = Table("pt-BR");
        Assert.Equal("Valeurs\u00A0: 0", string.Format(CultureInfo.InvariantCulture, fr.FilterRowValueCount, 0));
        Assert.Equal("Lignes\u00A0: 1.", string.Format(CultureInfo.InvariantCulture, fr.AnnounceRemoteLoaded, 1));
        Assert.Equal("Valores: 0", string.Format(CultureInfo.InvariantCulture, pt.FilterRowValueCount, 0));
        Assert.Equal("Células coladas: 0", string.Format(CultureInfo.InvariantCulture, pt.AnnounceCellsPasted, 0));
    }

    // ── Spacing and punctuation ───────────────────────────────────

    /// <summary>The summary labels of Chinese end in a full-width colon and no space; every other table keeps the English trailing space.</summary>
    private static bool MayDropTrailingSpace(string culture, string property) =>
        culture == "zh-Hans" && property.StartsWith("Summary", StringComparison.Ordinal);

    [Theory]
    [MemberData(nameof(ShippedCultures))]
    public void EveryShippedTable_KeepsTheEnglishLeadingAndTrailingSpace(string name)
    {
        var table = Table(name);
        foreach (var p in StringProperties)
        {
            var english = (string)p.GetValue(KumikoStrings.Default)!;
            var text = (string)p.GetValue(table)!;
            Assert.True(english.Length == 0 || !char.IsWhiteSpace(english[0]) || (text.Length > 0 && char.IsWhiteSpace(text[0])),
                $"{name}: {p.Name} lost its leading space");
            if (MayDropTrailingSpace(name, p.Name)) continue;
            Assert.Equal(english.EndsWith(' '), text.EndsWith(' '));
            Assert.False(text.Length > 0 && char.IsWhiteSpace(text[0]) && !char.IsWhiteSpace(english[0]), $"{name}: {p.Name} gained a leading space");
            Assert.False(text.Contains("  ", StringComparison.Ordinal), $"{name}: {p.Name} has a double space");
        }
    }

    [Theory]
    [MemberData(nameof(ShippedCultures))]
    public void EveryShippedTable_UsesOneEllipsisAndOneApostropheStyle(string name)
    {
        var table = Table(name);
        foreach (var p in StringProperties)
        {
            var text = (string)p.GetValue(table)!;
            Assert.False(text.Contains("...", StringComparison.Ordinal), $"{name}: {p.Name} uses three periods; the tables use the ellipsis character");
            Assert.False(text.Contains('’'), $"{name}: {p.Name} uses a curly apostrophe; the tables use the straight one");
        }
    }

    [Theory]
    [MemberData(nameof(ShippedCultures))]
    public void EveryShippedTable_DoesNotMixColonWidths(string name)
    {
        var table = Table(name);
        bool full = false, half = false;
        foreach (var p in StringProperties)
        {
            var text = (string)p.GetValue(table)!;
            full |= text.Contains('：');
            half |= Regex.IsMatch(text, @"[^\s:]:(\s|$)");
        }
        Assert.False(full && half, $"{name} uses both the full-width and the half-width colon");
    }

    [Theory]
    [MemberData(nameof(ShippedCultures))]
    public void SameEnglishText_GetsTheSameTranslation_InTheSameKind(string name)
    {
        // The same English text for the same kind of control must read the same: the two "Custom filter" texts,
        // the two retry buttons, the grid name and the print job name, and the text and number "Equals" operators.
        var t = Table(name);
        Assert.Equal(t.LoadMoreRetry, t.PagerRetry);
        Assert.Equal(t.FilterPanelCustomFilter, t.FilterRowCustomFilter);
        Assert.Equal(t.FilterTextEquals, t.FilterNumberEquals);
        Assert.Equal(t.FilterTextNotEquals, t.FilterNumberNotEquals);
        Assert.Equal(t.AccessibleGridName, t.PrintJobName);
    }

    [Theory]
    [MemberData(nameof(ShippedCultures))]
    public void TheAllowLists_OnlyNameStringsThatReallyMatchEnglish(string name)
    {
        var table = Table(name);
        foreach (var p in StringProperties)
        {
            var english = (string)p.GetValue(KumikoStrings.Default)!;
            var text = (string)p.GetValue(table)!;
            if (MayMatchEnglishIn.Contains(name + ":" + p.Name))
                Assert.True(text == english, $"{name}: {p.Name} is on the per-language allow list but differs from English now");
        }
    }

    [Fact]
    public void French_UsesANoBreakSpaceBeforeHighPunctuationAndInsideGuillemets()
    {
        var fr = Table("fr");
        foreach (var p in StringProperties)
        {
            var text = (string)p.GetValue(fr)!;
            Assert.False(Regex.IsMatch(text, @" [:;?!\u00BB]"), $"fr: {p.Name} has a plain space before : ; ? ! or a closing guillemet");
            Assert.False(text.Contains("\u00AB ", StringComparison.Ordinal), $"fr: {p.Name} has a plain space after an opening guillemet");
        }
        Assert.Equal("Somme\u00A0: ", fr.SummarySum);
    }
}
