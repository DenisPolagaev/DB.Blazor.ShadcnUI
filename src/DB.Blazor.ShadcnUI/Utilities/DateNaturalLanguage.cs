using System.Globalization;
using System.Text.RegularExpressions;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Parses relative dates such as "today", "tomorrow", "in 3 days", "next monday" or the Russian
/// equivalents ("сегодня", "через 3 дня"). Used by <c>DatePicker</c> when
/// <c>NaturalLanguageInput</c> is enabled; it is separate from the culture/format parser so a
/// consumer's <c>ParseInput</c> can still take precedence for its own syntax.
/// </summary>
public static class DateNaturalLanguage
{
    private static readonly Dictionary<string, int> EnglishDays = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sunday"] = 0,
        ["monday"] = 1,
        ["tuesday"] = 2,
        ["wednesday"] = 3,
        ["thursday"] = 4,
        ["friday"] = 5,
        ["saturday"] = 6,
    };

    private static readonly Dictionary<string, int> RussianDays = new(StringComparer.OrdinalIgnoreCase)
    {
        ["воскресенье"] = 0,
        ["понедельник"] = 1,
        ["вторник"] = 2,
        ["среда"] = 3,
        ["четверг"] = 4,
        ["пятница"] = 5,
        ["суббота"] = 6,
    };

    private static readonly Regex RelativeEnglish = new(
        @"^(?:(?<future>in)\s+)?(?<amount>\d+)\s+(?<unit>day|days|week|weeks|month|months|year|years)\s*(?<past>ago)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(250));

    private static readonly Regex RelativeRussian = new(
        @"^(?:(?<future>через)\s+|(?<past>назад)\s+)?(?<amount>\d+)\s+(?<unit>день|дня|дней|неделю|недели|недель|месяц|месяца|месяцев|год|года|лет)(?:\s+(?<past>назад))?$|^(?<past2>назад)\s+(?<amount2>\d+)\s+(?<unit2>день|дня|дней|неделю|недели|недель|месяц|месяца|месяцев|год|года|лет)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(250));

    private static readonly Regex WeekdayEnglish = new(
        @"^(?<prefix>next|last|this)?\s*(?<day>[a-z]+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(250));

    private static readonly Regex WeekdayRussian = new(
        @"^(?<prefix>следующ\w*|прошл\w*|эт\w*)?\s*(?<day>[а-яё]+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(250));

    /// <summary>Tries to parse a relative/natural-language date expression.</summary>
    /// <param name="text">The user input.</param>
    /// <param name="today">The date used as the reference for relative phrases (normally today).</param>
    /// <param name="culture">Optional culture whose day names are also recognised.</param>
    /// <param name="value">The resolved date at midnight when parsing succeeds.</param>
    /// <returns><see langword="true"/> when the text is a recognised relative expression.</returns>
    public static bool TryParse(string? text, DateTime today, CultureInfo? culture, out DateTime value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var input = text.Trim().ToLowerInvariant();
        var reference = today.Date;

        switch (input)
        {
            case "today" or "сегодня":
                value = reference;
                return true;
            case "tomorrow" or "завтра":
                value = reference.AddDays(1);
                return true;
            case "yesterday" or "вчера":
                value = reference.AddDays(-1);
                return true;
            case "day after tomorrow" or "послезавтра":
                value = reference.AddDays(2);
                return true;
            case "day before yesterday" or "позавчера":
                value = reference.AddDays(-2);
                return true;
            case "next week" or "на следующей неделе":
                value = reference.AddDays(7);
                return true;
            case "last week" or "на прошлой неделе":
                value = reference.AddDays(-7);
                return true;
            case "next month" or "в следующем месяце":
                value = AddMonthsClamped(reference, 1);
                return true;
            case "last month" or "в прошлом месяце":
                value = AddMonthsClamped(reference, -1);
                return true;
            case "next year" or "в следующем году":
                value = reference.AddYears(1);
                return true;
            case "last year" or "в прошлом году":
                value = reference.AddYears(-1);
                return true;
        }

        var englishRelative = RelativeEnglish.Match(input);
        if (englishRelative.Success)
        {
            var amount = int.Parse(englishRelative.Groups["amount"].Value, CultureInfo.InvariantCulture);
            var unit = englishRelative.Groups["unit"].Value.ToLowerInvariant();
            var sign = englishRelative.Groups["past"].Success ? -1 : 1;
            return TryAddUnits(reference, amount * sign, unit, out value);
        }

        var russianRelative = RelativeRussian.Match(input);
        if (russianRelative.Success)
        {
            var amountText = russianRelative.Groups["amount"].Success
                ? russianRelative.Groups["amount"].Value
                : russianRelative.Groups["amount2"].Value;
            var unit = (russianRelative.Groups["unit"].Success
                    ? russianRelative.Groups["unit"].Value
                    : russianRelative.Groups["unit2"].Value)
                .ToLowerInvariant();
            var isPast = russianRelative.Groups["past"].Success || russianRelative.Groups["past2"].Success;
            var amount = int.Parse(amountText, CultureInfo.InvariantCulture);
            return TryAddUnits(reference, isPast ? -amount : amount, unit, out value);
        }

        if (TryParseWeekday(input, reference, culture, out value))
        {
            return true;
        }

        return false;
    }

    private static bool TryParseWeekday(string input, DateTime reference, CultureInfo? culture, out DateTime value)
    {
        value = default;

        string prefix = string.Empty;
        int? target = null;

        var english = WeekdayEnglish.Match(input);
        if (english.Success && EnglishDays.TryGetValue(english.Groups["day"].Value, out var englishDay))
        {
            prefix = english.Groups["prefix"].Value.ToLowerInvariant();
            target = englishDay;
        }
        else
        {
            var russian = WeekdayRussian.Match(input);
            if (russian.Success && RussianDays.TryGetValue(russian.Groups["day"].Value, out var russianDay))
            {
                var rawPrefix = russian.Groups["prefix"].Value.ToLowerInvariant();
                prefix = rawPrefix.StartsWith("след", StringComparison.Ordinal)
                    ? "next"
                    : rawPrefix.StartsWith("прош", StringComparison.Ordinal)
                        ? "last"
                        : rawPrefix.StartsWith("эт", StringComparison.Ordinal)
                            ? "this"
                            : string.Empty;
                target = russianDay;
            }
        }

        if (target is null && culture is not null)
        {
            var names = culture.DateTimeFormat.DayNames;
            for (var index = 0; index < names.Length && target is null; index++)
            {
                if (string.Equals(names[index], input, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(culture.DateTimeFormat.AbbreviatedDayNames[index], input, StringComparison.OrdinalIgnoreCase))
                {
                    target = index;
                }
            }
        }

        if (target is null)
        {
            return false;
        }

        var todayIndex = (int)reference.DayOfWeek;
        var delta = (target.Value - todayIndex + 7) % 7;
        switch (prefix)
        {
            case "last":
                delta = delta == 0 ? -7 : delta - 7;
                break;
            case "next":
                delta = delta == 0 ? 7 : delta;
                break;
        }

        value = reference.AddDays(delta);
        return true;
    }

    private static bool TryAddUnits(DateTime date, int amount, string unit, out DateTime value)
    {
        if (unit.StartsWith("day", StringComparison.Ordinal) || unit is "день" or "дня" or "дней")
        {
            value = date.AddDays(amount);
            return true;
        }

        if (unit.StartsWith("week", StringComparison.Ordinal) || unit.StartsWith("недел", StringComparison.Ordinal))
        {
            value = date.AddDays(amount * 7);
            return true;
        }

        if (unit.StartsWith("month", StringComparison.Ordinal) || unit.StartsWith("месяц", StringComparison.Ordinal))
        {
            value = AddMonthsClamped(date, amount);
            return true;
        }

        if (unit.StartsWith("year", StringComparison.Ordinal) || unit is "год" or "года" or "лет")
        {
            value = date.AddYears(amount);
            return true;
        }

        value = default;
        return false;
    }

    private static DateTime AddMonthsClamped(DateTime date, int months)
    {
        var first = new DateTime(date.Year, date.Month, 1, 0, 0, 0, date.Kind).AddMonths(months);
        var day = Math.Min(date.Day, DateTime.DaysInMonth(first.Year, first.Month));
        return new DateTime(first.Year, first.Month, day, 0, 0, 0, date.Kind);
    }
}
