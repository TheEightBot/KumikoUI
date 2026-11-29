using System.Globalization;

namespace KumikoUI.Core.Models;

/// <summary>
/// Saves a value (a filter value or a group key) as invariant text with a <see cref="KumikoFilterValueKind"/> and reads it
/// back, so a saved layout does not depend on the culture or on the exact .NET type of the value.
/// </summary>
internal static class KumikoLayoutValue
{
    /// <summary>The kind and invariant text of <paramref name="value"/> (a null value is <see cref="KumikoFilterValueKind.None"/>).</summary>
    public static (KumikoFilterValueKind Kind, string? Text) Encode(object? value)
    {
        var invariant = CultureInfo.InvariantCulture;
        switch (value)
        {
            case null:
                return (KumikoFilterValueKind.None, null);
            case bool b:
                return (KumikoFilterValueKind.Boolean, b ? "true" : "false");
            case DateTime dt:
                return (KumikoFilterValueKind.Date, dt.ToString("O", invariant));
            case DateTimeOffset dto:
                return (KumikoFilterValueKind.Date, dto.DateTime.ToString("O", invariant)); // filters compare the clock time
            case DateOnly d:
                return (KumikoFilterValueKind.Date, d.ToDateTime(TimeOnly.MinValue).ToString("O", invariant));
            case TimeOnly time:
                return (KumikoFilterValueKind.Time, time.ToString("O", invariant));
            case TimeSpan span:
                // A time of day reads back as a TimeOnly, a duration (a day or more, or negative) as a TimeSpan
                return (KumikoFilterValueKind.Time, span >= TimeSpan.Zero && span < TimeSpan.FromDays(1)
                    ? TimeOnly.FromTimeSpan(span).ToString("O", invariant)
                    : span.ToString("c", invariant));
            default:
                return KumikoComparer.TryGetNumber(value, out _)
                    ? (KumikoFilterValueKind.Number, ((IFormattable)value).ToString(null, invariant))
                    : (KumikoFilterValueKind.Text, Convert.ToString(value, invariant));
        }
    }

    /// <summary>The value <paramref name="text"/> stands for as <paramref name="kind"/>; null for no value.</summary>
    public static object? Decode(KumikoFilterValueKind kind, string? text)
    {
        if (text == null) return null;
        var invariant = CultureInfo.InvariantCulture;
        switch (kind)
        {
            case KumikoFilterValueKind.None:
                return null;
            case KumikoFilterValueKind.Boolean when bool.TryParse(text, out var b):
                return b;
            case KumikoFilterValueKind.Number
                when double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, invariant, out var d):
                return d;
            case KumikoFilterValueKind.Date
                when DateTime.TryParse(text, invariant, DateTimeStyles.RoundtripKind, out var dt):
                return dt;
            case KumikoFilterValueKind.Time
                when TimeOnly.TryParseExact(text, "O", invariant, DateTimeStyles.None, out var time):
                return time;
            case KumikoFilterValueKind.Time
                when TimeSpan.TryParse(text, invariant, out var span):
                return span;
            default:
                return text; // text, or a value that no longer parses as its kind
        }
    }
}
