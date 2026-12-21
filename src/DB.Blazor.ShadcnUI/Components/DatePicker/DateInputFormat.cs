using System.Globalization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Culture-aware formatting and tolerant parsing shared by <see cref="DatePicker"/> and
/// <see cref="DateRangePicker"/>.
/// </summary>
/// <remarks>
/// <para>
/// Formatting uses the consumer's <see cref="DatePicker.Format"/> when it is set; otherwise the
/// culture's <see cref="DateTimeFormatInfo.ShortDatePattern"/> is used (plus a time segment when
/// <see cref="DatePicker.ShowTime"/> is on).
/// </para>
/// <para>
/// Parsing accepts the culture's short/long date patterns, the common <c>dd.MM.yyyy</c> (and
/// <c>dd-MM-yyyy</c>) and <c>yyyy-MM-dd</c> conventions, each with an optional
/// <c>HH:mm[:ss]</c> or <c>h:mm[:ss] AM/PM</c> time part. A final <see cref="DateTime.TryParse(string, IFormatProvider, DateTimeStyles, out DateTime)"/>
/// pass keeps culture-specific spellings (for example a long month name) working. No JavaScript or
/// date library is involved.
/// </para>
/// </remarks>
internal static class DateInputFormat
{
    private static readonly string[] DatePatterns =
    [
        "yyyy-MM-dd",
        "yyyy-M-d",
        "dd.MM.yyyy",
        "d.M.yyyy",
        "dd-MM-yyyy",
        "d-M-yyyy",
    ];

    private static readonly string[] TimePatterns =
    [
        "HH:mm",
        "H:mm",
        "HH:mm:ss",
        "H:mm:ss",
        "h:mm tt",
        "h:mm:ss tt",
    ];

    private static readonly string[] Separators = [" ", "T"];

    /// <summary>The time segment for the requested clock and precision.</summary>
    public static string TimePattern(bool showSeconds, bool use24Hour) =>
        use24Hour
            ? showSeconds ? "HH:mm:ss" : "HH:mm"
            : showSeconds ? "h:mm:ss tt" : "h:mm tt";

    /// <summary>The default display pattern for the requested culture and options.</summary>
    public static string DefaultPattern(CultureInfo culture, bool showTime, bool showSeconds, bool use24Hour) =>
        showTime
            ? culture.DateTimeFormat.ShortDatePattern + " " + TimePattern(showSeconds, use24Hour)
            : culture.DateTimeFormat.ShortDatePattern;

    /// <summary>Formats <paramref name="value"/>, falling back to the default pattern on a bad consumer format.</summary>
    public static string Format(
        DateTime value,
        CultureInfo culture,
        string? format,
        bool showTime,
        bool showSeconds,
        bool use24Hour)
    {
        var pattern = string.IsNullOrWhiteSpace(format)
            ? DefaultPattern(culture, showTime, showSeconds, use24Hour)
            : format;

        try
        {
            return value.ToString(pattern, culture);
        }
        catch (FormatException)
        {
            // A malformed consumer format must not take the whole field down; fall back to the
            // culture's short date (with the time segment when ShowTime is on).
            return value.ToString(DefaultPattern(culture, showTime, showSeconds, use24Hour), culture);
        }
    }

    /// <summary>
    /// Parses a date with an optional time. <paramref name="hasTime"/> reports whether the matched
    /// text carried a time segment, so the caller can preserve an already selected time when the
    /// user types only a date.
    /// </summary>
    public static bool TryParse(
        string? text,
        CultureInfo culture,
        string? format,
        out DateTime value,
        out bool hasTime)
    {
        value = default;
        hasTime = false;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var input = text.Trim();

        if (!string.IsNullOrWhiteSpace(format) &&
            DateTime.TryParseExact(input, format, culture, DateTimeStyles.AllowWhiteSpaces, out value))
        {
            hasTime = HasTimeSegment(format);
            return true;
        }

        if (TryExact(input, culture.DateTimeFormat.ShortDatePattern, culture, out value, out hasTime))
        {
            return true;
        }

        if (TryExact(input, culture.DateTimeFormat.LongDatePattern, culture, out value, out hasTime))
        {
            return true;
        }

        foreach (var datePattern in DatePatterns)
        {
            if (TryExact(input, datePattern, culture, out value, out hasTime))
            {
                return true;
            }
        }

        // A final culture parse keeps textual spellings ("November 20, 2026") working. It is
        // guarded so a bare time ("14:30", "2:30 PM") is not silently given today's date.
        if (HasDateMarker(input) &&
            DateTime.TryParse(input, culture, DateTimeStyles.AllowWhiteSpaces, out value))
        {
            hasTime = value.TimeOfDay != TimeSpan.Zero || input.Contains(':');
            return true;
        }

        value = default;
        hasTime = false;
        return false;
    }

    /// <summary>True when a .NET format string carries a time-of-day segment.</summary>
    public static bool HasTimeSegment(string format)
    {
        if (string.IsNullOrEmpty(format))
        {
            return false;
        }

        if (format.Length == 1)
        {
            return format[0] is 'f' or 'F' or 'g' or 'G' or 'o' or 'O' or 'u' or 'U'
                or 'r' or 'R' or 't' or 'T' or 's' or 'S';
        }

        var inQuote = false;
        var quote = '\0';
        for (var index = 0; index < format.Length; index++)
        {
            var character = format[index];
            if (character == '\\')
            {
                index++;
                continue;
            }

            if (inQuote)
            {
                if (character == quote)
                {
                    inQuote = false;
                }

                continue;
            }

            if (character is '\'' or '"')
            {
                inQuote = true;
                quote = character;
                continue;
            }

            if (character is 'H' or 'h' or 'm' or 's' or 't' or 'f')
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True when the text contains a date-like marker: a date separator or a run of at least four
    /// digits (a year). A bare time has neither, so the culture fallback leaves it to the time field.
    /// </summary>
    private static bool HasDateMarker(string input)
    {
        var digits = 0;
        foreach (var character in input)
        {
            if (character is '/' or '.' or '-' or ',')
            {
                return true;
            }

            if (char.IsDigit(character))
            {
                digits++;
                if (digits >= 4)
                {
                    return true;
                }

                continue;
            }

            if (character is not (' ' or '\u00A0' or '\u2009' or '\u202F'))
            {
                digits = 0;
            }
        }

        return false;
    }

    private static bool TryExact(
        string input,
        string datePattern,
        CultureInfo culture,
        out DateTime value,
        out bool hasTime)
    {        if (DateTime.TryParseExact(input, datePattern, culture, DateTimeStyles.AllowWhiteSpaces, out value))
        {
            hasTime = false;
            return true;
        }

        foreach (var timePattern in TimePatterns)
        {
            foreach (var separator in Separators)
            {
                var combined = datePattern + separator + timePattern;
                if (DateTime.TryParseExact(input, combined, culture, DateTimeStyles.AllowWhiteSpaces, out value))
                {
                    hasTime = true;
                    return true;
                }
            }
        }

        value = default;
        hasTime = false;
        return false;
    }
}
