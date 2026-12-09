using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One custom modifier of react-day-picker's <c>modifiers</c> map: a named matcher (a predicate or
/// a fixed list of dates) plus the class, style and data attributes its active days receive.
/// </summary>
/// <remarks>
/// DayPicker exposes modifiers to the custom component pipeline and lets
/// <c>modifiersClassNames</c>/<c>modifiersStyles</c> decorate the day cell. The port folds both
/// maps into this one object so the matcher and its presentation stay together. A modifier is
/// matched against a <see cref="DateOnly"/>; the class and style are applied to the day's
/// <c>&lt;td&gt;</c> (the same element DayPicker decorates), and every
/// <see cref="DataAttributes"/> entry is splatted onto that cell (for example
/// <c>["data-booked"] = "true"</c>).
/// </remarks>
public sealed class CalendarModifier
{
    /// <summary>Creates a predicate modifier: every day the predicate accepts is decorated.</summary>
    /// <param name="name">The modifier name (DayPicker's key, such as <c>booked</c>).</param>
    /// <param name="predicate">The matcher; it must never return <see langword="true"/> for a hidden day.</param>
    public CalendarModifier(string name, Func<DateOnly, bool> predicate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(predicate);
        Name = name;
        Predicate = predicate;
    }

    /// <summary>Creates a date-list modifier: exactly the listed days are decorated.</summary>
    /// <param name="name">The modifier name (DayPicker's key, such as <c>booked</c>).</param>
    /// <param name="dates">The matching dates.</param>
    public CalendarModifier(string name, IReadOnlyList<DateOnly> dates)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(dates);
        Name = name;
        Dates = dates;
    }

    /// <summary>The modifier name, also reported in <see cref="CalendarDay.Modifiers"/>.</summary>
    public string Name { get; }

    /// <summary>The predicate matcher, when this modifier was created from one.</summary>
    public Func<DateOnly, bool>? Predicate { get; }

    /// <summary>The fixed dates, when this modifier was created from a list.</summary>
    public IReadOnlyList<DateOnly>? Dates { get; }

    /// <summary>The class list added to the day cell while the modifier is active.</summary>
    public string? Class { get; init; }

    /// <summary>The inline style added to the day cell while the modifier is active.</summary>
    public string? Style { get; init; }

    /// <summary>
    /// Extra attributes splatted onto the day cell while the modifier is active. Keys are used
    /// verbatim, so use <c>data-*</c>/<c>aria-*</c> names rather than <c>class</c> or <c>style</c>.
    /// </summary>
    public IReadOnlyDictionary<string, string>? DataAttributes { get; init; }

    /// <summary>True when <paramref name="date"/> belongs to this modifier.</summary>
    /// <param name="date">The day to test.</param>
    public bool Matches(DateOnly date) =>
        (Predicate?.Invoke(date) ?? false) || (Dates?.Contains(date) ?? false);
}

/// <summary>
/// Inclusive bounds of the year dropdown of a <see cref="Calendar"/> with
/// <see cref="CalendarCaptionLayout.Dropdown"/> (DayPicker's <c>startMonth</c>/<c>endMonth</c>
/// effect on the year <c>&lt;select&gt;</c>).
/// </summary>
/// <remarks>
/// The bounds are normalized, so <c>new CalendarYearRange(2030, 2020)</c> is the same range as
/// <c>new CalendarYearRange(2020, 2030)</c>. A year range replaces the calendar's default
/// (<see cref="Calendar.FromDate"/>/<see cref="Calendar.ToDate"/> or the displayed year ±100),
/// but the displayed month's own year is always kept in the list so the current caption stays
/// selectable.
/// </remarks>
public readonly record struct CalendarYearRange
{
    /// <summary>Creates a year range, swapping <paramref name="start"/> and <paramref name="end"/> when inverted.</summary>
    /// <param name="start">The first year offered by the dropdown.</param>
    /// <param name="end">The last year offered by the dropdown.</param>
    public CalendarYearRange(int start, int end)
    {
        Start = Math.Min(start, end);
        End = Math.Max(start, end);
    }

    /// <summary>The first year offered by the dropdown.</summary>
    public int Start { get; }

    /// <summary>The last year offered by the dropdown.</summary>
    public int End { get; }

    /// <summary>Deconstructs the range into its bounds.</summary>
    /// <param name="start">The first year.</param>
    /// <param name="end">The last year.</param>
    public void Deconstruct(out int start, out int end)
    {
        start = Start;
        end = End;
    }

    /// <summary>Converts a <c>(Start, End)</c> tuple into a year range, keeping its normalization.</summary>
    /// <param name="range">The tuple to convert.</param>
    public static implicit operator CalendarYearRange((int Start, int End) range) =>
        new(range.Start, range.End);
}

/// <summary>Which chevron a <see cref="Calendar"/> chevron template should draw.</summary>
public enum CalendarChevronOrientation
{
    /// <summary>DayPicker's <c>orientation="left"</c>; the previous-month button.</summary>
    Left,

    /// <summary>DayPicker's <c>orientation="right"</c>; the next-month button.</summary>
    Right,

    /// <summary>DayPicker's <c>orientation="down"</c>; the dropdown caption chevron.</summary>
    Down,
}

/// <summary>
/// The data react-day-picker passes to its <c>Day</c>/<c>DayButton</c> components: the date, its
/// day flags, the active selection state and the active modifier names.
/// </summary>
public sealed class CalendarDay
{
    internal CalendarDay(
        DateOnly date,
        int weekNumber,
        bool outside,
        bool today,
        bool selected,
        bool rangeStart,
        bool rangeMiddle,
        bool rangeEnd,
        bool disabled,
        bool hidden,
        bool focused,
        bool isSelectable,
        IReadOnlyList<string> modifiers)
    {
        Date = date;
        WeekNumber = weekNumber;
        Outside = outside;
        Today = today;
        Selected = selected;
        RangeStart = rangeStart;
        RangeMiddle = rangeMiddle;
        RangeEnd = rangeEnd;
        Disabled = disabled;
        Hidden = hidden;
        Focused = focused;
        IsSelectable = isSelectable;
        Modifiers = modifiers;
    }

    /// <summary>The day.</summary>
    public DateOnly Date { get; }

    /// <summary>The ISO-8601 week number of the row the day belongs to.</summary>
    public int WeekNumber { get; }

    /// <summary>True for a day of the adjacent month shown to fill the grid.</summary>
    public bool Outside { get; }

    /// <summary>True for today.</summary>
    public bool Today { get; }

    /// <summary>True when the day is part of the current selection (single, multiple or range).</summary>
    public bool Selected { get; }

    /// <summary>True for the first day of a completed range.</summary>
    public bool RangeStart { get; }

    /// <summary>True for a day strictly inside a completed range.</summary>
    public bool RangeMiddle { get; }

    /// <summary>True for the last day of a completed range.</summary>
    public bool RangeEnd { get; }

    /// <summary>True when <see cref="Calendar.DisabledDays"/> or the date bounds reject the day.</summary>
    public bool Disabled { get; }

    /// <summary>True for an outside day with <see cref="Calendar.ShowOutsideDays"/> set to false.</summary>
    public bool Hidden { get; }

    /// <summary>True for the roving keyboard focus target.</summary>
    public bool Focused { get; }

    /// <summary>True when the day can be selected and focused (not disabled and not hidden).</summary>
    public bool IsSelectable { get; }

    /// <summary>
    /// The active modifier names: DayPicker's built-in flags (<c>outside</c>, <c>today</c>,
    /// <c>selected</c>, <c>range_start</c>, <c>range_middle</c>, <c>range_end</c>,
    /// <c>disabled</c>, <c>hidden</c>, <c>focused</c>) followed by the custom
    /// <see cref="Calendar.Modifiers"/> names that match.
    /// </summary>
    public IReadOnlyList<string> Modifiers { get; }
}

/// <summary>
/// The context of a custom <see cref="Calendar.DayButton"/>: everything the port's built-in
/// shadcn <c>Button</c> would render, so a consumer can draw its own button without losing the
/// selection and keyboard wiring.
/// </summary>
public sealed class CalendarDayButtonContext
{
    internal CalendarDayButtonContext(
        CalendarDay day,
        string? @class,
        string text,
        bool disabled,
        EventCallback<MouseEventArgs> onClick,
        IReadOnlyDictionary<string, object> attributes)
    {
        Day = day;
        Class = @class;
        Text = text;
        Disabled = disabled;
        OnClick = onClick;
        Attributes = attributes;
    }

    /// <summary>The day being rendered.</summary>
    public CalendarDay Day { get; }

    /// <summary>The port's <c>CalendarDayButton</c> class list, ready for the custom button.</summary>
    public string? Class { get; }

    /// <summary>The formatted day label (the default content).</summary>
    public string Text { get; }

    /// <summary>True when the day is disabled or hidden.</summary>
    public bool Disabled { get; }

    /// <summary>Selects the day (and advances the range/focus) exactly like the built-in button.</summary>
    public EventCallback<MouseEventArgs> OnClick { get; }

    /// <summary>
    /// The remaining button attributes: <c>tabindex</c>, <c>data-day</c>, the range/selection
    /// flags, <c>aria-*</c> and the keyboard/focus/hover handlers. Splat them on the custom button.
    /// </summary>
    public IReadOnlyDictionary<string, object> Attributes { get; }
}

/// <summary>The context of a custom <see cref="Calendar.MonthCaption"/>.</summary>
public sealed class CalendarMonth
{
    internal CalendarMonth(
        DateOnly month,
        int displayIndex,
        string captionId,
        bool dropdown,
        string label,
        string monthLabel,
        string yearLabel)
    {
        Month = month;
        DisplayIndex = displayIndex;
        CaptionId = captionId;
        Dropdown = dropdown;
        Label = label;
        MonthLabel = monthLabel;
        YearLabel = yearLabel;
    }

    /// <summary>The first day of the displayed month.</summary>
    public DateOnly Month { get; }

    /// <summary>The zero-based index of the month inside <see cref="Calendar.NumberOfMonths"/>.</summary>
    public int DisplayIndex { get; }

    /// <summary>The id the grid's <c>aria-labelledby</c> points at.</summary>
    public string CaptionId { get; }

    /// <summary>True when the calendar uses <see cref="CalendarCaptionLayout.Dropdown"/>.</summary>
    public bool Dropdown { get; }

    /// <summary>The formatted caption label (DayPicker's <c>formatCaption</c>).</summary>
    public string Label { get; }

    /// <summary>The formatted month dropdown label (DayPicker's <c>formatMonthDropdown</c>).</summary>
    public string MonthLabel { get; }

    /// <summary>The formatted year dropdown label (DayPicker's <c>formatYearDropdown</c>).</summary>
    public string YearLabel { get; }
}

/// <summary>The context of a custom <see cref="Calendar.WeekNumber"/>.</summary>
public sealed class CalendarWeekNumber
{
    internal CalendarWeekNumber(int number, DateOnly weekStart, string text)
    {
        Number = number;
        WeekStart = weekStart;
        Text = text;
    }

    /// <summary>The ISO-8601 week number.</summary>
    public int Number { get; }

    /// <summary>The first day of the week row.</summary>
    public DateOnly WeekStart { get; }

    /// <summary>The formatted week number (DayPicker's <c>formatWeekNumber</c>).</summary>
    public string Text { get; }
}
