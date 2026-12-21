using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Calendar</c> for the <c>nova</c> style, ported without React DayPicker and without
/// JavaScript: the month grid, the selection models and the keyboard handling are plain
/// <see cref="DateOnly"/> arithmetic over <see cref="System.Globalization.CultureInfo"/> names.
/// </summary>
/// <remarks>
/// <para>
/// The markup reproduces the tsx <c>classNames</c> map one to one: the root carries
/// <c>data-slot="calendar"</c>, the day cells are the shadcn <c>Button</c>
/// (<c>ghost</c>/<c>icon</c>, so <c>data-slot="button"</c> stays <c>button</c>) with DayPicker's
/// <c>data-day</c>/<c>data-selected-single</c>/<c>data-range-start</c>/<c>data-range-end</c>/
/// <c>data-range-middle</c> attributes, and the nav buttons are <c>Button</c>s with
/// <c>buttonVariants</c> plus the <c>size-(--cell-size) p-0</c> overrides.
/// </para>
/// <para>
/// DayPicker props that are <b>not</b> ported, and why:
/// </para>
/// <list type="bullet">
/// <item>
/// <description>
/// <c>modifiers</c>/<c>modifiersClassNames</c>: arbitrary modifier maps need DayPicker's matcher
/// pipeline. The booked-dates demo is expressed with <see cref="DisabledDays"/> instead (and any
/// extra decoration with consumer CSS).
/// </description>
/// </item>
/// <item>
/// <description>
/// <c>components</c>: swapping <c>DayButton</c>/<c>WeekNumber</c>/<c>Chevron</c> at runtime has no
/// equivalent in a compiled component tree, so the port fixes the shadcn Button/icons and exposes
/// <see cref="DisabledDays"/> for the behaviour the demos needed.
/// </description>
/// </item>
/// <item>
/// <description><c>formatters</c>: only month names come from <see cref="Culture"/> / <c>MMMM</c>/<c>MMM</c> patterns.</description>
/// </item>
/// <item>
/// <description>
/// <c>timeZone</c>, <c>weekStartsOn</c> from a DayPicker locale object, <c>dir</c>, <c>hideWeekdays</c>,
/// <c>reverseMonths</c>, <c>ISO week</c> locale options, Persian/Hijri calendars: the port models
/// days as <see cref="DateOnly"/> in the Gregorian calendar and uses ISO-8601 week numbers.
/// </description>
/// </item>
/// </list>
/// <para>
/// Because the library ships no JS, focus is handled as a <em>roving tabindex</em> plus the
/// <c>data-focused="true"</c> attribute DayPicker's own CSS already keys off
/// (<c>group-data-[focused=true]/day:*</c>): exactly one day is tabbable, the arrow keys move that
/// tab stop, and the ring follows it. The browser's native button activation keeps Enter/Space
/// working, and <c>Tab</c> re-enters the grid on the focused day.
/// </para>
/// </remarks>
public partial class Calendar : ShadcnComponent, IDisposable
{
    private static readonly IReadOnlyDictionary<string, object> EmptyAttributes =
        new Dictionary<string, object>(0, StringComparer.Ordinal);

    private readonly List<DateOnly> _dates = [];
    private int _calendarStateVersion;
    private int _weeksBuiltVersion;
    private DateOnly _weeksMonth;
    private DateOnly _weeksToday;
    private IReadOnlyList<WeekRow>? _weeks;
    private readonly EditContextValidationWatcher _validationWatcher;
    private readonly KeyedEventCallbacks<DateOnly, MouseEventArgs> _dayClickCallbacks;
    private Func<DateOnly, MouseEventArgs, Task>? _selectDayDelegate;
    private EventCallback<MouseEventArgs>? _previousMonthClick;
    private EventCallback<MouseEventArgs>? _nextMonthClick;
    private DateOnly? _selected;
    private CalendarRange _range;
    private DateOnly? _displayedMonth;
    private DateOnly? _focusedDate;
    private DateOnly? _hoverDate;
    private DateOnly? _lastMonthParameter;
    private DateOnly? _lastSelectedParameter;
    private IReadOnlyList<DateOnly>? _lastDatesParameter;
    private CalendarRange _lastRangeParameter;
    private WeekInputs? _weekInputs;
    private ElementReference _root;
    private CalendarSystemAdapter? _adapter;
    private CalendarSystem _adapterSystem;

    private CalendarSystemAdapter Adapter
    {
        get
        {
            if (_adapter is null || _adapterSystem != CalendarSystem)
            {
                _adapter = CalendarSystemAdapter.For(CalendarSystem);
                _adapterSystem = CalendarSystem;
            }

            return _adapter;
        }
    }

    /// <summary>The JavaScript runtime used to move focus with the roving tab stop.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>Creates the calendar and its validation-state watcher.</summary>
    public Calendar()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
        _dayClickCallbacks = new KeyedEventCallbacks<DateOnly, MouseEventArgs>(this);
    }

    /// <summary>The selection model: <c>single</c> (default), <c>multiple</c> or <c>range</c>.</summary>
    [Parameter]
    public CalendarMode Mode { get; set; } = CalendarMode.Single;

    /// <summary>The selected date for <see cref="CalendarMode.Single"/> (DayPicker's <c>selected</c>).</summary>
    [Parameter]
    public DateOnly? Selected { get; set; }

    /// <summary>Raised when the single selection changes; the callback value is <c>null</c> when cleared.</summary>
    [Parameter]
    public EventCallback<DateOnly?> SelectedChanged { get; set; }

    /// <summary>Initial selection of an uncontrolled <see cref="CalendarMode.Single"/> calendar.</summary>
    [Parameter]
    public DateOnly? DefaultSelected { get; set; }

    /// <summary>The selected dates for <see cref="CalendarMode.Multiple"/>.</summary>
    [Parameter]
    public IReadOnlyList<DateOnly>? SelectedDates { get; set; }

    /// <summary>Raised with the new set whenever a date is added to or removed from the selection.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<DateOnly>> SelectedDatesChanged { get; set; }

    /// <summary>Initial selection of an uncontrolled <see cref="CalendarMode.Multiple"/> calendar.</summary>
    [Parameter]
    public IReadOnlyList<DateOnly>? DefaultSelectedDates { get; set; }

    /// <summary>The selected range for <see cref="CalendarMode.Range"/>.</summary>
    [Parameter]
    public CalendarRange SelectedRange { get; set; }

    /// <summary>Raised when the range changes — after the first click (<c>To</c> is <c>null</c>) and after the second.</summary>
    [Parameter]
    public EventCallback<CalendarRange> SelectedRangeChanged { get; set; }

    /// <summary>Initial range of an uncontrolled <see cref="CalendarMode.Range"/> calendar.</summary>
    [Parameter]
    public CalendarRange DefaultSelectedRange { get; set; }

    /// <summary>Expression for the single bound date when the calendar is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<DateOnly?>>? ValueExpression { get; set; }

    /// <summary>Expression for the multiple bound dates; see <see cref="ValueExpression"/>.</summary>
    [Parameter]
    public Expression<Func<IReadOnlyList<DateOnly>>>? SelectedDatesExpression { get; set; }

    /// <summary>Expression for the bound range; see <see cref="ValueExpression"/>.</summary>
    [Parameter]
    public Expression<Func<CalendarRange>>? SelectedRangeExpression { get; set; }

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The first visible month; only the year/month of the value is used.</summary>
    [Parameter]
    public DateOnly? Month { get; set; }

    /// <summary>Raised when the arrows, the keyboard or a dropdown moves the visible month.</summary>
    [Parameter]
    public EventCallback<DateOnly?> MonthChanged { get; set; }

    /// <summary>The month shown by an uncontrolled calendar; the selected date's month by default.</summary>
    [Parameter]
    public DateOnly? DefaultMonth { get; set; }

    /// <summary>How many month grids sit side by side (<c>md:flex-row</c>); values below 1 render one month.</summary>
    [Parameter]
    public int NumberOfMonths { get; set; } = 1;

    /// <summary>Renders six week rows instead of the minimum the month needs (DayPicker's <c>fixedWeeks</c>).</summary>
    [Parameter]
    public bool FixedWeeks { get; set; }

    /// <summary>Renders the leading/trailing days of the adjacent months; <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowOutsideDays { get; set; } = true;

    /// <summary>
    /// Hides the weekday names row visually while keeping it in the accessibility tree
    /// (DayPicker's <c>hideWeekdays</c>).
    /// </summary>
    [Parameter]
    public bool HideWeekdays { get; set; }

    /// <summary>
    /// Renders multiple months in reverse chronological order (DayPicker's <c>reverseMonths</c>):
    /// with <see cref="NumberOfMonths"/> = 3 the window is March, February, January. Caption
    /// dropdowns still keep the picked month in its column.
    /// </summary>
    [Parameter]
    public bool ReverseMonths { get; set; }

    /// <summary>
    /// Text direction (<c>ltr</c> or <c>rtl</c>) of the calendar root (DayPicker's <c>dir</c>).
    /// In RTL the arrow keys follow the visual grid: ArrowLeft moves to the next day and
    /// ArrowRight to the previous one.
    /// </summary>
    [Parameter]
    public string? Dir { get; set; }

    /// <summary><c>label</c> (default) or <c>dropdown</c> (month and year selects).</summary>
    [Parameter]
    public CalendarCaptionLayout CaptionLayout { get; set; } = CalendarCaptionLayout.Label;

    /// <summary>
    /// First day of the week; when omitted the culture's <c>DateTimeFormat.FirstDayOfWeek</c> is used,
    /// so <c>en-US</c> starts on Sunday and <c>ru-RU</c> on Monday.
    /// </summary>
    [Parameter]
    public DayOfWeek? WeekStartsOn { get; set; }

    /// <summary>Renders an ISO-8601 week-number column (DayPicker's <c>showWeekNumber</c>).</summary>
    [Parameter]
    public bool ShowWeekNumber { get; set; }

    /// <summary>The culture used for month, weekday and day formatting; the current culture by default.</summary>
    [Parameter]
    public CultureInfo Culture { get; set; } = CultureInfo.CurrentCulture;

    /// <summary>
    /// Calendar system used to lay out month boundaries, numbering and captions: Gregorian
    /// (default), Persian/Jalali or Hijri. Selected and range values remain Gregorian
    /// <see cref="DateOnly"/> instances; <see cref="FormatCaption"/>,
    /// <see cref="MonthDropdownFormat"/> and the other date callbacks receive the Gregorian first
    /// day of the displayed calendar month.
    /// </summary>
    [Parameter]
    public CalendarSystem CalendarSystem { get; set; } = CalendarSystem.Gregorian;

    /// <summary>
    /// Extra content appended to every day button — the port of DayPicker's custom <c>DayButton</c>
    /// component, which the pricing example uses to print a price under the day number.
    /// </summary>
    [Parameter]
    public RenderFragment<CalendarDay>? DayContent { get; set; }

    /// <summary>
    /// Formats the month name in a <see cref="CalendarCaptionLayout.Dropdown"/> caption — the port
    /// of DayPicker's <c>formatters.formatMonthDropdown</c>. Short month names by default.
    /// </summary>
    [Parameter]
    public Func<DateOnly, string>? MonthDropdownFormat { get; set; }

    /// <summary>DayPicker's <c>disabled</c> matcher: a day for which this returns <c>true</c> cannot be selected or focused.</summary>
    [Parameter]
    public Func<DateOnly, bool>? DisabledDays { get; set; }

    /// <summary>
    /// DayPicker's <c>modifiers</c> (with <c>modifiersClassNames</c>/<c>modifiersStyles</c> folded
    /// in): named matchers whose active days get extra classes, an inline style and any
    /// <see cref="CalendarModifier.DataAttributes"/> on the day cell. The names are also reported
    /// in <see cref="CalendarDay.Modifiers"/> for custom day templates.
    /// </summary>
    [Parameter]
    public IReadOnlyList<CalendarModifier>? Modifiers { get; set; }

    /// <summary>DayPicker's <c>formatters.formatDay</c>: the text of a day button; the day number by default.</summary>
    [Parameter]
    public Func<DateOnly, string>? FormatDay { get; set; }

    /// <summary>DayPicker's <c>formatters.formatCaption</c>: the month caption; <c>MMMM yyyy</c> by default.</summary>
    [Parameter]
    public Func<DateOnly, string>? FormatCaption { get; set; }

    /// <summary>DayPicker's <c>formatters.formatMonthDropdown</c>: the short month name by default.</summary>
    [Parameter]
    public Func<DateOnly, string>? FormatMonthDropdown { get; set; }

    /// <summary>DayPicker's <c>formatters.formatWeekdayName</c>: the culture's abbreviated day name by default.</summary>
    [Parameter]
    public Func<DayOfWeek, string>? FormatWeekdayName { get; set; }

    /// <summary>DayPicker's <c>formatters.formatYearDropdown</c>: the invariant year number by default.</summary>
    [Parameter]
    public Func<int, string>? FormatYearDropdown { get; set; }

    /// <summary>DayPicker's <c>formatters.formatWeekNumber</c>: the invariant week number by default.</summary>
    [Parameter]
    public Func<int, string>? FormatWeekNumber { get; set; }

    /// <summary>
    /// DayPicker's <c>components.DayButton</c>: replaces the whole shadcn <c>Button</c> of a day.
    /// The context carries the class list, the click callback and the attributes the built-in
    /// button would render.
    /// </summary>
    [Parameter]
    public RenderFragment<CalendarDayButtonContext>? DayButton { get; set; }

    /// <summary>
    /// DayPicker's <c>components.MonthCaption</c>: replaces the caption row content (the label or
    /// the month/year dropdowns) for every rendered month.
    /// </summary>
    [Parameter]
    public RenderFragment<CalendarMonth>? MonthCaption { get; set; }

    /// <summary>
    /// DayPicker's <c>components.Chevron</c>: replaces the previous/next/dropdown icons. The
    /// fragment receives which chevron is being drawn.
    /// </summary>
    [Parameter]
    public RenderFragment<CalendarChevronOrientation>? Chevron { get; set; }

    /// <summary>
    /// DayPicker's <c>components.WeekNumber</c>: replaces the content of the week-number cell (the
    /// cell itself keeps the <c>rdp-week_number</c> class and the row-header semantics).
    /// </summary>
    [Parameter]
    public RenderFragment<CalendarWeekNumber>? WeekNumber { get; set; }

    /// <summary>Earliest selectable day; also the lower bound of the previous arrow and the year dropdown.</summary>
    [Parameter]
    public DateOnly? FromDate { get; set; }

    /// <summary>Latest selectable day; also the upper bound of the next arrow and the year dropdown.</summary>
    [Parameter]
    public DateOnly? ToDate { get; set; }

    /// <summary>
    /// Explicit bounds of the year dropdown in <see cref="CalendarCaptionLayout.Dropdown"/> mode.
    /// When <c>null</c> the dropdown spans <see cref="FromDate"/>/<see cref="ToDate"/> (or the
    /// displayed year ±100). A set range takes precedence over those defaults; the displayed
    /// month's year is always included.
    /// </summary>
    [Parameter]
    public CalendarYearRange? YearRange { get; set; }

    /// <summary>Variant of the previous/next buttons (DayPicker's <c>buttonVariant</c>); <c>ghost</c> by default.</summary>
    [Parameter]
    public ButtonVariant ButtonVariant { get; set; } = ButtonVariant.Ghost;

    /// <summary>
    /// Optional accessible name of every month grid. When <c>null</c> (the default) no
    /// <c>aria-label</c> is rendered; with <see cref="CalendarCaptionLayout.Label"/> the grid is
    /// already named by its visible caption through <c>aria-labelledby</c>.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// ARIA role of the month table, <c>grid</c> by default. The day cells keep
    /// <c>role="gridcell"</c> and their <c>aria-selected</c>/<c>aria-disabled</c>/<c>aria-current</c>
    /// contract; set <c>application</c> only when the host implements the full application-style
    /// keyboard model around the grid.
    /// </summary>
    [Parameter]
    public string Role { get; set; } = "grid";

    /// <summary>Raised when a day receives keyboard focus (the roving tab stop moves to it).</summary>
    [Parameter]
    public EventCallback<DateOnly> DayFocused { get; set; }

    /// <summary>True when the bound field currently has validation messages.</summary>
    public bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, BoundExpression);

    /// <summary>Navigates the displayed month by <paramref name="months"/> (negative goes back), respecting bounds.</summary>
    /// <param name="months">Number of calendar months to move.</param>
    public Task NavigateMonthAsync(int months)
    {
        if (months == 0)
        {
            return Task.CompletedTask;
        }

        var target = Adapter.AddMonthsClamped(CurrentMonth, months);
        return SetMonthAsync(target);
    }

    /// <summary>Shows the month containing <paramref name="month"/> and raises <see cref="MonthChanged"/> when it changed.</summary>
    /// <param name="month">Any date inside the month to show.</param>
    public Task GoToMonthAsync(DateOnly month) => SetMonthAsync(FirstDayOf(month));

    /// <summary>Shows the month containing today (or the nearest allowed month).</summary>
    public Task GoToTodayAsync() => GoToMonthAsync(Today);

    /// <summary>Selects a date through the picker's imperative API, bringing its month on screen first.</summary>
    /// <param name="date">The date to select (or toggle/start a range in the active mode).</param>
    public async Task SelectDateAsync(DateOnly date)
    {
        if (!IsSelectable(date))
        {
            return;
        }

        if (!IsOnScreen(date))
        {
            await SetMonthAsync(FirstDayOf(date));
        }

        await SelectAsync(date);
        InvalidateWeeks();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Moves keyboard focus to <paramref name="date"/>, bringing its month on screen when needed.</summary>
    /// <param name="date">The day to focus; disabled days are ignored.</param>
    public async Task FocusDateAsync(DateOnly date)
    {
        if (!IsSelectable(date))
        {
            return;
        }

        if (!IsOnScreen(date))
        {
            await SetMonthAsync(FirstDayOf(date));
        }

        _focusedDate = date;
        InvalidateWeeks();
        await InvokeAsync(StateHasChanged);
        await FocusDayAsync(date);
        if (DayFocused.HasDelegate)
        {
            await DayFocused.InvokeAsync(date);
        }
    }

    /// <summary>Clears the current selection in the active mode and raises its change callback.</summary>
    public async Task ClearSelectionAsync()
    {
        switch (Mode)
        {
            case CalendarMode.Multiple:
                if (_dates.Count > 0)
                {
                    _dates.Clear();
                    InvalidateWeeks();
                    await SelectedDatesChanged.InvokeAsync(Array.Empty<DateOnly>());
                    EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
                    await InvokeAsync(StateHasChanged);
                }

                break;
            case CalendarMode.Range:
                if (!_range.IsEmpty)
                {
                    _range = default;
                    InvalidateWeeks();
                    await SelectedRangeChanged.InvokeAsync(_range);
                    EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
                    await InvokeAsync(StateHasChanged);
                }

                break;
            default:
                if (_selected is not null)
                {
                    _selected = null;
                    InvalidateWeeks();
                    await SelectedChanged.InvokeAsync(null);
                    EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
                    await InvokeAsync(StateHasChanged);
                }

                break;
        }
    }

    /// <summary>The expression the selection notification uses, matching the selection mode.</summary>
    private System.Linq.Expressions.Expression? BoundExpression => Mode switch
    {
        CalendarMode.Multiple => (System.Linq.Expressions.Expression?)SelectedDatesExpression ?? ValueExpression,
        CalendarMode.Range => (System.Linq.Expressions.Expression?)SelectedRangeExpression ?? ValueExpression,
        _ => (System.Linq.Expressions.Expression?)ValueExpression
            ?? (System.Linq.Expressions.Expression?)SelectedDatesExpression
            ?? SelectedRangeExpression,
    };

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _selected = Selected ?? DefaultSelected;

        var initialDates = SelectedDates ?? DefaultSelectedDates;
        if (initialDates is not null)
        {
            foreach (var date in initialDates)
            {
                _dates.Add(date);
            }
        }

        _range = SelectedRange.IsEmpty ? DefaultSelectedRange : SelectedRange;
        _displayedMonth = FirstDayOf(Month ?? DefaultMonth);
        _lastMonthParameter = Month;
        _lastSelectedParameter = Selected;
        _lastDatesParameter = SelectedDates;
        _lastRangeParameter = SelectedRange;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);

        // Each controlled value is adopted only when the consumer actually changed it, so the calendar
        // keeps rendering its optimistic state while a parent ignores (or echoes later) the callback.
        if (Month != _lastMonthParameter)
        {
            _lastMonthParameter = Month;
            _displayedMonth = FirstDayOf(Month);
        }

        if (Selected != _lastSelectedParameter)
        {
            _lastSelectedParameter = Selected;
            _selected = Selected;
        }

        if (!ReferenceEquals(SelectedDates, _lastDatesParameter))
        {
            _lastDatesParameter = SelectedDates;
            _dates.Clear();
            if (SelectedDates is not null)
            {
                _dates.AddRange(SelectedDates);
            }
        }

        if (SelectedRange != _lastRangeParameter)
        {
            _lastRangeParameter = SelectedRange;
            _range = SelectedRange;
        }

        var weekInputs = new WeekInputs(
            CurrentMonth,
            MonthsCount,
            EffectiveWeekStartsOn,
            Mode,
            FixedWeeks,
            ShowOutsideDays,
            FromDate,
            ToDate,
            _selected,
            _range,
            _lastDatesParameter,
            CalendarSystem);

        // Most parent renders do not change the calendar grid. Keep the existing week/cell snapshot
        // in that case; predicate-based modifiers are always invalidated because they may close over
        // mutable consumer state that cannot be represented by a stable parameter key.
        if (DisabledDays is not null || Modifiers is not null || _weekInputs != weekInputs)
        {
            _weekInputs = weekInputs;
            InvalidateWeeks();
        }
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    private CultureInfo EffectiveCulture => Culture;

    private DayOfWeek EffectiveWeekStartsOn =>
        WeekStartsOn ?? EffectiveCulture.DateTimeFormat.FirstDayOfWeek;

    private int MonthsCount => Math.Max(1, NumberOfMonths);

    /// <summary>The anchor DayPicker would show: the displayed month, else the selection, else this month.</summary>
    private DateOnly InitialMonth
    {
        get
        {
            if (Month is { } month)
            {
                return FirstDayOf(month);
            }

            var anchor = _selected
                ?? _range.From
                ?? (_dates.Count > 0 ? _dates[0] : (DateOnly?)null)
                ?? Today;
            return FirstDayOf(anchor);
        }
    }

    private DateOnly CurrentMonth => FirstDayOf(_displayedMonth ?? InitialMonth);

    private IReadOnlyList<DateOnly> VisibleMonths
    {
        get
        {
            var months = new List<DateOnly>(MonthsCount);
            if (ReverseMonths)
            {
                for (var offset = MonthsCount - 1; offset >= 0; offset--)
                {
                    months.Add(Adapter.AddMonths(CurrentMonth, offset));
                }
            }
            else
            {
                for (var offset = 0; offset < MonthsCount; offset++)
                {
                    months.Add(Adapter.AddMonths(CurrentMonth, offset));
                }
            }

            return months;
        }
    }

    private bool IsRightToLeft => string.Equals(Dir, "rtl", StringComparison.OrdinalIgnoreCase);

    private DateOnly VisibleStart => GridStart(CurrentMonth);

    private DateOnly VisibleEnd
    {
        get
        {
            var last = Adapter.AddMonths(CurrentMonth, MonthsCount - 1);
            return GridStart(last).AddDays(WeeksIn(last) * 7);
        }
    }

    /// <summary>The roving tab stop: the last focused (or selected, or today's) selectable day that is on screen.</summary>
    private DateOnly FocusedDate
    {
        get
        {
            if (_focusedDate is { } focused && IsSelectable(focused) && IsOnScreen(focused))
            {
                return focused;
            }

            if (_selected is { } selected && IsSelectable(selected) && IsOnScreen(selected))
            {
                return selected;
            }

            if (_range.From is { } from && IsSelectable(from) && IsOnScreen(from))
            {
                return from;
            }

            if (IsSelectable(Today) && IsOnScreen(Today))
            {
                return Today;
            }

            var day = FirstDayOf(CurrentMonth);
            var limit = 42 * MonthsCount;
            for (var guard = 0; guard < limit && day < VisibleEnd; guard++, day = day.AddDays(1))
            {
                if (IsSelectable(day))
                {
                    return day;
                }
            }

            return FirstDayOf(CurrentMonth);
        }
    }

    /// <summary>The range that is drawn: the committed one, or the preview that a hover extends.</summary>
    private CalendarRange EffectiveRange
    {
        get
        {
            if (Mode != CalendarMode.Range)
            {
                return default;
            }

            if (_hoverDate is not { } hover || _range.From is not { } from || _range.To is not null)
            {
                return _range;
            }

            return hover < from ? new CalendarRange(hover, from) : new CalendarRange(from, hover);
        }
    }

    private bool IsOnScreen(DateOnly date) => date >= VisibleStart && date < VisibleEnd;

    private bool IsVisibleMonth(DateOnly date)
    {
        for (var offset = 0; offset < MonthsCount; offset++)
        {
            var month = Adapter.AddMonths(CurrentMonth, offset);
            if (Adapter.GetMonthStart(month) == Adapter.GetMonthStart(date))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsDisabled(DateOnly date) =>
        (DisabledDays?.Invoke(date) ?? false)
        || (FromDate is { } from && date < from)
        || (ToDate is { } to && date > to);

    private bool IsSelectable(DateOnly date) =>
        !IsDisabled(date) && (ShowOutsideDays || IsVisibleMonth(date));

    private bool CanGoPrevious
    {
        get
        {
            if (FromDate is not { } from)
            {
                return true;
            }

            return CurrentMonth > FirstDayOf(from);
        }
    }

    private bool CanGoNext
    {
        get
        {
            if (ToDate is not { } to)
            {
                return true;
            }

            return Adapter.AddMonths(CurrentMonth, 1) <= FirstDayOf(to);
        }
    }

    private IReadOnlyList<string> WeekdayLabels
    {
        get
        {
            var names = EffectiveCulture.DateTimeFormat.AbbreviatedDayNames;
            var labels = new string[7];
            for (var index = 0; index < 7; index++)
            {
                var weekday = (DayOfWeek)(((int)EffectiveWeekStartsOn + index) % 7);
                labels[index] = FormatWeekdayName?.Invoke(weekday) ?? names[(int)weekday];
            }

            return labels;
        }
    }

    /// <summary>Drops the cached month grid; every selection/focus/hover/parameter change calls it.</summary>
    private void InvalidateWeeks() => _calendarStateVersion++;

    /// <summary>
    /// The month grid, rebuilt only when the month, the selection/focus/hover state or the current
    /// day changed. The razor used to allocate 42 <see cref="DayCell"/> objects on every render.
    /// </summary>
    private IReadOnlyList<WeekRow> Weeks(DateOnly month)
    {
        var today = Today;
        if (_weeks is not null
            && _weeksMonth == month
            && _weeksToday == today
            && _weeksBuiltVersion == _calendarStateVersion)
        {
            return _weeks;
        }

        _weeksMonth = month;
        _weeksToday = today;
        _weeksBuiltVersion = _calendarStateVersion;
        _weeks = BuildWeeks(month);
        return _weeks;
    }

    private IReadOnlyList<WeekRow> BuildWeeks(DateOnly month)
    {
        var first = FirstDayOf(month);
        var weeks = WeeksIn(first);
        var start = GridStart(first);
        var focused = FocusedDate;
        var today = Today;
        var rows = new List<WeekRow>(weeks);

        for (var week = 0; week < weeks; week++)
        {
            var weekStart = start.AddDays(week * 7);
            var number = ISOWeek.GetWeekOfYear(weekStart.ToDateTime(TimeOnly.MinValue));
            var days = new DayCell[7];
            for (var index = 0; index < 7; index++)
            {
                var date = weekStart.AddDays(index);
                var (selected, rangeStart, rangeMiddle, rangeEnd) = SelectionOf(date);
                var outside = Adapter.GetMonthStart(date) != first;
                var disabled = IsDisabled(date);
                var hidden = outside && !ShowOutsideDays;
                days[index] = new DayCell(
                    date,
                    outside,
                    date == today,
                    selected,
                    rangeStart,
                    rangeMiddle,
                    rangeEnd,
                    disabled,
                    hidden,
                    date == focused,
                    number,
                    ActiveModifiers(date));
            }

            rows.Add(new WeekRow(number, weekStart, days));
        }

        return rows;
    }

    private (bool Selected, bool RangeStart, bool RangeMiddle, bool RangeEnd) SelectionOf(DateOnly date)
    {
        if (Mode == CalendarMode.Range)
        {
            var range = EffectiveRange;
            if (range.From is not { } from)
            {
                return (false, false, false, false);
            }

            if (range.To is not { } to)
            {
                return (date == from, date == from, false, false);
            }

            var start = from <= to ? from : to;
            var end = from <= to ? to : from;
            if (date < start || date > end)
            {
                return (false, false, false, false);
            }

            return (true, date == start, date > start && date < end, date == end);
        }

        if (Mode == CalendarMode.Multiple)
        {
            return (_dates.Contains(date), false, false, false);
        }

        return (_selected == date, false, false, false);
    }

    private async Task SelectAsync(DateOnly date)
    {
        if (!IsSelectable(date))
        {
            return;
        }

        _focusedDate = date;
        _hoverDate = null;
        InvalidateWeeks();

        switch (Mode)
        {
            case CalendarMode.Multiple:
                await ToggleDateAsync(date);
                break;
            case CalendarMode.Range:
                await SelectRangeAsync(date);
                break;
            default:
                await SelectSingleAsync(date);
                break;
        }
    }

    private async Task SelectSingleAsync(DateOnly date)
    {
        // DayPicker's `required: false` default: clicking the selected day clears the selection.
        _selected = _selected == date ? null : date;
        await SelectedChanged.InvokeAsync(_selected);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
    }

    private async Task ToggleDateAsync(DateOnly date)
    {
        if (!_dates.Remove(date))
        {
            _dates.Add(date);
        }

        await SelectedDatesChanged.InvokeAsync(_dates.ToArray());
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
    }

    private async Task SelectRangeAsync(DateOnly date)
    {
        var from = _range.From;
        CalendarRange next;
        if (from is null || _range.To is not null)
        {
            // No range yet, or a completed one: this click starts the next range.
            next = new CalendarRange(date, null);
        }
        else if (date < from.Value)
        {
            next = new CalendarRange(date, from);
        }
        else
        {
            next = new CalendarRange(from, date);
        }

        _range = next;
        await SelectedRangeChanged.InvokeAsync(next);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
    }

    private async Task ExtendRangeAsync(DateOnly target)
    {
        if (_range.From is not { } from)
        {
            _range = new CalendarRange(target, null);
        }
        else if (target < from)
        {
            _range = new CalendarRange(target, from);
        }
        else
        {
            _range = new CalendarRange(from, target);
        }

        await SelectedRangeChanged.InvokeAsync(_range);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, BoundExpression);
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args, DateOnly date)
    {
        // The last focused day is authoritative: without JS the DOM focus stays on the button that
        // was tabbed into, while the roving tab stop (and the ring) moves through the grid.
        var origin = _focusedDate ?? date;

        switch (args.Key)
        {
            case "ArrowLeft":
                await MoveFocusAsync(origin.AddDays(IsRightToLeft ? 1 : -1), IsRightToLeft ? 1 : -1, args.ShiftKey);
                break;
            case "ArrowRight":
                await MoveFocusAsync(origin.AddDays(IsRightToLeft ? -1 : 1), IsRightToLeft ? -1 : 1, args.ShiftKey);
                break;
            case "ArrowUp":
                await MoveFocusAsync(origin.AddDays(-7), -7, args.ShiftKey);
                break;
            case "ArrowDown":
                await MoveFocusAsync(origin.AddDays(7), 7, args.ShiftKey);
                break;
            case "Home":
                await MoveFocusAsync(origin.AddDays(-WeekOffset(origin)), -WeekOffset(origin), args.ShiftKey);
                break;
            case "End":
                await MoveFocusAsync(origin.AddDays(6 - WeekOffset(origin)), 6 - WeekOffset(origin), args.ShiftKey);
                break;
            case "PageUp":
                await MoveFocusAsync(Adapter.AddMonthsClamped(origin, -1), -1, extend: false);
                break;
            case "PageDown":
                await MoveFocusAsync(Adapter.AddMonthsClamped(origin, 1), 1, extend: false);
                break;
        }
    }

    private async Task MoveFocusAsync(DateOnly target, int step, bool extend)
    {
        if (!TryResolveFocusTarget(target, step, out target))
        {
            return;
        }

        _focusedDate = target;
        InvalidateWeeks();

        if (!IsOnScreen(target) || (!ShowOutsideDays && !IsVisibleMonth(target)))
        {
            await SetMonthAsync(FirstDayOf(target));
        }

        await InvokeAsync(StateHasChanged);
        await FocusDayAsync(target);

        if (extend && Mode == CalendarMode.Range)
        {
            await ExtendRangeAsync(target);
        }
    }

    /// <summary>
    /// Moves real DOM focus with the roving tab stop. Without this the arrow keys repaint the ring
    /// but focus stays on the old button, so Enter selects the day the user just left.
    /// </summary>
    private async Task FocusDayAsync(DateOnly target)
    {
        try
        {
            var module = await ShadcnJs.ImportAsync(Js);
            await ShadcnJs.InvokeVoidAsync(
                module,
                "focusCalendarDay",
                _root,
                target.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        catch (Exception)
        {
            // Focus is a progressive enhancement: a host without a JS runtime (prerender, a test
            // renderer) keeps the roving tabindex, and the next Enter still works.
        }
    }

    /// <summary>
    /// Resolves the day keyboard navigation should focus. Hidden adjacent-month days only matter for
    /// rendering, so crossing a month boundary is allowed here; the caller brings the target month
    /// into view. When the direction has no selectable day before the bounds, the focus stays put
    /// instead of jumping to an unrelated day.
    /// </summary>
    private bool TryResolveFocusTarget(DateOnly target, int step, out DateOnly resolved)
    {
        resolved = target;
        if (!IsDisabled(target))
        {
            return true;
        }

        if (step == 0)
        {
            return false;
        }

        var direction = Math.Sign(step);
        var candidate = target;
        for (var guard = 0; guard < 366; guard++)
        {
            if (direction < 0)
            {
                if ((FromDate is { } from && candidate <= from) ||
                    candidate.DayNumber + step < 0)
                {
                    return false;
                }
            }
            else if ((ToDate is { } to && candidate >= to) ||
                     candidate.DayNumber + step > DateOnly.MaxValue.DayNumber)
            {
                return false;
            }

            candidate = candidate.AddDays(step);
            if (!IsDisabled(candidate))
            {
                resolved = candidate;
                return true;
            }
        }

        return false;
    }

    private void HandleFocus(DateOnly date)
    {
        _ = NotifyDayFocusedAsync(date);
        if (_focusedDate == date)
        {
            return;
        }

        _focusedDate = date;
        InvalidateWeeks();
    }

    private void HandleMouseEnter(DateOnly date)
    {
        if (Mode != CalendarMode.Range
            || _range.From is null
            || _range.To is not null
            || _hoverDate == date)
        {
            return;
        }

        _hoverDate = date;
        InvalidateWeeks();
    }

    private Task ClearHoverPreview()
    {
        if (_hoverDate is null)
        {
            return Task.CompletedTask;
        }

        _hoverDate = null;
        InvalidateWeeks();
        return Task.CompletedTask;
    }

    private Task PreviousMonthAsync() =>
        CanGoPrevious ? SetMonthAsync(Adapter.AddMonths(CurrentMonth, -1)) : Task.CompletedTask;

    private Task NextMonthAsync() =>
        CanGoNext ? SetMonthAsync(Adapter.AddMonths(CurrentMonth, 1)) : Task.CompletedTask;

    private Task NotifyDayFocusedAsync(DateOnly date) =>
        DayFocused.HasDelegate ? DayFocused.InvokeAsync(date) : Task.CompletedTask;

    private async Task SetMonthAsync(DateOnly month)
    {
        var first = FirstDayOf(month);
        if (FromDate is { } from && first < FirstDayOf(from))
        {
            return;
        }

        if (ToDate is { } to && first > FirstDayOf(to))
        {
            return;
        }

        if (_displayedMonth == first)
        {
            return;
        }

        _displayedMonth = first;
        _hoverDate = null;
        if (_focusedDate is { } focused && !IsOnScreen(focused))
        {
            _focusedDate = null;
        }

        InvalidateWeeks();
        await MonthChanged.InvokeAsync(first);
    }

    private async Task ChangeMonthAsync(DateOnly month, int displayIndex, ChangeEventArgs args)
    {
        if (!int.TryParse(args.Value?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)
            || index is < 0 or > 11)
        {
            return;
        }

        await ChangeDisplayedMonthAsync(Adapter.GetMonthStart(Adapter.GetYear(month), index + 1), displayIndex);
    }

    private async Task ChangeYearAsync(DateOnly month, int displayIndex, ChangeEventArgs args)
    {
        if (!int.TryParse(args.Value?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var year)
            || year is < 1 or > 9999)
        {
            return;
        }

        try
        {
            await ChangeDisplayedMonthAsync(Adapter.GetMonthStart(year, Adapter.GetMonth(month)), displayIndex);
        }
        catch (ArgumentOutOfRangeException)
        {
            // The picked calendar year is outside the range the .NET calendar accepts.
        }
    }

    /// <summary>
    /// Applies a caption dropdown pick from the column at <paramref name="displayIndex"/>: the
    /// picked month stays in that column instead of shifting the whole visible window.
    /// </summary>
    private Task ChangeDisplayedMonthAsync(DateOnly selectedMonth, int displayIndex)
    {
        var column = Math.Clamp(displayIndex, 0, MonthsCount - 1);
        var offset = ReverseMonths ? MonthsCount - 1 - column : column;
        DateOnly next;
        try
        {
            next = offset > 0 ? Adapter.AddMonths(selectedMonth, -offset) : selectedMonth;
        }
        catch (ArgumentOutOfRangeException)
        {
            return Task.CompletedTask;
        }

        return SetMonthAsync(next);
    }

    private IEnumerable<int> YearOptions(DateOnly month)
    {
        var currentYear = Adapter.GetYear(month);
        var first = YearRange?.Start
            ?? (FromDate is { } from ? Adapter.GetYear(from) : currentYear - 100);
        var last = YearRange?.End
            ?? (ToDate is { } to ? Adapter.GetYear(to) : currentYear + 100);
        first = Math.Clamp(Math.Min(first, currentYear), Adapter.MinYear, Adapter.MaxYear);
        last = Math.Clamp(Math.Max(last, currentYear), Adapter.MinYear, Adapter.MaxYear);

        for (var year = first; year <= last; year++)
        {
            yield return year;
        }
    }

    private Dictionary<string, object> DayAttributes(DayCell day)
    {
        var disabled = day.Disabled || day.Hidden;
        var attributes = new Dictionary<string, object>(11, StringComparer.Ordinal)
        {
            ["tabindex"] = day.Focused ? 0 : -1,
            ["aria-label"] = Adapter.DayLabel(day.Date, EffectiveCulture),
            ["data-day"] = day.Date.ToString("d", EffectiveCulture),
            ["data-date"] = day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["data-selected-single"] = BoolText(day.Selected && !day.RangeStart && !day.RangeEnd && !day.RangeMiddle),
            ["data-range-start"] = BoolText(day.RangeStart),
            ["data-range-end"] = BoolText(day.RangeEnd),
            ["data-range-middle"] = BoolText(day.RangeMiddle),
            ["onkeydown"] = EventCallback.Factory.Create<KeyboardEventArgs>(
                this, args => HandleKeyDownAsync(args, day.Date)),
            ["onfocus"] = EventCallback.Factory.Create<FocusEventArgs>(this, _ => HandleFocus(day.Date)),
            ["onmouseenter"] = EventCallback.Factory.Create<MouseEventArgs>(
                this, _ => HandleMouseEnter(day.Date)),
        };

        if (disabled)
        {
            attributes["aria-disabled"] = "true";
        }

        if (day.Today)
        {
            attributes["aria-current"] = "date";
        }

        return attributes;
    }

    /// <summary>The active custom modifiers of <paramref name="date"/>, in declaration order.</summary>
    private IReadOnlyList<CalendarModifier> ActiveModifiers(DateOnly date)
    {
        if (Modifiers is not { Count: > 0 } modifiers)
        {
            return Array.Empty<CalendarModifier>();
        }

        List<CalendarModifier>? active = null;
        foreach (var modifier in modifiers)
        {
            if (!modifier.Matches(date))
            {
                continue;
            }

            active ??= new List<CalendarModifier>();
            active.Add(modifier);
        }

        return active ?? (IReadOnlyList<CalendarModifier>)Array.Empty<CalendarModifier>();
    }

    /// <summary>The DayPicker modifier map of one rendered cell.</summary>
    private CalendarDay DayModel(DayCell day)
    {
        var modifiers = new List<string>(9 + day.ActiveModifiers.Count);
        if (day.Outside)
        {
            modifiers.Add("outside");
        }

        if (day.Today)
        {
            modifiers.Add("today");
        }

        if (day.Selected)
        {
            modifiers.Add("selected");
        }

        if (day.RangeStart)
        {
            modifiers.Add("range_start");
        }

        if (day.RangeMiddle)
        {
            modifiers.Add("range_middle");
        }

        if (day.RangeEnd)
        {
            modifiers.Add("range_end");
        }

        if (day.Disabled)
        {
            modifiers.Add("disabled");
        }

        if (day.Hidden)
        {
            modifiers.Add("hidden");
        }

        if (day.Focused)
        {
            modifiers.Add("focused");
        }

        foreach (var modifier in day.ActiveModifiers)
        {
            if (!modifiers.Contains(modifier.Name))
            {
                modifiers.Add(modifier.Name);
            }
        }

        return new CalendarDay(
            day.Date,
            day.WeekNumber,
            day.Outside,
            day.Today,
            day.Selected,
            day.RangeStart,
            day.RangeMiddle,
            day.RangeEnd,
            day.Disabled,
            day.Hidden,
            day.Focused,
            !day.Disabled && !day.Hidden,
            modifiers);
    }

    private EventCallback<MouseEventArgs> DayClickHandler(DateOnly date) =>
        _dayClickCallbacks.ForAsync(date, _selectDayDelegate ??= SelectDayHandlerAsync);

    private Task SelectDayHandlerAsync(DateOnly date, MouseEventArgs args) => SelectAsync(date);

    private EventCallback<MouseEventArgs> PreviousMonthClick =>
        _previousMonthClick ??= EventCallback.Factory.Create<MouseEventArgs>(this, _ => PreviousMonthAsync());

    private EventCallback<MouseEventArgs> NextMonthClick =>
        _nextMonthClick ??= EventCallback.Factory.Create<MouseEventArgs>(this, _ => NextMonthAsync());

    private CalendarDayButtonContext DayButtonContext(DayCell day)
    {
        var model = DayModel(day);
        return new CalendarDayButtonContext(
            model,
            CalendarVariants.DayButton,
            DayText(day.Date),
            day.Disabled || day.Hidden,
            DayClickHandler(day.Date),
            DayAttributes(day));
    }

    /// <summary>The custom <c>data-*</c>/<c>aria-*</c> attributes of the active modifiers.</summary>
    private IReadOnlyDictionary<string, object> DayCellAttributes(DayCell day)
    {
        if (day.ActiveModifiers.Count == 0)
        {
            return EmptyAttributes;
        }

        Dictionary<string, object>? attributes = null;
        foreach (var modifier in day.ActiveModifiers)
        {
            if (modifier.DataAttributes is not { Count: > 0 } dataAttributes)
            {
                continue;
            }

            attributes ??= new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (name, value) in dataAttributes)
            {
                attributes[name] = value;
            }
        }

        return attributes ?? EmptyAttributes;
    }

    private static string? DayStyle(DayCell day)
    {
        if (day.ActiveModifiers.Count == 0)
        {
            return null;
        }

        var styles = new List<string>(day.ActiveModifiers.Count);
        foreach (var modifier in day.ActiveModifiers)
        {
            if (modifier.Style is { Length: > 0 } style && !string.IsNullOrWhiteSpace(style))
            {
                styles.Add(style.Trim().TrimEnd(';'));
            }
        }

        return styles.Count == 0 ? null : string.Join("; ", styles);
    }

    private string? Classes => MergeClass(CalendarVariants.Root);

    private static string MonthsClasses => CalendarVariants.Months;

    private static string MonthClasses => CalendarVariants.Month;

    private static string NavClasses => CalendarVariants.Nav;

    private static string MonthCaptionClasses => CalendarVariants.MonthCaption;

    private static string DropdownsClasses => CalendarVariants.Dropdowns;

    private static string DropdownRootClasses => CalendarVariants.DropdownRoot;

    private static string DropdownClasses => CalendarVariants.Dropdown;

    private static string MonthGridClasses => CalendarVariants.MonthGrid;

    private static string WeekdaysClasses => CalendarVariants.Weekdays;

    private static string WeekdayClasses => CalendarVariants.Weekday;

    private static string WeekClasses => CalendarVariants.Week;

    private static string WeekNumberHeaderClasses => CalendarVariants.WeekNumberHeader;

    private static string WeekNumberClasses => CalendarVariants.WeekNumber;

    private static string DayButtonClasses => CalendarVariants.DayButton;

    private string? PreviousButtonClasses =>
        Cn.Merge(ButtonVariants.Get(ButtonVariant), CalendarVariants.PreviousButton);

    private string? NextButtonClasses =>
        Cn.Merge(ButtonVariants.Get(ButtonVariant), CalendarVariants.NextButton);

    private string CaptionLabelClasses => CaptionLayout == CalendarCaptionLayout.Dropdown
        ? CalendarVariants.CaptionLabelDropdown
        : CalendarVariants.CaptionLabel;

    private string DayClasses(DayCell day)
    {
        var classes = new List<string?>(17 + day.ActiveModifiers.Count)
        {
            CalendarVariants.Day(ShowWeekNumber),
            day.Outside ? CalendarVariants.Outside : null,
            day.Today ? CalendarVariants.Today : null,
            day.Disabled ? CalendarVariants.Disabled : null,
            day.Hidden ? CalendarVariants.Hidden : null,
            day.Selected ? CalendarVariants.SelectedDay : null,
            day.RangeStart ? CalendarVariants.RangeStart : null,
            day.RangeMiddle ? CalendarVariants.RangeMiddle : null,
            day.RangeEnd ? CalendarVariants.RangeEnd : null,
            day.Focused ? CalendarVariants.FocusedDay : null,
        };

        foreach (var modifier in day.ActiveModifiers)
        {
            classes.Add(modifier.Class);
        }

        return Cn.Join(classes.ToArray())!;
    }

    private string CaptionId(DateOnly month) =>
        ElementId + "-caption-" + month.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    private string CaptionText(DateOnly month) =>
        FormatCaption?.Invoke(month) ?? Adapter.Caption(month, EffectiveCulture);

    private string MonthShortName(DateOnly month) =>
        FormatMonthDropdown?.Invoke(month) ?? Adapter.ShortMonthName(Adapter.GetMonth(month), EffectiveCulture);

    private string YearText(DateOnly month) => YearText(Adapter.GetYear(month));

    private string YearText(int year) =>
        FormatYearDropdown?.Invoke(year) ?? year.ToString(CultureInfo.InvariantCulture);

    private string DayText(DateOnly date) =>
        FormatDay?.Invoke(date) ?? Adapter.GetDay(date).ToString(EffectiveCulture);

    private int MonthOf(DateOnly month) => Adapter.GetMonth(month);

    private int YearOf(DateOnly month) => Adapter.GetYear(month);

    private string WeekNumberText(int number) =>
        FormatWeekNumber?.Invoke(number) ?? number.ToString(CultureInfo.InvariantCulture);

    private CalendarMonth MonthContext(DateOnly month, int displayIndex) => new(
        month,
        displayIndex,
        CaptionId(month),
        CaptionLayout == CalendarCaptionLayout.Dropdown,
        CaptionText(month),
        MonthShortName(month),
        YearText(month));

    private CalendarWeekNumber WeekNumberContext(WeekRow week) =>
        new(week.Number, week.Start, WeekNumberText(week.Number));

    private string MonthDropdownLabel(DateOnly month) =>
        (MonthDropdownFormat ?? FormatMonthDropdown)?.Invoke(month) ?? Adapter.ShortMonthName(Adapter.GetMonth(month), EffectiveCulture);

    private string MonthDropdownLabel(int year, int month)
    {
        DateOnly date;
        try
        {
            date = Adapter.GetMonthStart(year, month);
        }
        catch (ArgumentOutOfRangeException)
        {
            return string.Empty;
        }

        return MonthDropdownLabel(date);
    }

    private string MonthDropdownLabel(DateOnly month, int monthNumber) =>
        MonthDropdownLabel(Adapter.GetYear(month), monthNumber);

    private static string BoolText(bool value) => value ? "true" : "false";

    private DateOnly FirstDayOf(DateOnly date) => Adapter.GetMonthStart(date);

    private DateOnly? FirstDayOf(DateOnly? date) => date is { } value ? FirstDayOf(value) : null;

    private int WeekOffset(DateOnly date) =>
        ((int)date.DayOfWeek - (int)EffectiveWeekStartsOn + 7) % 7;

    private int WeeksIn(DateOnly month)
    {
        if (FixedWeeks)
        {
            return 6;
        }

        var days = Adapter.GetDaysInMonth(FirstDayOf(month));
        return (WeekOffset(FirstDayOf(month)) + days + 6) / 7;
    }

    private DateOnly GridStart(DateOnly month) => FirstDayOf(month).AddDays(-WeekOffset(FirstDayOf(month)));

    /// <summary>One rendered day cell — the modifiers DayPicker would pass to <c>DayButton</c>.</summary>
    private readonly record struct DayCell(
        DateOnly Date,
        bool Outside,
        bool Today,
        bool Selected,
        bool RangeStart,
        bool RangeMiddle,
        bool RangeEnd,
        bool Disabled,
        bool Hidden,
        bool Focused,
        int WeekNumber,
        IReadOnlyList<CalendarModifier> ActiveModifiers);

    /// <summary>One rendered week: its ISO week number, its first day and its seven cells.</summary>
    private readonly record struct WeekRow(int Number, DateOnly Start, IReadOnlyList<DayCell> Days);

    private readonly record struct WeekInputs(
        DateOnly Month,
        int MonthsCount,
        DayOfWeek WeekStartsOn,
        CalendarMode Mode,
        bool FixedWeeks,
        bool ShowOutsideDays,
        DateOnly? FromDate,
        DateOnly? ToDate,
        DateOnly? Selected,
        CalendarRange Range,
        IReadOnlyList<DateOnly>? SelectedDates,
        CalendarSystem System);

    /// <inheritdoc />
    public void Dispose()
    {
        _validationWatcher.Dispose();
        GC.SuppressFinalize(this);
    }
}
