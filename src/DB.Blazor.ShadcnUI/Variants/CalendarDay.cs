namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One day as DayPicker's custom <c>DayButton</c> component sees it: the date and its modifiers.
/// Passed to <see cref="Calendar.DayContent"/>.
/// </summary>
/// <param name="Date">The day.</param>
/// <param name="Outside">True for a leading/trailing day of an adjacent month.</param>
/// <param name="Today">True for today.</param>
/// <param name="Selected">True when the day belongs to the current selection.</param>
/// <param name="RangeStart">True for the first day of a range.</param>
/// <param name="RangeMiddle">True for a day between the two ends of a range.</param>
/// <param name="RangeEnd">True for the last day of a range.</param>
/// <param name="Disabled">True when a <c>disabled</c> matcher or a date bound excludes the day.</param>
public readonly record struct CalendarDay(
    DateOnly Date,
    bool Outside,
    bool Today,
    bool Selected,
    bool RangeStart,
    bool RangeMiddle,
    bool RangeEnd,
    bool Disabled);
