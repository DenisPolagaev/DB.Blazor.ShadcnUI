using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="EventCalendar"/> contract: the month/week/day/agenda/year views, appointment
/// rendering, date selection, the asynchronous data adapter, click/move/resize callbacks, all-day
/// filtering, bounds, and the JS module lifecycle.
/// </summary>
public class EventCalendarTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-event-calendar.js";

    private static readonly DateOnly Anchor = new(2026, 12, 14);

    public EventCalendarTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static CalendarAppointment Appointment(
        string id,
        int day,
        int hour,
        int minute,
        int durationMinutes = 30,
        bool allDay = false) => new()
    {
        Id = id,
        Title = id,
        Start = new DateTimeOffset(2026, 12, day, hour, minute, 0, TimeSpan.Zero),
        End = new DateTimeOffset(2026, 12, day, hour, minute, 0, TimeSpan.Zero)
            .AddMinutes(allDay ? 1440 : durationMinutes),
        AllDay = allDay,
    };

    private static readonly CalendarAppointment[] Sample =
    [
        Appointment("standup", 14, 9, 0),
        Appointment("review", 14, 11, 0, 90),
        Appointment("retro", 16, 15, 0, 60),
        Appointment("launch", 18, 0, 0, allDay: true),
    ];

    private IRenderedComponent<EventCalendar> RenderCalendar(Action<ComponentParameterCollectionBuilder<EventCalendar>>? configure = null)
    {
        return Render<EventCalendar>(parameters =>
        {
            parameters.Add(calendar => calendar.Appointments, Sample);
            parameters.Add(calendar => calendar.Date, Anchor);
            parameters.Add(calendar => calendar.Culture, CultureInfo.InvariantCulture);
            parameters.Add(calendar => calendar.WeekStartsOn, DayOfWeek.Sunday);
            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public void EventCalendar_MonthRendersTheGridAndAppointments()
    {
        var cut = RenderCalendar();

        var root = cut.Find("[data-slot='event-calendar']");
        Assert.Equal("month", root.GetAttribute("data-view"));
        Assert.Equal("Event calendar", root.GetAttribute("aria-label"));

        var toolbar = cut.Find("[data-slot='event-calendar-toolbar']");
        Assert.Contains("December 2026", toolbar.TextContent);
        Assert.Equal(7, cut.FindAll("[data-slot='event-calendar-grid'] [role='columnheader']").Count);

        var day = cut.Find("[data-slot='event-calendar-day'][data-date='2026-12-14']");
        Assert.Contains("standup", day.TextContent);
        Assert.Contains("review", day.TextContent);
        Assert.Equal(4, cut.FindAll("[data-slot='event-calendar-appointment']").Count);

        var appointment = cut.Find("[data-slot='event-calendar-appointment'][data-id='standup']");
        Assert.Equal("false", appointment.GetAttribute("data-all-day"));
        Assert.Contains("09:00", appointment.TextContent);
    }

    [Fact]
    public void EventCalendar_WeekRendersSevenDayColumnsAndTimedPlacement()
    {
        var cut = RenderCalendar(parameters => parameters.Add(calendar => calendar.View, EventCalendarView.Week));

        Assert.Equal("week", cut.Find("[data-slot='event-calendar']").GetAttribute("data-view"));
        Assert.Equal(7, cut.FindAll("[data-slot='event-calendar-day-column']").Count);
        Assert.Single(cut.FindAll("[data-slot='event-calendar-scroll']"));
        Assert.Equal(7, cut.FindAll("[data-slot='event-calendar-allday']").Count);

        var appointment = cut.Find("[data-slot='event-calendar-appointment'][data-id='standup']");
        Assert.Contains("top: 37.5%", appointment.GetAttribute("style"));
        Assert.Contains("09:00", appointment.TextContent);
    }

    [Fact]
    public void EventCalendar_DayRendersOneColumn()
    {
        var cut = RenderCalendar(parameters => parameters.Add(calendar => calendar.View, EventCalendarView.Day));

        Assert.Equal("day", cut.Find("[data-slot='event-calendar']").GetAttribute("data-view"));
        Assert.Single(cut.FindAll("[data-slot='event-calendar-day-column']"));
        Assert.Contains("standup", cut.Find("[data-slot='event-calendar-grid']").TextContent);
    }

    [Fact]
    public void EventCalendar_AgendaGroupsByDayAndShowsEmptyState()
    {
        var cut = RenderCalendar(parameters => parameters.Add(calendar => calendar.View, EventCalendarView.Agenda));

        Assert.Single(cut.FindAll("[data-slot='event-calendar-agenda']"));
        Assert.Equal(3, cut.FindAll("[data-slot='event-calendar-agenda-day']").Count);
        Assert.Equal(4, cut.FindAll("[data-slot='event-calendar-agenda'] [data-slot='event-calendar-appointment']").Count);

        var empty = Render<EventCalendar>(parameters => parameters
            .Add(calendar => calendar.Date, Anchor)
            .Add(calendar => calendar.View, EventCalendarView.Agenda)
            .Add(calendar => calendar.Appointments, Array.Empty<CalendarAppointment>()));
        Assert.Contains("No results.", empty.Find("[data-slot='event-calendar-agenda']").TextContent);
    }

    [Fact]
    public void EventCalendar_YearRendersTwelveCompactMonths()
    {
        var cut = RenderCalendar(parameters => parameters.Add(calendar => calendar.View, EventCalendarView.Year));

        var root = cut.Find("[data-slot='event-calendar-year']");
        Assert.Equal("year", root.GetAttribute("data-view"));
        Assert.Equal(12, cut.FindAll("[data-slot='event-calendar-year-month']").Count);
        Assert.Contains(cut.FindAll("[data-slot='event-calendar-year-day']"),
            day => day.GetAttribute("data-date") == "2026-12-14" && day.GetAttribute("data-count") == "2");
    }

    [Fact]
    public void EventCalendar_YearPlannerAndTimelineRenderCompactOverviews()
    {
        var planner = RenderCalendar(parameters => parameters.Add(calendar => calendar.View, EventCalendarView.YearPlanner));
        Assert.Equal("year-planner", planner.Find("[data-slot='event-calendar-year']").GetAttribute("data-view"));
        Assert.Equal(365, planner.FindAll("[data-slot='event-calendar-year-day']").Count);

        var timeline = RenderCalendar(parameters => parameters.Add(calendar => calendar.View, EventCalendarView.YearTimeline));
        Assert.Equal("year-timeline", timeline.Find("[data-slot='event-calendar-year']").GetAttribute("data-view"));
        Assert.NotEmpty(timeline.FindAll("[data-slot='event-calendar-year'] [data-slot='event-calendar-appointment']"));
    }

    [Fact]
    public void EventCalendar_DateClickRaisesDateClickedAndDateChanged()
    {
        DateOnly? clicked = null;
        DateOnly? changed = null;
        var cut = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.DateClicked, date => clicked = date)
            .Add(calendar => calendar.DateChanged, date => changed = date));

        cut.Find("[data-slot='event-calendar-day'][data-date='2026-12-15']").Click();

        Assert.Equal(new DateOnly(2026, 12, 15), clicked);
        Assert.Equal(new DateOnly(2026, 12, 15), changed);
        Assert.Equal(new DateOnly(2026, 12, 15), cut.Instance.CurrentDate);
    }

    [Fact]
    public void EventCalendar_AppointmentClickRaisesTheCallback()
    {
        CalendarAppointment? clicked = null;
        var cut = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.AppointmentClicked, appointment => clicked = appointment));

        cut.Find("[data-slot='event-calendar-appointment'][data-id='review']").Click();

        Assert.NotNull(clicked);
        Assert.Equal("review", clicked!.Id);
    }

    [Fact]
    public async Task EventCalendar_ViewButtonsSwitchAndRaiseViewChanged()
    {
        EventCalendarView? changed = null;
        var cut = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.ViewChanged, view => changed = view));

        cut.Find("button[data-view='week']").Click();

        Assert.Equal(EventCalendarView.Week, changed);
        Assert.Equal(EventCalendarView.Week, cut.Instance.CurrentView);
        Assert.Equal("week", cut.Find("[data-slot='event-calendar']").GetAttribute("data-view"));

        await cut.InvokeAsync(() => cut.Instance.SetViewAsync(EventCalendarView.Agenda));
        Assert.Equal("agenda", cut.Find("[data-slot='event-calendar']").GetAttribute("data-view"));
    }

    [Fact]
    public void EventCalendar_LoadDataRequestsTheVisibleMonthRange()
    {
        EventCalendarLoadArgs? requested = null;
        var cut = Render<EventCalendar>(parameters => parameters
            .Add(calendar => calendar.Date, Anchor)
            .Add(calendar => calendar.View, EventCalendarView.Month)
            .Add(calendar => calendar.WeekStartsOn, DayOfWeek.Sunday)
            .Add(calendar => calendar.LoadData, args =>
            {
                requested = args;
                return Task.FromResult<IReadOnlyList<CalendarAppointment>>(Sample);
            }));

        cut.WaitForAssertion(() => Assert.NotNull(requested));
        Assert.Equal(new DateOnly(2026, 11, 29), requested!.RangeStart);
        Assert.Equal(new DateOnly(2027, 1, 3), requested.RangeEnd);
        Assert.Equal(EventCalendarView.Month, requested.View);
        Assert.Equal(4, cut.Instance.CurrentAppointments.Count);
        Assert.Equal(4, cut.FindAll("[data-slot='event-calendar-appointment']").Count);
    }

    [Fact]
    public void EventCalendar_LoadDataWeekRangeAndSubmission()
    {
        EventCalendarLoadArgs? requested = null;
        var cut = Render<EventCalendar>(parameters => parameters
            .Add(calendar => calendar.Date, Anchor)
            .Add(calendar => calendar.View, EventCalendarView.Week)
            .Add(calendar => calendar.WeekStartsOn, DayOfWeek.Sunday)
            .Add(calendar => calendar.LoadData, args =>
            {
                requested = args;
                return Task.FromResult<IReadOnlyList<CalendarAppointment>>(Sample);
            }));

        cut.WaitForAssertion(() => Assert.Equal(EventCalendarView.Week, requested?.View));
        Assert.Equal(new DateOnly(2026, 12, 13), requested!.RangeStart);
        Assert.Equal(new DateOnly(2026, 12, 20), requested.RangeEnd);
        Assert.Single(cut.FindAll("[data-slot='event-calendar-scroll']"));
    }

    [Fact]
    public void EventCalendar_LoadDataIsNotRepeatedForTheSameRange()
    {
        var calls = 0;
        var cut = Render<EventCalendar>(parameters => parameters
            .Add(calendar => calendar.Date, Anchor)
            .Add(calendar => calendar.LoadData, _ =>
            {
                calls++;
                return Task.FromResult<IReadOnlyList<CalendarAppointment>>(Sample);
            }));

        cut.WaitForAssertion(() => Assert.Equal(1, calls));
        cut.Render(parameters => parameters
            .Add(calendar => calendar.Date, Anchor)
            .Add(calendar => calendar.LoadData, _ =>
            {
                calls++;
                return Task.FromResult<IReadOnlyList<CalendarAppointment>>(Sample);
            }));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task EventCalendar_MoveRaisesTheCallbackAndUpdatesTheAppointment()
    {
        CalendarAppointmentMove? moved = null;
        var cut = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.Editable, true)
            .Add(calendar => calendar.AppointmentMoved, args => moved = args));

        await cut.InvokeAsync(() => cut.Instance.MoveAsync(
            "standup",
            new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 15, 9, 30, 0, TimeSpan.Zero)));

        Assert.NotNull(moved);
        Assert.Equal("standup", moved!.Appointment.Id);
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero), moved.Start);
        Assert.Equal(EventCalendarView.Month, moved.View);
        Assert.Contains("2026-12-15T09:00:00", cut.Find("[data-slot='event-calendar-appointment'][data-id='standup']")
            .GetAttribute("data-start"));
    }

    [Fact]
    public async Task EventCalendar_MoveIsIgnoredWhenNotEditableOrOutOfBounds()
    {
        CalendarAppointmentMove? moved = null;
        var cut = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.AppointmentMoved, args => moved = args));

        await cut.InvokeAsync(() => cut.Instance.MoveAsync(
            "standup",
            new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 15, 9, 30, 0, TimeSpan.Zero)));
        Assert.Null(moved);

        var bounded = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.Editable, true)
            .Add(calendar => calendar.Min, new DateOnly(2026, 12, 14))
            .Add(calendar => calendar.Max, new DateOnly(2027, 1, 31))
            .Add(calendar => calendar.AppointmentMoved, args => moved = args));

        await bounded.InvokeAsync(() => bounded.Instance.MoveAsync(
            "standup",
            new DateTimeOffset(2026, 12, 13, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 13, 9, 30, 0, TimeSpan.Zero)));
        Assert.Null(moved);
    }

    [Fact]
    public async Task EventCalendar_ResizeRaisesTheCallbackAndUpdatesTheEnd()
    {
        CalendarAppointmentResize? resized = null;
        var cut = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.View, EventCalendarView.Week)
            .Add(calendar => calendar.Editable, true)
            .Add(calendar => calendar.Resizable, true)
            .Add(calendar => calendar.AppointmentResized, args => resized = args));

        await cut.InvokeAsync(() => cut.Instance.ResizeAsync(
            "standup",
            new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero),
            CalendarAppointmentResizeEdge.End));

        Assert.NotNull(resized);
        Assert.Equal(CalendarAppointmentResizeEdge.End, resized!.Edge);
        Assert.Equal(new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero), resized.End);
        var appointment = cut.Find("[data-slot='event-calendar-appointment'][data-id='standup']");
        Assert.Contains("top: 37.5%", appointment.GetAttribute("style"));
        Assert.Contains("2026-12-14T10:00:00", appointment.GetAttribute("data-end"));
    }

    [Fact]
    public async Task EventCalendar_ResizeIsIgnoredWithoutResizable()
    {
        CalendarAppointmentResize? resized = null;
        var cut = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.Editable, true)
            .Add(calendar => calendar.AppointmentResized, args => resized = args));

        await cut.InvokeAsync(() => cut.Instance.ResizeAsync(
            "standup",
            new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero),
            CalendarAppointmentResizeEdge.End));

        Assert.Null(resized);
    }

    [Fact]
    public async Task EventCalendar_JsEntryPointsParseTheIsoInstants()
    {
        CalendarAppointmentMove? moved = null;
        CalendarAppointmentResize? resized = null;
        var cut = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.View, EventCalendarView.Week)
            .Add(calendar => calendar.Editable, true)
            .Add(calendar => calendar.Resizable, true)
            .Add(calendar => calendar.AppointmentMoved, args => moved = args)
            .Add(calendar => calendar.AppointmentResized, args => resized = args));

        await cut.InvokeAsync(() => cut.Instance.OnMoveAsync(
            "standup", "2026-12-15T10:00:00+00:00", "2026-12-15T10:30:00+00:00", false, "week"));
        Assert.NotNull(moved);
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero), moved!.Start);

        await cut.InvokeAsync(() => cut.Instance.OnResizeAsync(
            "standup", "2026-12-15T10:00:00+00:00", "2026-12-15T11:00:00+00:00", "end", "week"));
        Assert.NotNull(resized);
        Assert.Equal(CalendarAppointmentResizeEdge.End, resized!.Edge);
    }

    [Fact]
    public void EventCalendar_AllDayAppointmentsAreFilteredAndLaneCanBeHidden()
    {
        var shown = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.View, EventCalendarView.Week)
            .Add(calendar => calendar.ShowAllDay, true));
        Assert.NotNull(shown.Find("[data-slot='event-calendar-appointment'][data-id='launch']"));
        Assert.Equal(7, shown.FindAll("[data-slot='event-calendar-allday']").Count);

        var hidden = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.View, EventCalendarView.Week)
            .Add(calendar => calendar.ShowAllDay, false));
        Assert.Empty(hidden.FindAll("[data-slot='event-calendar-appointment'][data-id='launch']"));
        Assert.Empty(hidden.FindAll("[data-slot='event-calendar-allday']"));
    }

    [Fact]
    public void EventCalendar_MinAndMaxDisableNavigation()
    {
        DateOnly? changed = null;
        var cut = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.Min, new DateOnly(2026, 12, 14))
            .Add(calendar => calendar.Max, new DateOnly(2027, 1, 31))
            .Add(calendar => calendar.DateChanged, date => changed = date));

        cut.Find("button[aria-label='Previous period']").Click();
        Assert.Null(changed);
        Assert.Equal("December 2026", cut.Find("[data-slot='event-calendar-title']").TextContent.Trim());

        cut.Find("button[aria-label='Next period']").Click();
        Assert.Equal(new DateOnly(2027, 1, 14), changed);
    }

    [Fact]
    public void EventCalendar_EmptyAppointmentsRenderAnEmptyMonth()
    {
        var cut = Render<EventCalendar>(parameters => parameters
            .Add(calendar => calendar.Date, Anchor)
            .Add(calendar => calendar.Appointments, Array.Empty<CalendarAppointment>()));

        Assert.Empty(cut.FindAll("[data-slot='event-calendar-appointment']"));
        Assert.Equal(6, cut.FindAll("[data-slot='event-calendar-grid'] [role='row']").Count);
    }

    [Fact]
    public void EventCalendar_ImportsTheModuleAndSnapshotsTheOptions()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindEventCalendar");

        var cut = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.View, EventCalendarView.Week)
            .Add(calendar => calendar.Editable, true)
            .Add(calendar => calendar.Resizable, true));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindEventCalendar"]));
        Assert.Contains(JSInterop.Invocations["import"], invocation =>
            invocation.Arguments.Count > 0 && Equals(invocation.Arguments[0], ModulePath));

        var bind = Assert.Single(module.Invocations["bindEventCalendar"]);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<EventCalendar>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        var type = options.GetType();
        Assert.Equal("week", type.GetProperty("view")!.GetValue(options));
        Assert.True((bool)type.GetProperty("editable")!.GetValue(options)!);
        Assert.True((bool)type.GetProperty("resizable")!.GetValue(options)!);
        Assert.Equal(15, type.GetProperty("stepMinutes")!.GetValue(options));
    }

    [Fact]
    public void EventCalendar_KeyboardTargetsExposeEditableAppointments()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindEventCalendar");

        var cut = RenderCalendar(parameters => parameters
            .Add(calendar => calendar.View, EventCalendarView.Week)
            .Add(calendar => calendar.Editable, true)
            .Add(calendar => calendar.Resizable, true));

        var appointment = cut.Find("[data-slot='event-calendar-appointment'][data-id='standup']");
        Assert.Equal("true", appointment.GetAttribute("data-editable"));
        Assert.Equal("true", appointment.GetAttribute("data-resizable"));
        Assert.NotNull(appointment.QuerySelector("[data-slot='event-calendar-resize'][data-edge='start']"));
        Assert.NotNull(appointment.QuerySelector("[data-slot='event-calendar-resize'][data-edge='end']"));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindEventCalendar"]));
        var options = Assert.Single(module.Invocations["bindEventCalendar"]).Arguments[2]!;
        Assert.Equal(15, options.GetType().GetProperty("stepMinutes")!.GetValue(options));
        var labels = options.GetType().GetProperty("labels")!.GetValue(options)!;
        Assert.False(string.IsNullOrWhiteSpace(
            (string?)labels.GetType().GetProperty("instructions")!.GetValue(labels)));
    }

    [Fact]
    public async Task EventCalendar_UnbindsOnDispose()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindEventCalendar");
        module.SetupVoid("unbindEventCalendar");

        var cut = RenderCalendar();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindEventCalendar"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindEventCalendar"]);
    }
}
