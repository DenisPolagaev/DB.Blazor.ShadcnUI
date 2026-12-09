namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The views an <see cref="EventCalendar"/> can render.</summary>
public enum EventCalendarView
{
    /// <summary>One month as a grid of days with appointment chips.</summary>
    Month,

    /// <summary>Seven days as a time grid with an optional all-day lane.</summary>
    Week,

    /// <summary>One day as a time grid with an optional all-day lane.</summary>
    Day,

    /// <summary>A chronological list of the appointments in the period.</summary>
    Agenda,

    /// <summary>Twelve compact month grids, one per month of the year.</summary>
    Year,

    /// <summary>Twelve month rows of day cells, one row per month.</summary>
    YearPlanner,

    /// <summary>Twelve month rows with appointment bars on a day track.</summary>
    YearTimeline,
}

/// <summary>Maps <see cref="EventCalendarView"/> onto the <c>data-view</c> attribute.</summary>
public static class EventCalendarViewNames
{
    /// <summary><c>month</c>, <c>week</c>, <c>day</c>, <c>agenda</c>, <c>year</c>, <c>year-planner</c> or <c>year-timeline</c>.</summary>
    /// <param name="view">The view to encode.</param>
    public static string ToDataValue(this EventCalendarView view) => view switch
    {
        EventCalendarView.Week => "week",
        EventCalendarView.Day => "day",
        EventCalendarView.Agenda => "agenda",
        EventCalendarView.Year => "year",
        EventCalendarView.YearPlanner => "year-planner",
        EventCalendarView.YearTimeline => "year-timeline",
        _ => "month",
    };

    /// <summary>The human-readable label of a view, used by the toolbar and the ARIA announcements.</summary>
    /// <param name="view">The view to label.</param>
    public static string ToLabel(this EventCalendarView view) => view switch
    {
        EventCalendarView.Week => "Week",
        EventCalendarView.Day => "Day",
        EventCalendarView.Agenda => "Agenda",
        EventCalendarView.Year => "Year",
        EventCalendarView.YearPlanner => "Year planner",
        EventCalendarView.YearTimeline => "Year timeline",
        _ => "Month",
    };
}

/// <summary>
/// One appointment of an <see cref="EventCalendar"/>.
/// </summary>
/// <remarks>
/// <para><see cref="Start"/> is inclusive and <see cref="End"/> is exclusive, matching the ReUI
/// event model and RFC 5545. For an all-day appointment both instants should be midnights and the
/// end date is the first day after the appointment.</para>
/// <para>Recurrence is not implemented: an appointment is a single range. A host that needs
/// recurring appointments expands the series before passing it to
/// <see cref="EventCalendar.Appointments"/> or returns the expanded occurrences from
/// <see cref="EventCalendar.LoadData"/>.</para>
/// </remarks>
public sealed class CalendarAppointment
{
    /// <summary>A stable identifier, unique across the calendar and rendered as <c>data-id</c>.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The appointment title.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>The inclusive start instant.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>The exclusive end instant; when it is not after <see cref="Start"/> the appointment lasts one slot.</summary>
    public DateTimeOffset End { get; init; }

    /// <summary>Renders the appointment in the all-day lane (month and week/day views).</summary>
    public bool AllDay { get; init; }

    /// <summary>An optional CSS colour used for the appointment accent.</summary>
    public string? Color { get; init; }

    /// <summary>An optional category label, rendered as <c>data-category</c> and in the agenda.</summary>
    public string? Category { get; init; }

    /// <summary>An optional description shown in the agenda and in the appointment tooltip.</summary>
    public string? Description { get; init; }

    /// <summary>An optional resource identifier; forwarded to the move and resize events.</summary>
    public string? ResourceId { get; init; }

    /// <summary>
    /// Per-appointment override of <see cref="EventCalendar.Editable"/>; <c>false</c> makes this
    /// appointment read-only even when the calendar is editable.
    /// </summary>
    public bool? Editable { get; init; }

    /// <summary>Arbitrary host data carried through the events.</summary>
    public object? Data { get; init; }

    /// <summary>The effective end: <see cref="End"/> or one slot after <see cref="Start"/>.</summary>
    public DateTimeOffset EffectiveEnd => End > Start ? End : Start.AddMinutes(AllDay ? 1440 : 30);
}

/// <summary>The range and view a <see cref="EventCalendar"/> asks the server for.</summary>
/// <param name="RangeStart">
/// The first visible day, inclusive. For <see cref="EventCalendarView.Month"/> this is the first
/// day of the rendered grid, not the first day of the month.
/// </param>
/// <param name="RangeEnd">The day after the last visible day (exclusive).</param>
/// <param name="View">The view the range belongs to.</param>
public sealed record EventCalendarLoadArgs(DateOnly RangeStart, DateOnly RangeEnd, EventCalendarView View);

/// <summary>
/// The context of <see cref="EventCalendar.HeaderTemplate"/>: one rendered header and the date it
/// describes.
/// </summary>
/// <param name="Date">The day, week or month the header belongs to.</param>
/// <param name="Title">The default text the built-in header would render.</param>
/// <param name="View">The view that renders the header.</param>
public sealed record EventCalendarHeaderContext(DateOnly Date, string Title, EventCalendarView View);

/// <summary>Reported after a pointer or keyboard move of an appointment.</summary>
/// <param name="Appointment">The appointment as it was before the move.</param>
/// <param name="OldStart">The start before the move.</param>
/// <param name="OldEnd">The end before the move.</param>
/// <param name="Start">The proposed start.</param>
/// <param name="End">The proposed end.</param>
/// <param name="AllDay">Whether the moved appointment is all-day.</param>
/// <param name="View">The view in which the move happened.</param>
public sealed record CalendarAppointmentMove(
    CalendarAppointment Appointment,
    DateTimeOffset OldStart,
    DateTimeOffset OldEnd,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool AllDay,
    EventCalendarView View);

/// <summary>The edge of an appointment a resize gesture dragged.</summary>
public enum CalendarAppointmentResizeEdge
{
    /// <summary>The start edge.</summary>
    Start,

    /// <summary>The end edge.</summary>
    End,
}

/// <summary>Reported after a pointer or keyboard resize of an appointment.</summary>
/// <param name="Appointment">The appointment as it was before the resize.</param>
/// <param name="Edge">The edge that was dragged.</param>
/// <param name="OldStart">The start before the resize.</param>
/// <param name="OldEnd">The end before the resize.</param>
/// <param name="Start">The proposed start.</param>
/// <param name="End">The proposed end.</param>
/// <param name="View">The view in which the resize happened.</param>
public sealed record CalendarAppointmentResize(
    CalendarAppointment Appointment,
    CalendarAppointmentResizeEdge Edge,
    DateTimeOffset OldStart,
    DateTimeOffset OldEnd,
    DateTimeOffset Start,
    DateTimeOffset End,
    EventCalendarView View);
