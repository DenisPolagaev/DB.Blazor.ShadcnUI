using System.Globalization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Formats a <see cref="DateTimeOffset"/> as a relative phrase (<c>3 minutes ago</c>,
/// <c>in 2 hours</c>). The thresholds and the long/short/narrow wording follow
/// <c>Intl.RelativeTimeFormat</c> in <c>en</c>; the phrases themselves go through
/// <see cref="ShadcnLocalizer"/>, so a host can translate them without touching the component.
/// </summary>
internal static class RelativeTimeFormatter
{
    private static readonly TimeSpan JustNow = TimeSpan.FromSeconds(5);

    /// <summary>Formats <paramref name="value"/> relative to <paramref name="now"/>.</summary>
    /// <remarks>
    /// Durations are approximate above a week: a month is 30 days and a year is 365 days, because
    /// the phrase is a short human summary rather than a calendar calculation.
    /// </remarks>
    internal static string Format(
        DateTimeOffset value,
        DateTimeOffset now,
        RelativeTimeStyle style,
        CultureInfo culture)
    {
        var distance = now - value;
        var isFuture = distance < TimeSpan.Zero;
        var absolute = distance.Duration();

        if (absolute < JustNow)
        {
            return ShadcnLocalizer.Get("just now", culture);
        }

        var (unit, count) = Measure(absolute);
        var (singular, plural) = UnitWords(unit, style);
        var word = count == 1 ? singular : plural;
        var key = style == RelativeTimeStyle.Narrow
            ? isFuture ? $"in {{0}}{word}" : $"{{0}}{word} ago"
            : isFuture ? $"in {{0}} {word}" : $"{{0}} {word} ago";

        return ShadcnLocalizer.Format(culture, key, count);
    }

    private static (RelativeTimeUnit Unit, long Count) Measure(TimeSpan absolute)
    {
        if (absolute < TimeSpan.FromMinutes(1))
        {
            return (RelativeTimeUnit.Second, (long)absolute.TotalSeconds);
        }

        if (absolute < TimeSpan.FromHours(1))
        {
            return (RelativeTimeUnit.Minute, (long)absolute.TotalMinutes);
        }

        if (absolute < TimeSpan.FromDays(1))
        {
            return (RelativeTimeUnit.Hour, (long)absolute.TotalHours);
        }

        if (absolute < TimeSpan.FromDays(7))
        {
            return (RelativeTimeUnit.Day, (long)absolute.TotalDays);
        }

        if (absolute < TimeSpan.FromDays(30))
        {
            return (RelativeTimeUnit.Week, (long)(absolute.TotalDays / 7));
        }

        return absolute < TimeSpan.FromDays(365)
            ? (RelativeTimeUnit.Month, (long)(absolute.TotalDays / 30))
            : (RelativeTimeUnit.Year, (long)(absolute.TotalDays / 365));
    }

    private static (string Singular, string Plural) UnitWords(RelativeTimeUnit unit, RelativeTimeStyle style) =>
        (unit, style) switch
        {
            (RelativeTimeUnit.Second, RelativeTimeStyle.Long) => ("second", "seconds"),
            (RelativeTimeUnit.Minute, RelativeTimeStyle.Long) => ("minute", "minutes"),
            (RelativeTimeUnit.Hour, RelativeTimeStyle.Long) => ("hour", "hours"),
            (RelativeTimeUnit.Day, RelativeTimeStyle.Long) => ("day", "days"),
            (RelativeTimeUnit.Week, RelativeTimeStyle.Long) => ("week", "weeks"),
            (RelativeTimeUnit.Month, RelativeTimeStyle.Long) => ("month", "months"),
            (RelativeTimeUnit.Year, RelativeTimeStyle.Long) => ("year", "years"),

            (RelativeTimeUnit.Day, RelativeTimeStyle.Short) => ("day", "days"),
            (RelativeTimeUnit.Second, RelativeTimeStyle.Short) => ("sec.", "sec."),
            (RelativeTimeUnit.Minute, RelativeTimeStyle.Short) => ("min.", "min."),
            (RelativeTimeUnit.Hour, RelativeTimeStyle.Short) => ("hr.", "hr."),
            (RelativeTimeUnit.Week, RelativeTimeStyle.Short) => ("wk.", "wk."),
            (RelativeTimeUnit.Month, RelativeTimeStyle.Short) => ("mo.", "mo."),
            (RelativeTimeUnit.Year, RelativeTimeStyle.Short) => ("yr.", "yr."),

            (RelativeTimeUnit.Second, RelativeTimeStyle.Narrow) => ("s", "s"),
            (RelativeTimeUnit.Minute, RelativeTimeStyle.Narrow) => ("m", "m"),
            (RelativeTimeUnit.Hour, RelativeTimeStyle.Narrow) => ("h", "h"),
            (RelativeTimeUnit.Day, RelativeTimeStyle.Narrow) => ("d", "d"),
            (RelativeTimeUnit.Week, RelativeTimeStyle.Narrow) => ("w", "w"),
            (RelativeTimeUnit.Month, RelativeTimeStyle.Narrow) => ("mo", "mo"),
            _ => ("y", "y"),
        };

    private enum RelativeTimeUnit
    {
        Second,
        Minute,
        Hour,
        Day,
        Week,
        Month,
        Year,
    }
}
