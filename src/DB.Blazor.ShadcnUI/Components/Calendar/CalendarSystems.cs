using System.Globalization;
using GlobalizationCalendar = System.Globalization.Calendar;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The calendar system a <see cref="Calendar"/> lays its month grid out in. Values are always
/// Gregorian <see cref="DateOnly"/> instances (including the selection and range values); the
/// system only changes the month boundaries, year/month/day numbering and captions, mirroring the
/// Persian/Hijri/Jalali examples in the shadcn/ui Calendar docs.
/// </summary>
public enum CalendarSystem
{
    /// <summary>The Gregorian calendar (the default).</summary>
    Gregorian,

    /// <summary>The Persian / Jalali calendar (<see cref="PersianCalendar"/>).</summary>
    Persian,

    /// <summary>The Hijri calendar (<see cref="HijriCalendar"/>).</summary>
    Hijri,
}

/// <summary>Maps <see cref="CalendarSystem"/> onto the exact strings used by tests and data attributes.</summary>
public static class CalendarSystemNames
{
    /// <summary><c>CalendarSystem</c> → the lowercase data value.</summary>
    /// <param name="system">The calendar system.</param>
    public static string ToDataValue(this CalendarSystem system) => system switch
    {
        CalendarSystem.Persian => "persian",
        CalendarSystem.Hijri => "hijri",
        _ => "gregorian",
    };
}

/// <summary>
/// Converts between Gregorian <see cref="DateOnly"/> values and a <see cref="CalendarSystem"/>'s
/// month grid. Kept internal to the Calendar family so the public API stays one enum parameter.
/// </summary>
internal sealed class CalendarSystemAdapter
{
    private static readonly string[] PersianMonths =
    [
        "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
        "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند",
    ];

    private static readonly string[] HijriMonths =
    [
        "محرم", "صفر", "ربیع‌الاول", "ربیع‌الثانی", "جمادی‌الاول", "جمادی‌الثانی",
        "رجب", "شعبان", "رمضان", "شوال", "ذی‌القعده", "ذی‌الحجه",
    ];

    private CalendarSystemAdapter(CalendarSystem system)
    {
        System = system;
        Calendar = system switch
        {
            CalendarSystem.Persian => new PersianCalendar(),
            CalendarSystem.Hijri => new HijriCalendar(),
            _ => new GregorianCalendar(),
        };
    }

    /// <summary>The wrapped system.</summary>
    public CalendarSystem System { get; }

    /// <summary>The .NET calendar implementation.</summary>
    private GlobalizationCalendar Calendar { get; }

    /// <summary>True for the Gregorian system, which keeps the culture's date formatting.</summary>
    public bool IsGregorian => System == CalendarSystem.Gregorian;

    /// <summary>Creates the adapter for <paramref name="system"/>.</summary>
    /// <param name="system">The calendar system.</param>
    public static CalendarSystemAdapter For(CalendarSystem system) => new(system);

    /// <summary>The calendar-system year of a Gregorian date.</summary>
    public int GetYear(DateOnly date) => Calendar.GetYear(ToDateTime(date));

    /// <summary>The calendar-system month (1 based) of a Gregorian date.</summary>
    public int GetMonth(DateOnly date) => Calendar.GetMonth(ToDateTime(date));

    /// <summary>The calendar-system day of the month of a Gregorian date.</summary>
    public int GetDay(DateOnly date) => Calendar.GetDayOfMonth(ToDateTime(date));

    /// <summary>The number of days in the calendar month containing <paramref name="date"/>.</summary>
    public int GetDaysInMonth(DateOnly date) => Calendar.GetDaysInMonth(GetYear(date), GetMonth(date));

    /// <summary>The Gregorian date of the first day of the calendar month containing <paramref name="date"/>.</summary>
    public DateOnly GetMonthStart(DateOnly date) => GetMonthStart(GetYear(date), GetMonth(date));

    /// <summary>The Gregorian date of day 1 of a calendar-system year and month.</summary>
    public DateOnly GetMonthStart(int year, int month) =>
        DateOnly.FromDateTime(Calendar.ToDateTime(year, month, 1, 0, 0, 0, 0));

    /// <summary>The Gregorian date of the same calendar month shifted by <paramref name="months"/>.</summary>
    public DateOnly AddMonths(DateOnly month, int months) =>
        GetMonthStart(DateOnly.FromDateTime(Calendar.AddMonths(ToDateTime(month), months)));

    /// <summary>The Gregorian date shifted by calendar months, keeping the day when possible.</summary>
    public DateOnly AddMonthsClamped(DateOnly date, int months) =>
        DateOnly.FromDateTime(Calendar.AddMonths(ToDateTime(date), months));

    /// <summary>The localized month caption for a calendar month.</summary>
    public string MonthName(int month, CultureInfo culture) => System switch
    {
        CalendarSystem.Persian => PersianMonths[Math.Clamp(month - 1, 0, 11)],
        CalendarSystem.Hijri => HijriMonths[Math.Clamp(month - 1, 0, 11)],
        _ => new DateTime(2000, Math.Clamp(month, 1, 12), 1).ToString("MMMM", culture),
    };

    /// <summary>The short month name for dropdowns.</summary>
    public string ShortMonthName(int month, CultureInfo culture) => System switch
    {
        CalendarSystem.Persian => PersianMonths[Math.Clamp(month - 1, 0, 11)],
        CalendarSystem.Hijri => HijriMonths[Math.Clamp(month - 1, 0, 11)],
        _ => new DateTime(2000, Math.Clamp(month, 1, 12), 1).ToString("MMM", culture),
    };

    /// <summary>Formats a calendar month caption as month name + calendar year.</summary>
    public string Caption(DateOnly month, CultureInfo culture)
    {
        if (IsGregorian)
        {
            return month.ToString("MMMM yyyy", culture);
        }

        return $"{MonthName(GetMonth(month), culture)} {GetYear(month).ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>A localized accessible label for a day in the active calendar system.</summary>
    public string DayLabel(DateOnly date, CultureInfo culture)
    {
        if (IsGregorian)
        {
            return date.ToString("D", culture);
        }

        return $"{GetDay(date)} {MonthName(GetMonth(date), culture)} {GetYear(date).ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>The minimum year the .NET calendar accepts.</summary>
    public int MinYear => GetYear(DateOnly.FromDateTime(Calendar.MinSupportedDateTime));

    /// <summary>The maximum year the .NET calendar accepts.</summary>
    public int MaxYear => GetYear(DateOnly.FromDateTime(Calendar.MaxSupportedDateTime));

    private static DateTime ToDateTime(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);
}
