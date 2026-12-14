using System.Globalization;

namespace KumikoUI.Core.Data;

/// <summary>Reads a number back from the text a column's format writes (#350): with a currency or percent sign, or a unit.</summary>
internal static class FormattedNumber
{
    /// <summary>
    /// Reads <paramref name="text"/> as <paramref name="format"/> writes it in <paramref name="culture"/>: the fixed text of a
    /// composite format (<c>"{0:N1} kg"</c>) is left out, the culture's currency sign is accepted by a currency format, and a
    /// percentage is divided by 100 by a percent format. Other signs are refused.
    /// </summary>
    public static bool TryRead(string text, string? format, CultureInfo culture, out decimal number)
    {
        number = 0;
        if (string.IsNullOrEmpty(format)) return false;

        text = text.Trim();
        string spec = format;
        if (format.IndexOf('{') is >= 0 and var open && format.IndexOf('}', open) is > 0 and var close)
        {
            string before = format[..open].Trim(), after = format[(close + 1)..].Trim();
            if (before.Length + after.Length > text.Length || !text.StartsWith(before, StringComparison.Ordinal) ||
                !text.EndsWith(after, StringComparison.Ordinal)) return false;
            text = text[before.Length..(text.Length - after.Length)];
            string field = format[(open + 1)..close];
            spec = field.IndexOf(':') is >= 0 and var colon ? field[(colon + 1)..] : string.Empty;
        }

        var info = culture.NumberFormat;
        var styles = NumberStyles.Number | NumberStyles.AllowParentheses;
        bool percent = IsStandard(spec, 'P') || spec.Contains('%');
        if (percent)
        {
            int sign = text.IndexOf(info.PercentSymbol, StringComparison.Ordinal);
            if (sign < 0) return false;
            text = text.Remove(sign, info.PercentSymbol.Length);
        }
        else if (IsStandard(spec, 'C') || spec.Contains(info.CurrencySymbol, StringComparison.Ordinal))
        {
            styles = NumberStyles.Currency;
        }

        // The patterns put spaces, also no-break ones, between the number and its signs
        text = string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
        if (!decimal.TryParse(text, styles, culture, out number)) return false;
        if (percent) number /= 100;
        return true;
    }

    /// <summary>Whether <paramref name="spec"/> is the standard format <paramref name="letter"/>, with or without a precision.</summary>
    private static bool IsStandard(string spec, char letter) =>
        spec.Length > 0 && char.ToUpperInvariant(spec[0]) == letter && spec.AsSpan(1).IndexOfAnyExceptInRange('0', '9') < 0;
}
