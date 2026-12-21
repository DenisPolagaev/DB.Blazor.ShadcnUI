using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A data-driven event calendar with month, week, day, agenda and compact year views.
/// </summary>
/// <remarks>
/// <para>
/// The component is modelled on the ReUI <c>event-calendar</c> contract (events, ranges, a view
/// anchor, drag/resize interactions and a data adapter) but renders the shadcn/ui markup and class
/// vocabulary of this library. ReUI's resource and recurrence sub-systems are out of scope; see
/// <see cref="CalendarAppointment"/> for the documented substitution.
/// </para>
/// <para>
/// Drag, resize, drop targets, auto-scroll and keyboard movement live in
/// <c>dp-event-calendar.js</c>. The module performs the whole gesture in the DOM and reports only
/// the final result through <see cref="MoveAsync"/> / <see cref="ResizeAsync"/>, so there is no
/// .NET round-trip per frame.
/// </para>
/// <para>
/// <see cref="Appointments"/> is the local data source. When <see cref="LoadData"/> is supplied the
/// component calls it for the visible range of the current view and renders the returned list
/// instead; the callback is invoked on the first render and then only when the range or the view
/// changes.
/// </para>
/// </remarks>
public partial class EventCalendar : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-event-calendar.js";

    private static readonly EventCalendarView[] ViewOrder =
    [
        EventCalendarView.Month,
        EventCalendarView.Week,
        EventCalendarView.Day,
        EventCalendarView.Agenda,
        EventCalendarView.Year,
        EventCalendarView.YearPlanner,
        EventCalendarView.YearTimeline,
    ];

    private readonly List<CalendarAppointment> _appointments = [];
    private List<CalendarAppointment> _loaded = [];
    private IReadOnlyList<CalendarAppointment>? _appointmentsReference;
    private DateOnly _date = DateOnly.FromDateTime(DateTime.Today);
    private IReadOnlyList<CalendarAppointment>? _dayIndexSource;
    private EventCalendarView _dayIndexView;
    private DateOnly _dayIndexDate;
    private bool _dayIndexShowAllDay;
    private Dictionary<DateOnly, DayAppointments>? _dayIndex;
    private int _dayIndexVersion;
    private int _appointmentsVersion;
    private int _appointmentStyleVersion = -1;
    private readonly Dictionary<string, string> _appointmentStyles = new(StringComparer.Ordinal);
    private DateOnly? _lastDateParameter;
    private EventCalendarView _view = EventCalendarView.Month;
    private EventCalendarView _lastViewParameter;
    private string? _loadedSignature;
    private int _loadVersion;
    private bool _loading;
    private EventCalendarLoadArgs? _lastLoadArgs;
    private IJSObjectReference? _module;
    private DotNetObjectReference<EventCalendar>? _self;
    private ElementReference _root;
    private string? _boundSignature;
    private bool _bound;
    private bool _disposed;
    private EventCalendarView _viewOptionsView;
    private CultureInfo? _viewOptionsCulture;
    private IReadOnlyList<(EventCalendarView View, string Label, bool Active)>? _viewOptionsCache;
    private CultureInfo? _weekdayLabelsCulture;
    private DayOfWeek _weekdayLabelsWeekStart;
    private IReadOnlyList<string>? _weekdayLabelsCache;
    private EventCalendarView _visibleDaysView;
    private DateOnly _visibleDaysDate;
    private DayOfWeek _visibleDaysWeekStart;
    private IReadOnlyList<DateOnly>? _visibleDaysCache;
    private int _yearMonthsYear = int.MinValue;
    private IReadOnlyList<DateOnly>? _yearMonthsCache;
    private DateOnly _monthWeeksDate;
    private EventCalendarView _monthWeeksView;
    private int _monthWeeksVersion = -1;
    private bool _monthWeeksShowAllDay;
    private DayOfWeek _monthWeeksWeekStart;
    private DateOnly _monthWeeksToday;
    private IReadOnlyList<MonthWeek>? _monthWeeksCache;
    private EventCalendarView _agendaDaysView;
    private DateOnly _agendaDaysDate;
    private int _agendaDaysVersion = -1;
    private bool _agendaDaysShowAllDay;
    private IReadOnlyList<AgendaDay>? _agendaDaysCache;
    private int _yearGridsYear = int.MinValue;
    private DayOfWeek _yearGridsWeekStart;
    private IReadOnlyList<YearMonth>? _yearGridsCache;
    private int _yearAppointmentsVersion = -1;
    private bool _yearAppointmentsShowAllDay;
    private EventCalendarView _yearAppointmentsView;
    private int _yearAppointmentsYear = int.MinValue;
    private Dictionary<DateOnly, IReadOnlyList<CalendarAppointment>>? _yearAppointmentsCache;
    private readonly KeyedHandlers<DateOnly, MouseEventArgs> _dateClickHandlers = new();
    private readonly KeyedHandlers<CalendarAppointment, MouseEventArgs> _appointmentClickHandlers = new();
    private readonly KeyedHandlers<EventCalendarView, MouseEventArgs> _viewClickHandlers = new();
    private Func<DateOnly, MouseEventArgs, Task>? _dateClickDelegate;
    private Func<CalendarAppointment, MouseEventArgs, Task>? _appointmentClickDelegate;
    private Func<EventCalendarView, MouseEventArgs, Task>? _viewClickDelegate;

    /// <summary>The JS runtime used by <c>dp-event-calendar.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The local appointments. Ignored when <see cref="LoadData"/> is set.</summary>
    [Parameter]
    public IReadOnlyList<CalendarAppointment> Appointments { get; set; } = [];

    /// <summary>The rendered view; a toolbar click updates it and raises <see cref="ViewChanged"/>.</summary>
    [Parameter]
    public EventCalendarView View { get; set; } = EventCalendarView.Month;

    /// <summary>Raised when the toolbar switches the view.</summary>
    [Parameter]
    public EventCallback<EventCalendarView> ViewChanged { get; set; }

    /// <summary>The anchor date (the visible month, the week containing it or the day itself).</summary>
    [Parameter]
    public DateOnly? Date { get; set; }

    /// <summary>Raised when navigation or a day click changes the anchor date.</summary>
    [Parameter]
    public EventCallback<DateOnly> DateChanged { get; set; }

    /// <summary>The earliest navigable/visible day; navigation outside the bound is ignored.</summary>
    [Parameter]
    public DateOnly? Min { get; set; }

    /// <summary>The latest navigable/visible day; navigation outside the bound is ignored.</summary>
    [Parameter]
    public DateOnly? Max { get; set; }

    /// <summary>Enables dragging appointments to another day or time.</summary>
    [Parameter]
    public bool Editable { get; set; }

    /// <summary>Enables resizing the start/end edge of a timed appointment in the week/day views.</summary>
    [Parameter]
    public bool Resizable { get; set; }

    /// <summary>Renders all-day appointments in the all-day lane and the month grid.</summary>
    [Parameter]
    public bool ShowAllDay { get; set; } = true;

    /// <summary>Accessible name of the calendar; <c>Event calendar</c> by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Loads the appointments for the visible range. The callback receives an inclusive start, an
    /// exclusive end and the current view. When set, it replaces <see cref="Appointments"/>.
    /// </summary>
    [Parameter]
    public Func<EventCalendarLoadArgs, Task<IReadOnlyList<CalendarAppointment>>>? LoadData { get; set; }

    /// <summary>Raised when an appointment chip is clicked.</summary>
    [Parameter]
    public EventCallback<CalendarAppointment> AppointmentClicked { get; set; }

    /// <summary>
    /// Replaces the text of every appointment chip with custom content. The surrounding button,
    /// its data attributes and the resize handles stay in place, so clicking, dragging and resizing
    /// keep working; the default chip text renders when this is <c>null</c>.
    /// </summary>
    [Parameter]
    public RenderFragment<CalendarAppointment>? AppointmentTemplate { get; set; }

    /// <summary>
    /// Replaces the built-in header text of the visible date headers (the toolbar title, week/day
    /// day headers, agenda day headings and the year month labels). The default markup renders
    /// when this is <c>null</c>.
    /// </summary>
    [Parameter]
    public RenderFragment<EventCalendarHeaderContext>? HeaderTemplate { get; set; }

    /// <summary>Raised after a drag or keyboard move and before the consumer persists it.</summary>
    [Parameter]
    public EventCallback<CalendarAppointmentMove> AppointmentMoved { get; set; }

    /// <summary>Raised after a resize and before the consumer persists it.</summary>
    [Parameter]
    public EventCallback<CalendarAppointmentResize> AppointmentResized { get; set; }

    /// <summary>Raised when a day is clicked (month, year, year planner and year timeline views).</summary>
    [Parameter]
    public EventCallback<DateOnly> DateClicked { get; set; }

    /// <summary>The culture used for month, weekday and time formatting; the localizer culture by default.</summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>First day of the week; the culture's setting by default.</summary>
    [Parameter]
    public DayOfWeek? WeekStartsOn { get; set; }

    /// <summary>The view the component currently renders (after a toolbar click or a parent update).</summary>
    public EventCalendarView CurrentView => _view;

    /// <summary>The anchor date the component currently renders.</summary>
    public DateOnly CurrentDate => _date;

    /// <summary>The appointments the current view renders (loaded data in server mode).</summary>
    public IReadOnlyList<CalendarAppointment> CurrentAppointments => LoadData is null ? _appointments : _loaded;

    /// <summary>The arguments of the last <see cref="LoadData"/> call, or <c>null</c>.</summary>
    public EventCalendarLoadArgs? LastLoadArgs => _lastLoadArgs;

    /// <summary>True while an asynchronous <see cref="LoadData"/> call is in flight.</summary>
    public bool IsLoading => _loading;

    /// <inheritdoc />
    protected override string SlotName => "event-calendar";

    private string EffectiveAriaLabel => AriaLabel ?? "Event calendar";

    private IReadOnlyList<(EventCalendarView View, string Label, bool Active)> ViewOptions
    {
        get
        {
            var culture = ShadcnLocalizer.CurrentCulture;
            if (_viewOptionsCache is not null
                && _viewOptionsView == _view
                && ReferenceEquals(_viewOptionsCulture, culture))
            {
                return _viewOptionsCache;
            }

            _viewOptionsView = _view;
            _viewOptionsCulture = culture;
            _viewOptionsCache = ViewOrder.Select(view => (view, view.ToLabel(), view == _view)).ToArray();
            return _viewOptionsCache;
        }
    }

    private CultureInfo EffectiveCulture => Culture ?? ShadcnLocalizer.CurrentCulture;

    private DayOfWeek EffectiveWeekStartsOn =>
        WeekStartsOn ?? EffectiveCulture.DateTimeFormat.FirstDayOfWeek;

    private DateOnly AnchorMonth => new(_date.Year, _date.Month, 1);

    private DateOnly MonthGridStart => AnchorMonth.AddDays(-WeekOffset(AnchorMonth));

    private DateOnly MonthGridEnd => MonthGridStart.AddDays(MonthWeekCount * 7);

    /// <summary>The first visible day of the current view (inclusive).</summary>
    public DateOnly RangeStart => _view switch
    {
        EventCalendarView.Week => _date.AddDays(-WeekOffset(_date)),
        EventCalendarView.Day => _date,
        EventCalendarView.Year or EventCalendarView.YearPlanner or EventCalendarView.YearTimeline =>
            new DateOnly(_date.Year, 1, 1),
        _ => MonthGridStart,
    };

    /// <summary>The day after the last visible day of the current view (exclusive).</summary>
    public DateOnly RangeEnd => _view switch
    {
        EventCalendarView.Week => _date.AddDays(-WeekOffset(_date)).AddDays(7),
        EventCalendarView.Day => _date.AddDays(1),
        EventCalendarView.Year or EventCalendarView.YearPlanner or EventCalendarView.YearTimeline =>
            new DateOnly(_date.Year, 1, 1).AddYears(1),
        _ => MonthGridEnd,
    };

    private string? Classes => MergeClass("cn-event-calendar flex w-full flex-col gap-2");

    private string ViewButtonClasses(bool active) => Cx(
        "cn-event-calendar-view rounded-md border border-border px-2 py-1 text-xs transition-colors",
        active ? "bg-primary text-primary-foreground" : "bg-background text-foreground")!;

    private string DayClasses(MonthDay day) => Cx(
        "cn-event-calendar-day border-e border-b border-border p-1 align-top",
        day.Outside ? "opacity-60" : null,
        day.Today ? "bg-accent" : null)!;

    private DateOnly YearDayDate(YearMonth month, int day) => new(month.First.Year, month.First.Month, day);

    private int YearDayCount(YearMonth month, int day) => DayAppointmentCount(YearDayDate(month, day));

    private string ToolbarClasses =>
        "cn-event-calendar-toolbar flex flex-wrap items-center justify-between gap-2 border border-border bg-background p-2";

    private string GridClasses =>
        "cn-event-calendar-grid overflow-hidden rounded-md border border-border bg-background";

    private string? CalendarTitle => _view switch
    {
        EventCalendarView.Week => WeekTitle,
        EventCalendarView.Day => _date.ToString("dddd, d MMMM yyyy", EffectiveCulture),
        EventCalendarView.Year or EventCalendarView.YearPlanner or EventCalendarView.YearTimeline =>
            _date.ToString("yyyy", EffectiveCulture),
        EventCalendarView.Agenda => _date.ToString("MMMM yyyy", EffectiveCulture),
        _ => _date.ToString("MMMM yyyy", EffectiveCulture),
    };

    private string WeekTitle
    {
        get
        {
            var start = _date.AddDays(-WeekOffset(_date));
            var end = start.AddDays(6);
            return start.Month == end.Month
                ? $"{start.Day.ToString(EffectiveCulture)}–{end.ToString("d MMMM yyyy", EffectiveCulture)}"
                : $"{start.ToString("d MMM", EffectiveCulture)} – {end.ToString("d MMM yyyy", EffectiveCulture)}";
        }
    }

    private int MonthWeekCount
    {
        get
        {
            var days = DateTime.DaysInMonth(AnchorMonth.Year, AnchorMonth.Month);
            return (WeekOffset(AnchorMonth) + days + 6) / 7;
        }
    }

    private IReadOnlyList<string> WeekdayLabels
    {
        get
        {
            var culture = EffectiveCulture;
            var weekStart = EffectiveWeekStartsOn;
            if (_weekdayLabelsCache is not null
                && ReferenceEquals(_weekdayLabelsCulture, culture)
                && _weekdayLabelsWeekStart == weekStart)
            {
                return _weekdayLabelsCache;
            }

            _weekdayLabelsCulture = culture;
            _weekdayLabelsWeekStart = weekStart;
            var names = culture.DateTimeFormat.AbbreviatedDayNames;
            var labels = new string[7];
            for (var index = 0; index < 7; index++)
            {
                var weekday = (DayOfWeek)(((int)weekStart + index) % 7);
                labels[index] = names[(int)weekday];
            }

            _weekdayLabelsCache = labels;
            return labels;
        }
    }

    private IReadOnlyList<DateOnly> VisibleDays
    {
        get
        {
            var weekStart = EffectiveWeekStartsOn;
            if (_visibleDaysCache is not null
                && _visibleDaysView == _view
                && _visibleDaysDate == _date
                && _visibleDaysWeekStart == weekStart)
            {
                return _visibleDaysCache;
            }

            _visibleDaysView = _view;
            _visibleDaysDate = _date;
            _visibleDaysWeekStart = weekStart;
            if (_view == EventCalendarView.Day)
            {
                _visibleDaysCache = [_date];
                return _visibleDaysCache;
            }

            var start = _date.AddDays(-WeekOffset(_date));
            var days = new DateOnly[7];
            for (var index = 0; index < 7; index++)
            {
                days[index] = start.AddDays(index);
            }

            _visibleDaysCache = days;
            return days;
        }
    }

    private IReadOnlyList<DateOnly> YearMonths
    {
        get
        {
            if (_yearMonthsCache is not null && _yearMonthsYear == _date.Year)
            {
                return _yearMonthsCache;
            }

            _yearMonthsYear = _date.Year;
            var months = new DateOnly[12];
            for (var month = 0; month < 12; month++)
            {
                months[month] = new DateOnly(_date.Year, month + 1, 1);
            }

            _yearMonthsCache = months;
            return months;
        }
    }

    private IReadOnlyList<MonthWeek> MonthWeeks
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var weekStart = EffectiveWeekStartsOn;
            if (_monthWeeksCache is not null
                && _monthWeeksDate == _date
                && _monthWeeksView == _view
                && _monthWeeksVersion == _appointmentsVersion
                && _monthWeeksShowAllDay == ShowAllDay
                && _monthWeeksWeekStart == weekStart
                && _monthWeeksToday == today)
            {
                return _monthWeeksCache;
            }

            _monthWeeksDate = _date;
            _monthWeeksView = _view;
            _monthWeeksVersion = _appointmentsVersion;
            _monthWeeksShowAllDay = ShowAllDay;
            _monthWeeksWeekStart = weekStart;
            _monthWeeksToday = today;

            var weeks = new List<MonthWeek>(MonthWeekCount);
            var day = MonthGridStart;
            for (var week = 0; week < MonthWeekCount; week++)
            {
                var days = new List<MonthDay>(7);
                for (var index = 0; index < 7; index++)
                {
                    var date = day.AddDays(index);
                    var visible = SortedAppointments(date);
                    days.Add(new MonthDay(
                        date,
                        date.Month != AnchorMonth.Month || date.Year != AnchorMonth.Year,
                        date == today,
                        visible.Take(3).ToArray(),
                        Math.Max(0, visible.Count - 3)));
                }

                weeks.Add(new MonthWeek(day, days));
                day = day.AddDays(7);
            }

            _monthWeeksCache = weeks;
            return weeks;
        }
    }

    private IReadOnlyList<AgendaDay> AgendaDays
    {
        get
        {
            if (_agendaDaysCache is not null
                && _agendaDaysView == _view
                && _agendaDaysDate == _date
                && _agendaDaysVersion == _appointmentsVersion
                && _agendaDaysShowAllDay == ShowAllDay)
            {
                return _agendaDaysCache;
            }

            _agendaDaysView = _view;
            _agendaDaysDate = _date;
            _agendaDaysVersion = _appointmentsVersion;
            _agendaDaysShowAllDay = ShowAllDay;

            var days = new List<AgendaDay>();
            var end = RangeEnd;
            var day = _date;
            if (_view == EventCalendarView.Agenda)
            {
                day = AnchorMonth;
                end = AnchorMonth.AddMonths(1);
            }

            for (var date = day; date < end; date = date.AddDays(1))
            {
                var visible = SortedAppointments(date);
                if (visible.Count > 0)
                {
                    days.Add(new AgendaDay(date, visible));
                }
            }

            _agendaDaysCache = days;
            return days;
        }
    }

    private bool CanGoPrevious => InBounds(StepDate(-1));

    private bool CanGoNext => InBounds(StepDate(1));

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _appointmentsReference = Appointments;
        _appointments.AddRange(Appointments);
        _appointmentsVersion++;
        _date = Date ?? DateOnly.FromDateTime(DateTime.Today);
        _view = View;
        _lastDateParameter = Date;
        _lastViewParameter = View;
    }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (!ReferenceEquals(Appointments, _appointmentsReference))
        {
            _appointmentsReference = Appointments;
            _appointments.Clear();
            _appointments.AddRange(Appointments);
            _appointmentsVersion++;
            _appointmentClickHandlers.Clear();
        }

        if (Date != _lastDateParameter)
        {
            _lastDateParameter = Date;
            if (Date is { } date)
            {
                _date = date;
            }
        }

        if (View != _lastViewParameter)
        {
            _lastViewParameter = View;
            _view = View;
        }

        await EnsureLoadedAsync();
    }

    /// <summary>Switches the view, raises <see cref="ViewChanged"/> and reloads server data.</summary>
    /// <param name="view">The view to show.</param>
    public async Task SetViewAsync(EventCalendarView view)
    {
        if (_disposed || _view == view)
        {
            return;
        }

        _view = view;
        await ViewChanged.InvokeAsync(view);
        await EnsureLoadedAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Moves the anchor date, raises <see cref="DateChanged"/> and reloads server data.</summary>
    /// <param name="date">The new anchor date; ignored outside <see cref="Min"/>/<see cref="Max"/>.</param>
    public async Task SetDateAsync(DateOnly date)
    {
        if (_disposed || !InBounds(date) || _date == date)
        {
            return;
        }

        _date = date;
        await DateChanged.InvokeAsync(date);
        await EnsureLoadedAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Steps the anchor by one view period and raises <see cref="DateChanged"/>.</summary>
    /// <param name="direction"><c>-1</c> for the previous period, <c>1</c> for the next one.</param>
    public async Task NavigateAsync(int direction)
    {
        if (_disposed || direction == 0)
        {
            return;
        }

        var target = StepDate(Math.Sign(direction));
        if (!InBounds(target))
        {
            return;
        }

        _date = target;
        await DateChanged.InvokeAsync(target);
        await EnsureLoadedAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Jumps to today (or the nearest day inside <see cref="Min"/>/<see cref="Max"/>).</summary>
    public async Task GoToTodayAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (Min is { } min && today < min)
        {
            today = min;
        }

        if (Max is { } max && today > max)
        {
            today = max;
        }

        await SetDateAsync(today);
    }

    /// <summary>Moves an appointment and raises <see cref="AppointmentMoved"/>.</summary>
    /// <param name="id">The appointment identifier.</param>
    /// <param name="start">The proposed start.</param>
    /// <param name="end">The proposed end (exclusive).</param>
    /// <param name="allDay">Whether the moved appointment is all-day.</param>
    /// <param name="view">The view the gesture came from; the current view by default.</param>
    public async Task MoveAsync(
        string id,
        DateTimeOffset start,
        DateTimeOffset end,
        bool allDay = false,
        EventCalendarView? view = null)
    {
        if (_disposed || !Editable)
        {
            return;
        }

        var appointment = FindAppointment(id);
        if (appointment is null || appointment.Editable == false)
        {
            return;
        }

        if (allDay)
        {
            start = StartOfDay(start);
            end = StartOfDay(end);
            if (end <= start)
            {
                end = start.AddDays(1);
            }
        }
        else if (end <= start)
        {
            end = start.AddMinutes(30);
        }

        if (!InBounds(DateOnly.FromDateTime(start.DateTime))
            || !InBounds(DateOnly.FromDateTime(end.DateTime.AddTicks(-1))))
        {
            return;
        }

        var updated = Copy(appointment, start, end, allDay);
        Replace(appointment, updated);

        await AppointmentMoved.InvokeAsync(new CalendarAppointmentMove(
            appointment,
            appointment.Start,
            appointment.EffectiveEnd,
            start,
            end,
            allDay,
            view ?? _view));
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Resizes an appointment edge and raises <see cref="AppointmentResized"/>.</summary>
    /// <param name="id">The appointment identifier.</param>
    /// <param name="start">The proposed start.</param>
    /// <param name="end">The proposed end (exclusive).</param>
    /// <param name="edge">The edge that was dragged.</param>
    /// <param name="view">The view the gesture came from; the current view by default.</param>
    public async Task ResizeAsync(
        string id,
        DateTimeOffset start,
        DateTimeOffset end,
        CalendarAppointmentResizeEdge edge,
        EventCalendarView? view = null)
    {
        if (_disposed || !Editable || !Resizable)
        {
            return;
        }

        var appointment = FindAppointment(id);
        if (appointment is null || appointment.Editable == false)
        {
            return;
        }

        if (appointment.AllDay)
        {
            start = StartOfDay(start);
            end = StartOfDay(end);
            if (end <= start)
            {
                return;
            }
        }
        else if (end <= start)
        {
            return;
        }

        if (!InBounds(DateOnly.FromDateTime(start.DateTime))
            || !InBounds(DateOnly.FromDateTime(end.DateTime.AddTicks(-1))))
        {
            return;
        }

        var updated = Copy(appointment, start, end, appointment.AllDay);
        Replace(appointment, updated);

        await AppointmentResized.InvokeAsync(new CalendarAppointmentResize(
            appointment,
            edge,
            appointment.Start,
            appointment.EffectiveEnd,
            start,
            end,
            view ?? _view));
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The JS entry point: <c>invokeMethodAsync("OnMoveAsync", id, start, end, allDay, view)</c>.</summary>
    /// <param name="id">The appointment identifier.</param>
    /// <param name="start">The ISO-8601 proposed start.</param>
    /// <param name="end">The ISO-8601 proposed end.</param>
    /// <param name="allDay">Whether the appointment is all-day.</param>
    /// <param name="view">The <c>data-view</c> value of the gesture.</param>
    [JSInvokable]
    public async Task OnMoveAsync(string id, string start, string end, bool allDay, string view)
    {
        if (TryParseInstant(start, out var from) && TryParseInstant(end, out var to))
        {
            await MoveAsync(id, from, to, allDay, ParseView(view));
        }
    }

    /// <summary>The JS entry point: <c>invokeMethodAsync("OnResizeAsync", id, start, end, edge, view)</c>.</summary>
    /// <param name="id">The appointment identifier.</param>
    /// <param name="start">The ISO-8601 proposed start.</param>
    /// <param name="end">The ISO-8601 proposed end.</param>
    /// <param name="edge"><c>start</c> or <c>end</c>.</param>
    /// <param name="view">The <c>data-view</c> value of the gesture.</param>
    [JSInvokable]
    public async Task OnResizeAsync(string id, string start, string end, string edge, string view)
    {
        if (TryParseInstant(start, out var from) && TryParseInstant(end, out var to))
        {
            await ResizeAsync(
                id,
                from,
                to,
                string.Equals(edge, "start", StringComparison.Ordinal)
                    ? CalendarAppointmentResizeEdge.Start
                    : CalendarAppointmentResizeEdge.End,
                ParseView(view));
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        var signature = BuildSignature();
        if (_bound && string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            _bound = true;
            _boundSignature = signature;
            await ShadcnJs.InvokeVoidAsync(_module, "bindEventCalendar", _root, _self, new
            {
                view = _view.ToDataValue(),
                editable = Editable,
                resizable = Resizable,
                showAllDay = ShowAllDay,
                stepMinutes = 15,
                scrollHour = Math.Clamp(DateTime.Now.Hour - 1, 0, 23),
                labels = new
                {
                    moved = "Moved {0}",
                    resized = "Resized {0}",
                    cancelled = "Change cancelled",
                    instructions =
                        "Use Alt with the arrow keys to move the appointment and Shift with the " +
                        "arrow keys to resize it. Press Escape to cancel.",
                },
            });
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "unbindEventCalendar", _root);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        _self?.Dispose();
        GC.SuppressFinalize(this);
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;

    private async Task EnsureLoadedAsync()
    {
        if (LoadData is null || _disposed)
        {
            return;
        }

        var args = new EventCalendarLoadArgs(RangeStart, RangeEnd, _view);
        var signature = string.Create(
            CultureInfo.InvariantCulture,
            $"{args.RangeStart:yyyyMMdd}|{args.RangeEnd:yyyyMMdd}|{args.View.ToDataValue()}");
        if (string.Equals(signature, _loadedSignature, StringComparison.Ordinal))
        {
            return;
        }

        _loadedSignature = signature;
        _lastLoadArgs = args;
        var version = ++_loadVersion;
        _loading = true;

        try
        {
            var loaded = await LoadData(args);
            if (_disposed || version != _loadVersion)
            {
                return;
            }

            _loaded = loaded?.ToList() ?? [];
            _appointmentsVersion++;
            _appointmentClickHandlers.Clear();
        }
        finally
        {
            if (version == _loadVersion)
            {
                _loading = false;
                StateHasChanged();
            }
        }
    }

    private string BuildSignature()
    {
        var builder = new StringBuilder(64 + (CurrentAppointments.Count * 32));
        builder.Append(_view.ToDataValue())
            .Append('|')
            .Append(_date.ToString("yyyyMMdd", CultureInfo.InvariantCulture))
            .Append(Editable ? "|1" : "|0")
            .Append(Resizable ? "1" : "0")
            .Append(ShowAllDay ? "1" : "0")
            .Append(Min?.ToString("yyyyMMdd", CultureInfo.InvariantCulture) ?? "-")
            .Append('|')
            .Append(Max?.ToString("yyyyMMdd", CultureInfo.InvariantCulture) ?? "-");

        foreach (var appointment in CurrentAppointments)
        {
            builder.Append('|')
                .Append(appointment.Id)
                .Append(':')
                .Append(appointment.Start.UtcTicks)
                .Append(':')
                .Append(appointment.EffectiveEnd.UtcTicks)
                .Append(appointment.AllDay ? ":1" : ":0");
        }

        return builder.ToString();
    }

    private CalendarAppointment? FindAppointment(string id)
    {
        foreach (var appointment in CurrentAppointments)
        {
            if (string.Equals(appointment.Id, id, StringComparison.Ordinal))
            {
                return appointment;
            }
        }

        return null;
    }

    private void Replace(CalendarAppointment original, CalendarAppointment updated)
    {
        var list = LoadData is null ? _appointments : _loaded;
        var index = list.IndexOf(original);
        if (index >= 0)
        {
            list[index] = updated;
            _appointmentsVersion++;
            _appointmentClickHandlers.Clear();
        }
    }

    private static CalendarAppointment Copy(
        CalendarAppointment source,
        DateTimeOffset start,
        DateTimeOffset end,
        bool allDay) => new()
    {
        Id = source.Id,
        Title = source.Title,
        Start = start,
        End = end,
        AllDay = allDay,
        Color = source.Color,
        Category = source.Category,
        Description = source.Description,
        ResourceId = source.ResourceId,
        Editable = source.Editable,
        Data = source.Data,
    };

    private static DateTimeOffset StartOfDay(DateTimeOffset instant) =>
        new(instant.Date, instant.Offset);

    private static bool TryParseInstant(string? value, out DateTimeOffset instant) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out instant);

    private static EventCalendarView ParseView(string? value) => value switch
    {
        "week" => EventCalendarView.Week,
        "day" => EventCalendarView.Day,
        "agenda" => EventCalendarView.Agenda,
        "year" => EventCalendarView.Year,
        "year-planner" => EventCalendarView.YearPlanner,
        "year-timeline" => EventCalendarView.YearTimeline,
        _ => EventCalendarView.Month,
    };

    private DateOnly StepDate(int direction) => _view switch
    {
        EventCalendarView.Week => _date.AddDays(7 * direction),
        EventCalendarView.Day => _date.AddDays(direction),
        EventCalendarView.Year or EventCalendarView.YearPlanner or EventCalendarView.YearTimeline =>
            _date.AddYears(direction),
        _ => _date.AddMonths(direction),
    };

    private bool InBounds(DateOnly date) =>
        (Min is not { } min || date >= min) && (Max is not { } max || date <= max);

    private int WeekOffset(DateOnly date) =>
        ((int)date.DayOfWeek - (int)EffectiveWeekStartsOn + 7) % 7;

    /// <summary>
    /// The appointments visible in the current range, bucketed by day once per data/view change.
    /// The month view used to scan every appointment for each of its 42 days on every render.
    /// </summary>
    private IReadOnlyList<CalendarAppointment> SortedAppointments(DateOnly day) =>
        DayIndex().TryGetValue(day, out var bucket) ? bucket.Sorted : Array.Empty<CalendarAppointment>();

    private Dictionary<DateOnly, DayAppointments> DayIndex()
    {
        var source = CurrentAppointments;
        if (_dayIndex is not null
            && ReferenceEquals(_dayIndexSource, source)
            && _dayIndexView == _view
            && _dayIndexDate == _date
            && _dayIndexShowAllDay == ShowAllDay
            && _dayIndexVersion == _appointmentsVersion)
        {
            return _dayIndex;
        }

        _dayIndexSource = source;
        _dayIndexView = _view;
        _dayIndexDate = _date;
        _dayIndexShowAllDay = ShowAllDay;
        _dayIndexVersion = _appointmentsVersion;

        var first = RangeStart;
        var lastInclusive = RangeEnd.AddDays(-1);
        var buckets = new Dictionary<DateOnly, List<CalendarAppointment>>();
        foreach (var appointment in source)
        {
            if (!ShowAllDay && appointment.AllDay)
            {
                continue;
            }

            var start = DateOnly.FromDateTime(appointment.Start.DateTime);
            var end = DateOnly.FromDateTime(appointment.EffectiveEnd.DateTime);
            if (appointment.EffectiveEnd.TimeOfDay == TimeSpan.Zero && end > start)
            {
                end = end.AddDays(-1);
            }

            if (end < first || start > lastInclusive)
            {
                continue;
            }

            var from = start < first ? first : start;
            var to = end > lastInclusive ? lastInclusive : end;
            for (var day = from; day <= to; day = day.AddDays(1))
            {
                if (!buckets.TryGetValue(day, out var list))
                {
                    list = [];
                    buckets.Add(day, list);
                }

                list.Add(appointment);
            }
        }

        var index = new Dictionary<DateOnly, DayAppointments>(buckets.Count);
        foreach (var entry in buckets)
        {
            var list = entry.Value;
            list.Sort(static (left, right) =>
            {
                var byAllDay = (left.AllDay ? 0 : 1).CompareTo(right.AllDay ? 0 : 1);
                return byAllDay != 0 ? byAllDay : left.Start.CompareTo(right.Start);
            });

            var allDay = new List<CalendarAppointment>();
            var timed = new List<CalendarAppointment>();
            foreach (var appointment in list)
            {
                (appointment.AllDay ? allDay : timed).Add(appointment);
            }

            index[entry.Key] = new DayAppointments([.. list], [.. allDay], [.. timed]);
        }

        _dayIndex = index;
        return index;
    }

    private IEnumerable<CalendarAppointment> AllDayAppointments(DateOnly day)
    {
        if (!ShowAllDay || !DayIndex().TryGetValue(day, out var bucket))
        {
            return [];
        }

        return bucket.AllDay;
    }

    private IEnumerable<CalendarAppointment> TimedAppointments(DateOnly day) =>
        DayIndex().TryGetValue(day, out var bucket) ? bucket.Timed : Array.Empty<CalendarAppointment>();

    private IEnumerable<Placement> Placements(DateOnly day)
    {
        foreach (var appointment in TimedAppointments(day))
        {
            var startMinute = appointment.Start.Date == day.ToDateTime(TimeOnly.MinValue).Date
                ? (appointment.Start.Hour * 60) + appointment.Start.Minute
                : 0;
            var endMinute = appointment.EffectiveEnd.Date == day.ToDateTime(TimeOnly.MinValue).Date
                ? (appointment.EffectiveEnd.Hour * 60) + appointment.EffectiveEnd.Minute
                : 1440;
            endMinute = Math.Clamp(endMinute, startMinute + 15, 1440);
            startMinute = Math.Clamp(startMinute, 0, 1425);

            var top = startMinute / 1440d * 100d;
            var height = Math.Max(1.5, (endMinute - startMinute) / 1440d * 100d);
            yield return new Placement(appointment, top, height);
        }
    }

    private IReadOnlyList<YearMonth> YearDayGrids
    {
        get
        {
            var weekStart = EffectiveWeekStartsOn;
            if (_yearGridsCache is not null
                && _yearGridsYear == _date.Year
                && _yearGridsWeekStart == weekStart)
            {
                return _yearGridsCache;
            }

            _yearGridsYear = _date.Year;
            _yearGridsWeekStart = weekStart;
            _yearGridsCache = YearMonths.Select(first => new YearMonth(
                first,
                DateTime.DaysInMonth(first.Year, first.Month),
                WeekOffset(first))).ToArray();
            return _yearGridsCache;
        }
    }

    private IEnumerable<CalendarAppointment> YearAppointments(DateOnly month)
    {
        if (_yearAppointmentsCache is null
            || _yearAppointmentsVersion != _appointmentsVersion
            || _yearAppointmentsShowAllDay != ShowAllDay
            || _yearAppointmentsView != _view
            || _yearAppointmentsYear != _date.Year)
        {
            _yearAppointmentsVersion = _appointmentsVersion;
            _yearAppointmentsShowAllDay = ShowAllDay;
            _yearAppointmentsView = _view;
            _yearAppointmentsYear = _date.Year;
            _yearAppointmentsCache = new Dictionary<DateOnly, IReadOnlyList<CalendarAppointment>>();
        }

        var monthFirst = new DateOnly(month.Year, month.Month, 1);
        if (_yearAppointmentsCache.TryGetValue(monthFirst, out var cached))
        {
            return cached;
        }

        var index = DayIndex();
        var first = monthFirst;
        var end = first.AddMonths(1);
        var seen = new HashSet<CalendarAppointment>();
        var result = new List<CalendarAppointment>();
        for (var day = first; day < end; day = day.AddDays(1))
        {
            if (!index.TryGetValue(day, out var bucket))
            {
                continue;
            }

            foreach (var appointment in bucket.Sorted)
            {
                if (seen.Add(appointment))
                {
                    result.Add(appointment);
                }
            }
        }

        result.Sort(static (left, right) => left.Start.CompareTo(right.Start));
        _yearAppointmentsCache[monthFirst] = result;
        return result;
    }

    private string AppointmentClasses(CalendarAppointment appointment, bool timed) => Cx(
        "cn-event-calendar-appointment w-full truncate rounded-sm border border-border bg-background px-2 py-1 text-left text-xs text-foreground",
        timed ? "absolute z-10" : null,
        IsAppointmentEditable(appointment) ? "cursor-pointer" : "cursor-default")!;

    private string AppointmentStyle(CalendarAppointment appointment, Placement? placement = null)
    {
        if (_appointmentStyleVersion != _appointmentsVersion)
        {
            _appointmentStyles.Clear();
            _appointmentStyleVersion = _appointmentsVersion;
        }

        var key = string.Create(
            CultureInfo.InvariantCulture,
            $"{appointment.Id}|{appointment.Color}|{placement?.Top}|{placement?.Height}");
        if (_appointmentStyles.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var declarations = new List<string>(3);
        if (!string.IsNullOrWhiteSpace(appointment.Color))
        {
            declarations.Add($"border-inline-start: 3px solid {appointment.Color}");
        }

        if (placement is not null)
        {
            declarations.Add($"top: {placement.Top.ToString("0.###", CultureInfo.InvariantCulture)}%");
            declarations.Add($"height: {placement.Height.ToString("0.###", CultureInfo.InvariantCulture)}%");
            declarations.Add("inset-inline: 2px");
        }

        var style = string.Join("; ", declarations);
        _appointmentStyles[key] = style;
        return style;
    }

    private string AppointmentLabel(CalendarAppointment appointment)
    {
        var time = appointment.AllDay
            ? "All day"
            : appointment.Start.ToString("HH:mm", CultureInfo.InvariantCulture)
              + "–"
              + appointment.EffectiveEnd.ToString("HH:mm", CultureInfo.InvariantCulture);
        return $"{time}: {appointment.Title}";
    }

    private string ChipText(CalendarAppointment appointment) =>
        appointment.AllDay
            ? appointment.Title
            : $"{appointment.Start.ToString("HH:mm", CultureInfo.InvariantCulture)} {appointment.Title}";

    private bool IsAppointmentEditable(CalendarAppointment appointment) =>
        Editable && appointment.Editable != false;

    private bool IsAppointmentResizable(CalendarAppointment appointment) =>
        Editable && Resizable && appointment.Editable != false;

    private string Iso(DateTimeOffset instant) => instant.ToString("O", CultureInfo.InvariantCulture);

    private string DateIso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private string DayNumber(DateOnly date) => date.Day.ToString(EffectiveCulture);

    private string MonthName(DateOnly date) => date.ToString("MMMM", EffectiveCulture);

    private string ShortMonthName(DateOnly date) => date.ToString("MMM", EffectiveCulture);

    private string WeekdayName(DateOnly date) => date.ToString("ddd", EffectiveCulture);

    private string TimeLabel(DateTimeOffset instant) =>
        instant.ToString("HH:mm", CultureInfo.InvariantCulture);

    private EventCallback<MouseEventArgs>? _previousClick;
    private EventCallback<MouseEventArgs>? _todayClick;
    private EventCallback<MouseEventArgs>? _nextClick;

    private EventCallback<MouseEventArgs> PreviousClick =>
        _previousClick ??= EventCallback.Factory.Create<MouseEventArgs>(this, _ => NavigateAsync(-1));

    private EventCallback<MouseEventArgs> TodayClick =>
        _todayClick ??= EventCallback.Factory.Create<MouseEventArgs>(this, _ => GoToTodayAsync());

    private EventCallback<MouseEventArgs> NextClick =>
        _nextClick ??= EventCallback.Factory.Create<MouseEventArgs>(this, _ => NavigateAsync(1));

    private Func<MouseEventArgs, Task> DateClickHandler(DateOnly date) =>
        _dateClickHandlers.ForAsync(date, _dateClickDelegate ??= SelectDateHandlerAsync);

    private Task SelectDateHandlerAsync(DateOnly date, MouseEventArgs args) => SelectDateAsync(date);

    private Func<MouseEventArgs, Task> AppointmentClickHandler(CalendarAppointment appointment) =>
        _appointmentClickHandlers.ForAsync(
            appointment,
            _appointmentClickDelegate ??= ClickAppointmentHandlerAsync);

    private Task ClickAppointmentHandlerAsync(CalendarAppointment appointment, MouseEventArgs args) =>
        ClickAppointmentAsync(appointment);

    private Func<MouseEventArgs, Task> ViewClickHandler(EventCalendarView view) =>
        _viewClickHandlers.ForAsync(view, _viewClickDelegate ??= SetViewHandlerAsync);

    private Task SetViewHandlerAsync(EventCalendarView view, MouseEventArgs args) => SetViewAsync(view);

    private async Task SelectDateAsync(DateOnly date)
    {
        if (!InBounds(date))
        {
            return;
        }

        await SetDateAsync(date);
        await DateClicked.InvokeAsync(date);
    }

    private async Task ClickAppointmentAsync(CalendarAppointment appointment)
    {
        await AppointmentClicked.InvokeAsync(appointment);
    }

    private int DayAppointmentCount(DateOnly date) => SortedAppointments(date).Count;

    private string YearBarStyle(CalendarAppointment appointment, DateOnly month)
    {
        var days = DateTime.DaysInMonth(month.Year, month.Month);
        var monthStart = new DateOnly(month.Year, month.Month, 1);
        var monthEnd = monthStart.AddDays(days - 1);
        var start = DateOnly.FromDateTime(appointment.Start.DateTime);
        var end = DateOnly.FromDateTime(appointment.EffectiveEnd.DateTime);
        if (end < start)
        {
            end = start;
        }

        var first = start < monthStart ? monthStart : start;
        var last = end > monthEnd ? monthEnd : end;
        var left = (first.Day - 1) / (double)days * 100d;
        var width = Math.Max(2d, ((last.Day - first.Day + 1) / (double)days) * 100d);
        return $"left: {left.ToString("0.###", CultureInfo.InvariantCulture)}%; width: {width.ToString("0.###", CultureInfo.InvariantCulture)}%";
    }

    private sealed record MonthWeek(DateOnly Start, IReadOnlyList<MonthDay> Days);

    private sealed record MonthDay(
        DateOnly Date,
        bool Outside,
        bool Today,
        IReadOnlyList<CalendarAppointment> Appointments,
        int More);

    private sealed record Placement(CalendarAppointment Appointment, double Top, double Height);

    private sealed record DayAppointments(
        IReadOnlyList<CalendarAppointment> Sorted,
        IReadOnlyList<CalendarAppointment> AllDay,
        IReadOnlyList<CalendarAppointment> Timed);

    private sealed record AgendaDay(DateOnly Date, IReadOnlyList<CalendarAppointment> Appointments);

    private sealed record YearMonth(DateOnly First, int Days, int Offset);
}
