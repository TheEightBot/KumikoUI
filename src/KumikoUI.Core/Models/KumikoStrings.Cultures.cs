using System.Collections.ObjectModel;
using System.Globalization;

namespace KumikoUI.Core.Models;

// Shipped translations (#368). Each language is plain C# in Translations/, so nothing here needs satellite
// assemblies or resource lookups, and it stays trim and Native AOT safe.
public sealed partial record KumikoStrings
{
    private static readonly ReadOnlyCollection<string> _availableCultures =
        new(new[] { "de", "es", "fr", "it", "ja", "ko", "pt-BR", "zh-Hans" });

    /// <summary>
    /// The cultures that have a shipped table, by name: <c>de</c>, <c>es</c>, <c>fr</c>, <c>it</c>, <c>ja</c>,
    /// <c>ko</c>, <c>pt-BR</c> and <c>zh-Hans</c>. <see cref="ForCulture"/> also serves a table to the cultures
    /// under these (for example <c>de-AT</c>), to <c>pt</c> (the Brazilian table) and to the Simplified Chinese
    /// cultures (<c>zh</c>, <c>zh-CN</c>, <c>zh-SG</c>).
    /// </summary>
    public static IReadOnlyCollection<string> AvailableCultures => _availableCultures;

    /// <summary>
    /// The shipped table for <paramref name="culture"/>, or for its nearest parent culture (<c>de-AT</c> uses
    /// <c>de</c>), or <see cref="Default"/> (English) when neither has one. Traditional Chinese (<c>zh-Hant</c>,
    /// <c>zh-TW</c>, <c>zh-HK</c>, <c>zh-MO</c>) has no table and gets English. The translations are machine
    /// drafts, so review them for your audience; a table is a record, so start from one with <c>with</c> to
    /// change a string.
    /// </summary>
    /// <param name="culture">The culture, usually <see cref="CultureInfo.CurrentUICulture"/>.</param>
    /// <returns>A shared, immutable table; never null.</returns>
    public static KumikoStrings ForCulture(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        // Walk the parent chain, then the name's own subtags: the second covers a culture whose Parent is
        // not populated (invariant globalization mode).
        for (var c = culture; c.Name.Length > 0; c = c.Parent)
        {
            if (IsTraditionalChinese(c.Name)) return Default;
            if (Lookup(c.Name) is { } found) return found;
            if (ReferenceEquals(c, c.Parent)) break;
        }

        var name = culture.Name;
        while (name.Length > 0)
        {
            if (IsTraditionalChinese(name)) return Default;
            if (Lookup(name) is { } found) return found;
            var dash = name.LastIndexOf('-');
            if (dash < 0) break;
            name = name[..dash];
        }
        return Default;
    }

    private static bool IsTraditionalChinese(string name) =>
        name.StartsWith("zh", StringComparison.OrdinalIgnoreCase) &&
        (name.Contains("Hant", StringComparison.OrdinalIgnoreCase) ||
         name.EndsWith("-TW", StringComparison.OrdinalIgnoreCase) ||
         name.EndsWith("-HK", StringComparison.OrdinalIgnoreCase) ||
         name.EndsWith("-MO", StringComparison.OrdinalIgnoreCase));

    private static KumikoStrings? Lookup(string name) => name.ToLowerInvariant() switch
    {
        "de" => KumikoStringsDe.Table,
        "es" => KumikoStringsEs.Table,
        "fr" => KumikoStringsFr.Table,
        "it" => KumikoStringsIt.Table,
        "ja" => KumikoStringsJa.Table,
        "ko" => KumikoStringsKo.Table,
        "pt" or "pt-br" => KumikoStringsPtBr.Table,
        "zh" or "zh-hans" or "zh-cn" or "zh-sg" => KumikoStringsZhHans.Table,
        _ => null,
    };
}
