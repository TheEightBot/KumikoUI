using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests;

/// <summary>Shipped translations (#368): completeness, placeholder parity, culture lookup and the culture switch.</summary>
public partial class LocalizationTests
{
    public static TheoryData<string> ShippedCultures()
    {
        var data = new TheoryData<string>();
        foreach (var name in KumikoStrings.AvailableCultures) data.Add(name);
        return data;
    }

    /// <summary>
    /// Strings that may read the same as the English table in every language: loan words, abbreviations and
    /// punctuation. Anything else equal to English is a missing translation.
    /// </summary>
    private static readonly HashSet<string> MayMatchEnglish = new()
    {
        nameof(KumikoStrings.FilterOk),
        nameof(KumikoStrings.SearchCountPending),
        nameof(KumikoStrings.SummaryMin),
        nameof(KumikoStrings.SummaryMax),
        nameof(KumikoStrings.ComboBoxColumnText), // "{0}: {1}" is punctuation only (#377)
        nameof(KumikoStrings.PagerRowsUnknownTotal), // "{0}-{1}" (#345)
        nameof(KumikoStrings.AccessibleProgress), // "{0}%" is punctuation only (#456)
    };

    /// <summary>Strings that are the same word as English in one language (culture:property).</summary>
    private static readonly HashSet<string> MayMatchEnglishIn = new()
    {
        "fr:" + nameof(KumikoStrings.FilterConditionsTab),
        "fr:" + nameof(KumikoStrings.ExportPageFooterWithoutCount), // "Page {page}" (#340)
        "fr:" + nameof(KumikoStrings.PagerLabel), // "Pagination" (#345)
        "fr:" + nameof(KumikoStrings.PagerPage),  // "Page {0}" (#345)
    };

    private static readonly Regex Placeholder = new(@"\{(\d+)[^}]*\}", RegexOptions.Compiled);

    private static string[] Placeholders(string text) =>
        Placeholder.Matches(text).Select(m => m.Groups[1].Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();

    /// <summary>Named tokens such as the export footer's <c>{page}</c> (#340), replaced by the exporter, not <c>string.Format</c>.</summary>
    private static readonly Regex NamedToken = new(@"\{([A-Za-z]\w*)\}", RegexOptions.Compiled);

    private static string[] NamedTokens(string text) =>
        NamedToken.Matches(text).Select(m => m.Groups[1].Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();

    private static KumikoStrings Table(string name) => KumikoStrings.ForCulture(CultureInfo.GetCultureInfo(name));

    // ── Lookup ────────────────────────────────────────────────────

    [Fact]
    public void AvailableCultures_ListsTheEightShippedLanguages()
    {
        Assert.Equal(new[] { "de", "es", "fr", "it", "ja", "ko", "pt-BR", "zh-Hans" },
            KumikoStrings.AvailableCultures.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(ShippedCultures))]
    public void ForCulture_ReturnsADistinctTable_ForEveryShippedLanguage(string name)
    {
        var table = Table(name);

        Assert.NotSame(KumikoStrings.Default, table);
        Assert.Same(table, Table(name)); // shared, not rebuilt per call
        foreach (var other in KumikoStrings.AvailableCultures.Where(o => o != name))
            Assert.NotSame(Table(other), table);
    }

    [Theory]
    [InlineData("de-AT", "de")]
    [InlineData("de-DE", "de")]
    [InlineData("fr-CA", "fr")]
    [InlineData("es-MX", "es")]
    [InlineData("it-CH", "it")]
    [InlineData("ja-JP", "ja")]
    [InlineData("ko-KR", "ko")]
    [InlineData("pt", "pt-BR")]
    [InlineData("pt-PT", "pt-BR")]
    [InlineData("zh", "zh-Hans")]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("zh-SG", "zh-Hans")]
    public void ForCulture_FallsBackThroughTheParentCultures(string culture, string expected)
    {
        Assert.Same(Table(expected), KumikoStrings.ForCulture(CultureInfo.GetCultureInfo(culture)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("en-US")]
    [InlineData("en-GB")]
    [InlineData("sv-SE")]
    [InlineData("zh-TW")]
    [InlineData("zh-HK")]
    [InlineData("zh-Hant")]
    public void ForCulture_FallsBackToEnglish_WhenNoParentHasATable(string culture)
    {
        Assert.Same(KumikoStrings.Default, KumikoStrings.ForCulture(CultureInfo.GetCultureInfo(culture)));
    }

    [Fact]
    public void ForCulture_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => KumikoStrings.ForCulture(null!));
    }

    // ── Completeness and placeholders ─────────────────────────────

    [Theory]
    [MemberData(nameof(ShippedCultures))]
    public void EveryShippedTable_TranslatesEveryString(string name)
    {
        var table = Table(name);
        var untranslated = new List<string>();
        foreach (var p in StringProperties)
        {
            var english = (string)p.GetValue(KumikoStrings.Default)!;
            var text = (string?)p.GetValue(table);
            Assert.False(string.IsNullOrWhiteSpace(text), $"{name}: {p.Name} is empty");
            if (text == english && !MayMatchEnglish.Contains(p.Name) && !MayMatchEnglishIn.Contains(name + ":" + p.Name))
                untranslated.Add(p.Name);
        }

        Assert.True(untranslated.Count == 0, $"{name} has no translation for: {string.Join(", ", untranslated)}");
    }

    [Theory]
    [MemberData(nameof(ShippedCultures))]
    public void EveryShippedTable_KeepsTheEnglishPlaceholders(string name)
    {
        var table = Table(name);
        foreach (var p in StringProperties)
        {
            var english = (string)p.GetValue(KumikoStrings.Default)!;
            var text = (string)p.GetValue(table)!;
            Assert.True(Placeholders(english).SequenceEqual(Placeholders(text)),
                $"{name}: {p.Name} has placeholders [{string.Join(",", Placeholders(text))}], English has [{string.Join(",", Placeholders(english))}]");
        }
    }

    [Theory]
    [MemberData(nameof(ShippedCultures))]
    public void EveryShippedTable_FormatsWithoutError(string name)
    {
        var table = Table(name);
        foreach (var p in StringProperties)
        {
            var text = (string)p.GetValue(table)!;
            var english = (string)p.GetValue(KumikoStrings.Default)!;
            if (NamedTokens(english).Length > 0)
            {
                // Not a composite format string: the tokens are replaced by name, so they must match English.
                Assert.True(NamedTokens(english).SequenceEqual(NamedTokens(text)), $"{name}: {p.Name} has other named tokens than English");
                continue;
            }
            var args = new object[] { "A", "B", "C", "D", "E" };
            var formatted = string.Format(CultureInfo.InvariantCulture, text, args);
            Assert.False(string.IsNullOrEmpty(formatted), $"{name}: {p.Name}");
        }
    }

    [Fact]
    public void TheAllowList_OnlyNamesRealProperties()
    {
        var names = StringProperties.Select(p => p.Name).ToHashSet();
        Assert.All(MayMatchEnglish, n => Assert.Contains(n, names));
    }

    // ── The culture switch ────────────────────────────────────────

    private static KumikoSource NewSwitchSource(out Func<int> rebuilds)
    {
        var source = new KumikoSource();
        source.SetColumns(new[] { new KumikoColumn { Header = "Title", PropertyName = "Title" } });
        source.SetItems(new[] { new Event { Title = "A" }, new Event { Title = "B" } });
        _ = source.RowCount;
        int count = 0;
        source.ViewChanged += (_, e) => { if (e.Kind == KumikoViewChangeKind.Rebuild) count++; };
        rebuilds = () => count;
        return source;
    }

    [Fact]
    public void UseCultureStrings_IsOffByDefault_SoCultureLeavesTheTextAlone()
    {
        var source = NewSwitchSource(out _);

        source.Culture = CultureInfo.GetCultureInfo("de-DE");

        Assert.False(source.UseCultureStrings);
        Assert.Same(KumikoStrings.Default, source.Strings);
    }

    [Fact]
    public void UseCultureStrings_FollowsTheCulture()
    {
        var source = NewSwitchSource(out _);
        source.Culture = CultureInfo.GetCultureInfo("fr-FR");

        source.UseCultureStrings = true;
        Assert.Same(Table("fr"), source.Strings);

        source.Culture = CultureInfo.GetCultureInfo("ja-JP");
        Assert.Same(Table("ja"), source.Strings);

        source.Culture = CultureInfo.GetCultureInfo("sv-SE");
        Assert.Same(KumikoStrings.Default, source.Strings);
    }

    [Fact]
    public void UseCultureStrings_UsesTheUICulture_WhileCultureIsNull()
    {
        var saved = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");
            var source = NewSwitchSource(out _);

            source.UseCultureStrings = true;

            Assert.Same(Table("es"), source.Strings);

            source.Culture = null;
            Assert.Same(Table("es"), source.Strings);
        }
        finally
        {
            CultureInfo.CurrentUICulture = saved;
        }
    }

    [Fact]
    public void AssigningStrings_TurnsTheSwitchOff()
    {
        var source = NewSwitchSource(out _);
        source.UseCultureStrings = true;
        source.Culture = CultureInfo.GetCultureInfo("de-DE");
        var mine = KumikoStrings.Default with { FilterOk = "Go" };

        source.Strings = mine;
        source.Culture = CultureInfo.GetCultureInfo("fr-FR");

        Assert.False(source.UseCultureStrings);
        Assert.Same(mine, source.Strings);
    }

    [Fact]
    public void TurningTheSwitchOff_KeepsTheCurrentTable()
    {
        var source = NewSwitchSource(out _);
        source.Culture = CultureInfo.GetCultureInfo("de-DE");
        source.UseCultureStrings = true;

        source.UseCultureStrings = false;
        source.Culture = CultureInfo.GetCultureInfo("fr-FR");

        Assert.Same(Table("de"), source.Strings);
    }

    [Fact]
    public void TheSwitch_RebuildsTheViewOncePerChange()
    {
        var source = NewSwitchSource(out var rebuilds);

        source.UseCultureStrings = true;
        Assert.Equal(1, rebuilds());

        source.Culture = CultureInfo.GetCultureInfo("de-DE");
        Assert.Equal(2, rebuilds());

        source.UseCultureStrings = true; // already on: nothing to do
        Assert.Equal(2, rebuilds());

        source.Strings = Table("it");
        Assert.Equal(3, rebuilds());
    }

    [Fact]
    public void WithTheSwitchOn_TheGroupHeaderFollowsTheCulture()
    {
        var source = NewSwitchSource(out _);
        source.AddGroupDescription(new GroupDescription("Title"));
        source.SetItems(new[] { new Event { Title = null }, new Event { Title = "x" } });
        source.UseCultureStrings = true;

        source.Culture = CultureInfo.GetCultureInfo("de-DE");

        Assert.Contains(Headers(source), t => t == "(Leer)");
    }
}
