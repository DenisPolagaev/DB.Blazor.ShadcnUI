using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A data-driven gantt chart with a task list, a day/week/month timeline, dependency arrows,
/// progress fills, milestones and pointer/keyboard move and resize.
/// </summary>
/// <remarks>
/// <para>
/// The component is modelled on the ReUI <c>gantt</c> contract (a horizontal resource timeline,
/// scale navigation, drag/resize and an external update callback) but renders the shadcn/ui markup
/// and class vocabulary of this library. The task model is deliberately flat: groups are expressed
/// with <see cref="GanttTask.GroupId"/> instead of ReUI's resource tree, and recurrence is out of
/// scope.
/// </para>
/// <para>
/// A gesture never round-trips per frame. <c>dp-gantt.js</c> owns the pointer gesture, the drag
/// ghost, edge auto-scroll and the resulting day arithmetic, and reports only the final move or
/// resize through <see cref="OnMoveAsync"/> / <see cref="OnResizeAsync"/>. Keyboard movement uses
/// Alt with the arrow keys; Shift with the arrow keys resizes the end edge and Alt+Shift resizes
/// the start edge.
/// </para>
/// <para>
/// <see cref="Tasks"/> is the local source. When <see cref="LoadData"/> is supplied the component
/// calls it for the visible range and renders the returned list instead; the callback runs on the
/// first render and then only when the range or the view changes.
/// </para>
/// </remarks>
public partial class Gantt : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-gantt.js";
    private const double GroupRowHeight = 2d;
    private const double TaskRowHeight = 2.5d;
    private const double HeaderHeight = 2.75d;

    private static readonly GanttView[] ViewOrder = [GanttView.Day, GanttView.Week, GanttView.Month];

    private readonly List<GanttTask> _tasks = [];
    private List<GanttTask> _loaded = [];
    private IReadOnlyList<GanttTask>? _tasksReference;
    private Func<GanttLoadArgs, Task<IReadOnlyList<GanttTask>>>? _loadDataSource;
    private DateOnly _anchor = DateOnly.FromDateTime(DateTime.Today);
    private DateOnly? _lastAnchorParameter;
    private GanttView _view = GanttView.Month;
    private GanttView _lastViewParameter;
    private string? _loadedSignature;
    private int _loadVersion;
    private bool _loading;
    private GanttLoadArgs? _lastLoadArgs;
    private IJSObjectReference? _module;
    private DotNetObjectReference<Gantt>? _self;
    private ElementReference _root;
    private string? _boundSignature;
    private bool _bound;
    private bool _disposed;
    private int _tasksVersion;
    private GanttView _viewOptionsView;
    private CultureInfo? _viewOptionsCulture;
    private IReadOnlyList<(GanttView View, string Label, bool Active)>? _viewOptionsCache;
    private GanttView _headerUnitsView;
    private DateOnly _headerUnitsAnchor;
    private CultureInfo? _headerUnitsCulture;
    private DateOnly _headerUnitsToday;
    private IReadOnlyList<GanttHeaderUnit>? _headerUnitsCache;
    private GanttView _headerGroupsView;
    private DateOnly _headerGroupsAnchor;
    private CultureInfo? _headerGroupsCulture;
    private DateOnly _headerGroupsToday;
    private IReadOnlyList<GanttHeaderGroup>? _headerGroupsCache;
    private int _rowsVersion = -1;
    private GanttView _rowsView;
    private DateOnly _rowsAnchor;
    private CultureInfo? _rowsCulture;
    private bool _rowsEditable;
    private IReadOnlyList<GanttRow>? _rowsCache;
    private IReadOnlyList<GanttRow>? _dependenciesRows;
    private double _dependenciesHeight = -1;
    private bool _dependenciesShow;
    private IReadOnlyList<GanttDependency>? _dependenciesCache;
    private readonly KeyedHandlers<GanttTask, MouseEventArgs> _taskClickHandlers = new(ReferenceComparer<GanttTask>.Instance);
    private readonly KeyedHandlers<GanttView, MouseEventArgs> _viewClickHandlers = new();
    private Func<GanttTask, MouseEventArgs, Task>? _taskClickDelegate;
    private Func<GanttView, MouseEventArgs, Task>? _viewClickDelegate;
    private Func<MouseEventArgs, Task>? _previousClickHandler;
    private Func<MouseEventArgs, Task>? _todayClickHandler;
    private Func<MouseEventArgs, Task>? _nextClickHandler;

    /// <summary>The JS runtime used by <c>dp-gantt.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The local tasks. Ignored when <see cref="LoadData"/> is set.</summary>
    [Parameter]
    public IReadOnlyList<GanttTask> Tasks { get; set; } = [];

    /// <summary>The timeline granularity; the toolbar can switch it and raises <see cref="ViewChanged"/>.</summary>
    [Parameter]
    public GanttView View { get; set; } = GanttView.Month;

    /// <summary>Raised when the toolbar switches the view.</summary>
    [Parameter]
    public EventCallback<GanttView> ViewChanged { get; set; }

    /// <summary>The anchor date (the day, the week containing it or the month containing it).</summary>
    [Parameter]
    public DateOnly Anchor { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>Raised when navigation or "Today" changes the anchor date.</summary>
    [Parameter]
    public EventCallback<DateOnly> AnchorChanged { get; set; }

    /// <summary>Enables dragging a bar to another day.</summary>
    [Parameter]
    public bool Editable { get; set; }

    /// <summary>Enables resizing the start/end edge of a bar.</summary>
    [Parameter]
    public bool Resizable { get; set; }

    /// <summary>Draws the red today marker when today is inside the visible range; <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowToday { get; set; } = true;

    /// <summary>Draws finish-to-start arrows for <see cref="GanttTask.Dependencies"/>; <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowDependencies { get; set; } = true;

    /// <summary>Accessible name of the chart; <c>Gantt chart</c> by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Loads the tasks for the visible range. The callback receives an inclusive start, an exclusive
    /// end, the view and the anchor. When set, it replaces <see cref="Tasks"/>.
    /// </summary>
    [Parameter]
    public Func<GanttLoadArgs, Task<IReadOnlyList<GanttTask>>>? LoadData { get; set; }

    /// <summary>Raised when a bar or a task-list row is clicked.</summary>
    [Parameter]
    public EventCallback<GanttTask> TaskClicked { get; set; }

    /// <summary>
    /// Replaces the built-in content of a task bar and its task-list row with custom markup. The
    /// bar button, its data attributes, the progress fill and the resize handles stay in place; the
    /// default label renders when this is <c>null</c>.
    /// </summary>
    [Parameter]
    public RenderFragment<GanttTask>? TaskTemplate { get; set; }

    /// <summary>Raised after a drag or keyboard move and before the consumer persists it.</summary>
    [Parameter]
    public EventCallback<GanttTaskMove> TaskMoved { get; set; }

    /// <summary>Raised after a resize and before the consumer persists it.</summary>
    [Parameter]
    public EventCallback<GanttTaskResize> TaskResized { get; set; }

    /// <summary>The culture used for titles, weekday and month labels; the localizer culture by default.</summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>The view the component currently renders.</summary>
    public GanttView CurrentView => _view;

    /// <summary>The anchor date the component currently renders.</summary>
    public DateOnly CurrentAnchor => _anchor;

    /// <summary>The tasks the current view renders (loaded data in server mode).</summary>
    public IReadOnlyList<GanttTask> CurrentTasks => LoadData is null ? _tasks : _loaded;

    /// <summary>The arguments of the last <see cref="LoadData"/> call, or <c>null</c>.</summary>
    public GanttLoadArgs? LastLoadArgs => _lastLoadArgs;

    /// <summary>True while an asynchronous <see cref="LoadData"/> call is in flight.</summary>
    public bool IsLoading => _loading;

    /// <summary>The first visible day (inclusive).</summary>
    public DateOnly RangeStart => _view switch
    {
        GanttView.Day => _anchor,
        GanttView.Week => WeekStart(_anchor),
        _ => new DateOnly(_anchor.Year, _anchor.Month, 1),
    };

    /// <summary>The day after the last visible day (exclusive).</summary>
    public DateOnly RangeEnd => _view switch
    {
        GanttView.Day => _anchor.AddDays(1),
        GanttView.Week => WeekStart(_anchor).AddDays(7),
        _ => new DateOnly(_anchor.Year, _anchor.Month, 1).AddMonths(1),
    };

    /// <inheritdoc />
    protected override string SlotName => "gantt";

    private string EffectiveAriaLabel => AriaLabel ?? "Gantt chart";

    private CultureInfo EffectiveCulture => Culture ?? ShadcnLocalizer.CurrentCulture;

    private int TotalDays => Math.Max(1, RangeEnd.DayNumber - RangeStart.DayNumber);

    private IReadOnlyList<(GanttView View, string Label, bool Active)> ViewOptions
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

    private string? Classes => MergeClass("cn-gantt flex w-full min-w-0 flex-col gap-2");

    private string ToolbarClasses =>
        "cn-gantt-toolbar flex flex-wrap items-center justify-between gap-2 rounded-md border border-border bg-background p-2";

    private string CalendarTitle => _view switch
    {
        GanttView.Day => _anchor.ToString("dddd, d MMMM yyyy", EffectiveCulture),
        GanttView.Week => WeekTitle,
        _ => _anchor.ToString("MMMM yyyy", EffectiveCulture),
    };

    private string WeekTitle
    {
        get
        {
            var start = WeekStart(_anchor);
            var end = start.AddDays(6);
            return start.Month == end.Month
                ? $"{start.Day.ToString(EffectiveCulture)}–{end.ToString("d MMMM yyyy", EffectiveCulture)}"
                : $"{start.ToString("d MMM", EffectiveCulture)} – {end.ToString("d MMM yyyy", EffectiveCulture)}";
        }
    }

    private double TrackMinWidth => _view switch
    {
        GanttView.Day => 60d,
        GanttView.Week => 56d,
        _ => Math.Max(48d, TotalDays * 3.25d),
    };

    /// <summary>The two-row timeline header units (hours for <see cref="GanttView.Day"/>, days otherwise).</summary>
    private IReadOnlyList<GanttHeaderUnit> HeaderUnits
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var culture = EffectiveCulture;
            if (_headerUnitsCache is not null
                && _headerUnitsView == _view
                && _headerUnitsAnchor == _anchor
                && ReferenceEquals(_headerUnitsCulture, culture)
                && _headerUnitsToday == today)
            {
                return _headerUnitsCache;
            }

            _headerUnitsView = _view;
            _headerUnitsAnchor = _anchor;
            _headerUnitsCulture = culture;
            _headerUnitsToday = today;
            _headerUnitsCache = BuildHeaderUnits(today, culture);
            return _headerUnitsCache;
        }
    }

    private IReadOnlyList<GanttHeaderUnit> BuildHeaderUnits(DateOnly today, CultureInfo culture)
    {
        if (_view == GanttView.Day)
        {
            var weekend = IsWeekend(_anchor);
            var hours = new List<GanttHeaderUnit>(24);
            for (var hour = 0; hour < 24; hour++)
            {
                hours.Add(new GanttHeaderUnit(
                    _anchor,
                    hour,
                    string.Empty,
                    hour.ToString("00", CultureInfo.InvariantCulture),
                    weekend,
                    _anchor == today,
                    true));
            }

            return hours;
        }

        var units = new List<GanttHeaderUnit>(TotalDays);
        for (var index = 0; index < TotalDays; index++)
        {
            var date = RangeStart.AddDays(index);
            units.Add(new GanttHeaderUnit(
                date,
                index,
                date.ToString("ddd", culture),
                date.Day.ToString(culture),
                IsWeekend(date),
                date == today,
                false));
        }

        return units;
    }

    /// <summary>The top header row: months for a week, week chunks for a month.</summary>
    private IReadOnlyList<GanttHeaderGroup> HeaderGroups
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var culture = EffectiveCulture;
            if (_headerGroupsCache is not null
                && _headerGroupsView == _view
                && _headerGroupsAnchor == _anchor
                && ReferenceEquals(_headerGroupsCulture, culture)
                && _headerGroupsToday == today)
            {
                return _headerGroupsCache;
            }

            _headerGroupsView = _view;
            _headerGroupsAnchor = _anchor;
            _headerGroupsCulture = culture;
            _headerGroupsToday = today;
            _headerGroupsCache = BuildHeaderGroups(culture);
            return _headerGroupsCache;
        }
    }

    private IReadOnlyList<GanttHeaderGroup> BuildHeaderGroups(CultureInfo culture)
    {
        if (_view == GanttView.Day)
        {
            return [new GanttHeaderGroup(_anchor.ToString("dddd, d MMMM yyyy", culture), 24)];
        }

        var units = HeaderUnits;
        var groups = new List<GanttHeaderGroup>();
        if (_view == GanttView.Week)
        {
            var index = 0;
            while (index < units.Count)
            {
                var month = units[index].Date;
                var span = 1;
                while (index + span < units.Count
                    && units[index + span].Date.Month == month.Month
                    && units[index + span].Date.Year == month.Year)
                {
                    span++;
                }

                groups.Add(new GanttHeaderGroup(month.ToString("MMMM yyyy", culture), span));
                index += span;
            }

            return groups;
        }

        for (var start = 0; start < units.Count; start += 7)
        {
            var last = Math.Min(units.Count - 1, start + 6);
            groups.Add(new GanttHeaderGroup(
                $"{units[start].Date.Day.ToString(culture)}–{units[last].Date.Day.ToString(culture)}",
                last - start + 1));
        }

        return groups;
    }

    private double? TodayFraction
    {
        get
        {
            if (!ShowToday)
            {
                return null;
            }

            var today = DateOnly.FromDateTime(DateTime.Today);
            if (today < RangeStart || today >= RangeEnd)
            {
                return null;
            }

            return (today.DayNumber - RangeStart.DayNumber) * 100d / TotalDays;
        }
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _tasksReference = Tasks;
        _tasks.AddRange(Tasks);
        _anchor = Anchor;
        _view = View;
        _lastAnchorParameter = Anchor;
        _lastViewParameter = View;
    }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (!ReferenceEquals(Tasks, _tasksReference))
        {
            _tasksReference = Tasks;
            _tasks.Clear();
            _tasks.AddRange(Tasks);
            _tasksVersion++;
        }

        if (!ReferenceEquals(LoadData, _loadDataSource))
        {
            var switchedSource = (LoadData is null) != (_loadDataSource is null);
            _loadDataSource = LoadData;
            if (switchedSource)
            {
                _loadedSignature = null;
                _tasksVersion++;
                _taskClickHandlers.Clear();
            }
        }

        if (Anchor != _lastAnchorParameter)
        {
            _lastAnchorParameter = Anchor;
            _anchor = Anchor;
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
    public async Task SetViewAsync(GanttView view)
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

    /// <summary>Moves the anchor date, raises <see cref="AnchorChanged"/> and reloads server data.</summary>
    /// <param name="anchor">The new anchor date.</param>
    public async Task SetAnchorAsync(DateOnly anchor)
    {
        if (_disposed || _anchor == anchor)
        {
            return;
        }

        _anchor = anchor;
        await AnchorChanged.InvokeAsync(anchor);
        await EnsureLoadedAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Steps the anchor by one view period and raises <see cref="AnchorChanged"/>.</summary>
    /// <param name="direction"><c>-1</c> for the previous period, <c>1</c> for the next one.</param>
    public async Task NavigateAsync(int direction)
    {
        if (_disposed || direction == 0)
        {
            return;
        }

        await SetAnchorAsync(StepDate(Math.Sign(direction)));
    }

    /// <summary>Jumps to today and raises <see cref="AnchorChanged"/>.</summary>
    public async Task GoToTodayAsync()
    {
        await SetAnchorAsync(DateOnly.FromDateTime(DateTime.Today));
    }

    /// <summary>Moves a task and raises <see cref="TaskMoved"/>.</summary>
    /// <param name="id">The task identifier.</param>
    /// <param name="start">The proposed inclusive start.</param>
    /// <param name="end">The proposed exclusive end.</param>
    public async Task MoveAsync(string id, DateOnly start, DateOnly end)
    {
        if (_disposed || !Editable)
        {
            return;
        }

        var task = FindTask(id);
        if (task is null || task.ReadOnly)
        {
            return;
        }

        var duration = Math.Max(1, task.EffectiveEnd.DayNumber - task.Start.DayNumber);
        if (end <= start)
        {
            end = start.AddDays(duration);
        }

        var updated = Copy(task, start, end);
        Replace(task, updated);

        await TaskMoved.InvokeAsync(new GanttTaskMove(
            task,
            task.Start,
            task.EffectiveEnd,
            start,
            end));
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Resizes a task edge and raises <see cref="TaskResized"/>.</summary>
    /// <param name="id">The task identifier.</param>
    /// <param name="start">The proposed inclusive start.</param>
    /// <param name="end">The proposed exclusive end.</param>
    /// <param name="edge">The edge that was dragged.</param>
    public async Task ResizeAsync(string id, DateOnly start, DateOnly end, GanttResizeEdge edge)
    {
        if (_disposed || !Editable || !Resizable)
        {
            return;
        }

        var task = FindTask(id);
        if (task is null || task.ReadOnly)
        {
            return;
        }

        if (edge == GanttResizeEdge.Start)
        {
            end = task.EffectiveEnd;
            if (start >= end)
            {
                return;
            }
        }
        else
        {
            start = task.Start;
            if (end <= start)
            {
                return;
            }
        }

        var updated = Copy(task, start, end);
        Replace(task, updated);

        await TaskResized.InvokeAsync(new GanttTaskResize(
            task,
            edge,
            task.Start,
            task.EffectiveEnd,
            start,
            end));
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The JS entry point: <c>invokeMethodAsync("OnMoveAsync", id, start, end)</c>.</summary>
    /// <param name="id">The task identifier.</param>
    /// <param name="start">The proposed ISO-8601 start day.</param>
    /// <param name="end">The proposed ISO-8601 exclusive end day.</param>
    [JSInvokable]
    public async Task OnMoveAsync(string id, string start, string end)
    {
        if (TryParseDay(start, out var from) && TryParseDay(end, out var to))
        {
            await MoveAsync(id, from, to);
        }
    }

    /// <summary>The JS entry point: <c>invokeMethodAsync("OnResizeAsync", id, start, end, edge)</c>.</summary>
    /// <param name="id">The task identifier.</param>
    /// <param name="start">The proposed ISO-8601 start day.</param>
    /// <param name="end">The proposed ISO-8601 exclusive end day.</param>
    /// <param name="edge"><c>start</c> or <c>end</c>.</param>
    [JSInvokable]
    public async Task OnResizeAsync(string id, string start, string end, string edge)
    {
        if (TryParseDay(start, out var from) && TryParseDay(end, out var to))
        {
            await ResizeAsync(
                id,
                from,
                to,
                string.Equals(edge, "start", StringComparison.Ordinal)
                    ? GanttResizeEdge.Start
                    : GanttResizeEdge.End);
        }
    }

    /// <summary>Raises <see cref="TaskClicked"/> for a bar or task-list row.</summary>
    /// <param name="task">The clicked task.</param>
    public async Task ClickTaskAsync(GanttTask task)
    {
        await TaskClicked.InvokeAsync(task);
    }

    private Func<MouseEventArgs, Task> TaskClickHandler(GanttTask task) =>
        _taskClickHandlers.ForAsync(task, _taskClickDelegate ??= HandleTaskClickAsync);

    private Task HandleTaskClickAsync(GanttTask task, MouseEventArgs args) => ClickTaskAsync(task);

    private Func<MouseEventArgs, Task> ViewClickHandler(GanttView view) =>
        _viewClickHandlers.ForAsync(view, _viewClickDelegate ??= HandleViewClickAsync);

    private Task HandleViewClickAsync(GanttView view, MouseEventArgs args) => SetViewAsync(view);

    private Func<MouseEventArgs, Task> PreviousClickHandler =>
        _previousClickHandler ??= HandlePreviousClick;

    private Func<MouseEventArgs, Task> TodayClickHandler =>
        _todayClickHandler ??= HandleTodayClick;

    private Func<MouseEventArgs, Task> NextClickHandler =>
        _nextClickHandler ??= HandleNextClick;

    private Task HandlePreviousClick(MouseEventArgs args) => NavigateAsync(-1);

    private Task HandleTodayClick(MouseEventArgs args) => GoToTodayAsync();

    private Task HandleNextClick(MouseEventArgs args) => NavigateAsync(1);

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
            await ShadcnJs.InvokeVoidAsync(_module, "bindGantt", _root, _self, new
            {
                view = _view.ToDataValue(),
                editable = Editable,
                resizable = Resizable,
                showToday = ShowToday,
                showDependencies = ShowDependencies,
                days = TotalDays,
                rangeStart = RangeStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                rangeEnd = RangeEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                labels = new
                {
                    moved = "Moved {0}",
                    resized = "Resized {0}",
                    cancelled = "Change cancelled",
                    instructions =
                        "Press Alt with the arrow keys to move the task, Shift with the arrow keys " +
                        "to resize its end, or Alt+Shift with the arrow keys to resize its start.",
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
                await ShadcnJs.InvokeVoidAsync(_module, "unbindGantt", _root);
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

        var args = new GanttLoadArgs(RangeStart, RangeEnd, _view, _anchor);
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
            _tasksVersion++;
            _taskClickHandlers.Clear();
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
        var builder = new StringBuilder(64 + (CurrentTasks.Count * 40));
        builder.Append(_view.ToDataValue())
            .Append('|')
            .Append(_anchor.ToString("yyyyMMdd", CultureInfo.InvariantCulture))
            .Append(Editable ? "|1" : "|0")
            .Append(Resizable ? "1" : "0")
            .Append(ShowToday ? "1" : "0")
            .Append(ShowDependencies ? "1" : "0")
            .Append(TotalDays.ToString(CultureInfo.InvariantCulture));

        foreach (var task in CurrentTasks)
        {
            builder.Append('|')
                .Append(task.Id)
                .Append(':')
                .Append(task.Start.DayNumber.ToString(CultureInfo.InvariantCulture))
                .Append(':')
                .Append(task.EffectiveEnd.DayNumber.ToString(CultureInfo.InvariantCulture))
                .Append(':')
                .Append(task.Progress.ToString("0.###", CultureInfo.InvariantCulture))
                .Append(task.ReadOnly ? ":1" : ":0");
        }

        return builder.ToString();
    }

    private GanttTask? FindTask(string id)
    {
        foreach (var task in CurrentTasks)
        {
            if (string.Equals(task.Id, id, StringComparison.Ordinal))
            {
                return task;
            }
        }

        return null;
    }

    private void Replace(GanttTask original, GanttTask updated)
    {
        var list = LoadData is null ? _tasks : _loaded;
        var index = list.IndexOf(original);
        if (index >= 0)
        {
            list[index] = updated;
            _tasksVersion++;
            _taskClickHandlers.Clear();
        }
    }

    private static GanttTask Copy(GanttTask source, DateOnly start, DateOnly end) => new()
    {
        Id = source.Id,
        Title = source.Title,
        Start = start,
        End = end,
        Progress = source.Progress,
        Color = source.Color,
        GroupId = source.GroupId,
        Dependencies = source.Dependencies,
        Milestone = source.Milestone,
        ReadOnly = source.ReadOnly,
        Data = source.Data,
    };

    private static DateOnly WeekStart(DateOnly date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private static bool IsWeekend(DateOnly date) =>
        date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    private static bool TryParseDay(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(
            value,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date);

    private DateOnly StepDate(int direction) => _view switch
    {
        GanttView.Day => _anchor.AddDays(direction),
        GanttView.Week => _anchor.AddDays(7 * direction),
        _ => _anchor.AddMonths(direction),
    };

    private IReadOnlyList<GanttRow> BuildRows()
    {
        var culture = EffectiveCulture;
        if (_rowsCache is not null
            && _rowsVersion == _tasksVersion
            && _rowsView == _view
            && _rowsAnchor == _anchor
            && ReferenceEquals(_rowsCulture, culture)
            && _rowsEditable == Editable)
        {
            return _rowsCache;
        }

        _rowsVersion = _tasksVersion;
        _rowsView = _view;
        _rowsAnchor = _anchor;
        _rowsCulture = culture;
        _rowsEditable = Editable;

        var rows = new List<GanttRow>(CurrentTasks.Count + 4);
        var top = 0d;
        string? currentGroup = null;

        foreach (var task in CurrentTasks)
        {
            var group = string.IsNullOrWhiteSpace(task.GroupId) ? null : task.GroupId;
            if (group is not null && !string.Equals(group, currentGroup, StringComparison.Ordinal))
            {
                rows.Add(new GanttRow(null, group, true, top, GroupRowHeight, null, null, false));
                top += GroupRowHeight;
            }

            currentGroup = group;
            var geometry = BarGeometry(task);
            var row = new GanttRow(
                task,
                group,
                false,
                top,
                TaskRowHeight,
                geometry?.Left,
                geometry?.Width,
                task.IsMilestone)
            {
                Meta = TaskMeta(task),
                Aria = BarAria(task),
            };
            row = row with
            {
                BarStyleValue = BarStyle(row),
                BarClassesValue = BarClasses(row),
            };
            rows.Add(row);
            top += TaskRowHeight;
        }

        _rowsCache = rows;
        return rows;
    }

    private (double Left, double Width)? BarGeometry(GanttTask task)
    {
        var startOffset = task.Start.DayNumber - RangeStart.DayNumber;
        if (task.IsMilestone)
        {
            return startOffset < 0 || startOffset > TotalDays
                ? null
                : (startOffset * 100d / TotalDays, 0d);
        }

        var visibleStart = Math.Max(0, startOffset);
        var visibleEnd = Math.Min(TotalDays, task.EffectiveEnd.DayNumber - RangeStart.DayNumber);
        return visibleEnd <= visibleStart
            ? null
            : (visibleStart * 100d / TotalDays, (visibleEnd - visibleStart) * 100d / TotalDays);
    }

    private string BarColor(GanttTask task) =>
        string.IsNullOrWhiteSpace(task.Color) ? "var(--primary)" : task.Color;

    private string BarStyle(GanttRow row)
    {
        var task = row.Task!;
        var color = BarColor(task);
        var left = Percent(row.Left ?? 0);
        var declarations = new List<string>(9)
        {
            "position: absolute",
            "top: 50%",
            $"left: {left}",
        };

        if (row.Milestone)
        {
            declarations.Add("width: 1.25rem");
            declarations.Add("height: 1.25rem");
            declarations.Add("transform: translate(-50%, -50%)");
            declarations.Add("background-color: transparent");
            declarations.Add("border: 0");
        }
        else
        {
            declarations.Add($"width: max(1.25rem, {Percent(row.Width ?? 0)})");
            declarations.Add("height: 1.5rem");
            declarations.Add("transform: translateY(-50%)");
            declarations.Add($"--gantt-color: {color}");
            declarations.Add($"background-color: color-mix(in oklab, {color} 22%, transparent)");
            declarations.Add($"border-color: color-mix(in oklab, {color} 45%, transparent)");
        }

        declarations.Add(
            "transition: left 180ms ease, width 180ms ease, background-color 180ms ease, " +
            "box-shadow 180ms ease, opacity 180ms ease");
        return string.Join("; ", declarations);
    }

    private string ProgressStyle(GanttTask task)
    {
        var color = BarColor(task);
        var progress = ProgressOf(task);
        return string.Join(
            "; ",
            "position: absolute",
            "inset-block: 0",
            "left: 0",
            $"width: {Percent(progress)}",
            $"background-color: color-mix(in oklab, {color} 45%, transparent)",
            progress >= 100d ? "border-inline-end: 0" : $"border-inline-end: 1px solid color-mix(in oklab, {color} 70%, transparent)");
    }

    private string MilestoneStyle(GanttTask task) => string.Join(
        "; ",
        "width: 0.75rem",
        "height: 0.75rem",
        "transform: rotate(45deg)",
        "border-radius: 2px",
        $"border: 1px solid {BarColor(task)}",
        $"background-color: color-mix(in oklab, {BarColor(task)} 80%, transparent)");

    private string TaskIndent(GanttTask task) =>
        string.IsNullOrWhiteSpace(task.GroupId) ? "padding-inline-start: 0.5rem" : "padding-inline-start: 1.25rem";

    private string TaskDates(GanttTask task) => task.IsMilestone
        ? task.Start.ToString("d MMM", EffectiveCulture)
        : $"{task.Start.ToString("d MMM", EffectiveCulture)} – " +
          $"{(task.EffectiveEnd.AddDays(-1)).ToString("d MMM", EffectiveCulture)}";

    private string TaskMeta(GanttTask task) =>
        $"{TaskDates(task)} · {ProgressOf(task).ToString("0", EffectiveCulture)}%";

    private static double ProgressOf(GanttTask task) =>
        double.IsFinite(task.Progress) ? Math.Clamp(task.Progress, 0d, 100d) : 0d;

    private string BarAria(GanttTask task)
    {
        var when = task.IsMilestone
            ? task.Start.ToString("d MMMM yyyy", EffectiveCulture)
            : $"{task.Start.ToString("d MMMM yyyy", EffectiveCulture)} to " +
              $"{task.EffectiveEnd.AddDays(-1).ToString("d MMMM yyyy", EffectiveCulture)}";
        var progress = ProgressOf(task);
        return progress > 0
            ? $"{task.Title}, {when}, {progress.ToString("0", EffectiveCulture)}% complete"
            : $"{task.Title}, {when}";
    }

    private bool CanDrag(GanttTask task) => Editable && !task.ReadOnly;

    private bool CanResize(GanttTask task) => Editable && Resizable && !task.ReadOnly && !task.IsMilestone;

    private string BarClasses(GanttRow row) => Cx(
        "cn-gantt-bar group absolute flex items-center overflow-hidden rounded-sm border text-xs text-foreground",
        "transition-opacity hover:opacity-90 active:opacity-80",
        "focus-visible:ring-ring focus-visible:ring-2 focus-visible:outline-none",
        row.Milestone ? "justify-center bg-transparent" : "gap-1 px-1.5",
        CanDrag(row.Task!) ? "cursor-pointer" : "cursor-default")!;

    private IReadOnlyList<GanttDependency> BuildDependencies(
        IReadOnlyList<GanttRow> rows,
        double height)
    {
        if (!ShowDependencies || height <= 0)
        {
            return [];
        }

        if (_dependenciesCache is not null
            && ReferenceEquals(_dependenciesRows, rows)
            && _dependenciesHeight == height
            && _dependenciesShow)
        {
            return _dependenciesCache;
        }

        var byId = new Dictionary<string, GanttRow>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row.Task is not null)
            {
                byId[row.Task.Id] = row;
            }
        }

        var edges = new List<GanttDependency>();
        foreach (var row in rows)
        {
            var task = row.Task;
            if (task is null || row.Left is null || task.Dependencies.Count == 0)
            {
                continue;
            }

            var toX = row.Left.Value;
            var toY = (row.Top + (row.Height / 2)) / height * 100d;
            foreach (var dependency in task.Dependencies)
            {
                if (!byId.TryGetValue(dependency, out var source)
                    || source.Task is null
                    || source.Left is null)
                {
                    continue;
                }

                var fromX = source.Left.Value + (source.Width ?? 0);
                var fromY = (source.Top + (source.Height / 2)) / height * 100d;
                edges.Add(new GanttDependency(
                    $"{source.Task.Id}->{task.Id}",
                    source.Task.Id,
                    task.Id,
                    Math.Clamp(fromX, 0d, 100d),
                    fromY,
                    Math.Clamp(toX, 0d, 100d),
                    toY,
                    DependencyPath(fromX, fromY, toX, toY)));
            }
        }

        _dependenciesRows = rows;
        _dependenciesHeight = height;
        _dependenciesShow = true;
        _dependenciesCache = edges;
        return edges;
    }

    private static string DependencyPath(double fromX, double fromY, double toX, double toY)
    {
        var bend = fromX + 0.8;
        if (bend > toX)
        {
            bend = Math.Max(fromX, toX);
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"M {fromX:0.##} {fromY:0.##} L {bend:0.##} {fromY:0.##} " +
            $"L {bend:0.##} {toY:0.##} L {toX:0.##} {toY:0.##}");
    }

    private string Rem(double value) => $"{value.ToString("0.###", CultureInfo.InvariantCulture)}rem";

    private static string Percent(double value) =>
        $"{value.ToString("0.###", CultureInfo.InvariantCulture)}%";

    private string HeaderGroupStyle(GanttHeaderGroup group, int count) => string.Join(
        "; ",
        $"width: {Percent(group.Span * 100d / count)}",
        "border-inline-end: 1px solid var(--border)",
        "overflow: hidden",
        "text-overflow: ellipsis",
        "white-space: nowrap");

    private string HeaderUnitStyle(GanttHeaderUnit unit, int count)
    {
        var declarations = new List<string>(4)
        {
            $"width: {Percent(100d / count)}",
            "border-inline-end: 1px solid var(--border)",
        };

        if (unit.Today)
        {
            declarations.Add("background-color: color-mix(in oklab, var(--accent) 75%, transparent)");
        }
        else if (unit.Weekend)
        {
            declarations.Add("background-color: color-mix(in oklab, var(--muted) 55%, transparent)");
        }

        return string.Join("; ", declarations);
    }

    private static string WeekendStyle(int index, int count) => string.Join(
        "; ",
        "position: absolute",
        "top: 0",
        "bottom: 0",
        $"left: {Percent(index * 100d / count)}",
        $"width: {Percent(100d / count)}",
        "background-color: color-mix(in oklab, var(--muted) 55%, transparent)",
        "pointer-events: none");

    private static string TodayStyle(double fraction) => string.Join(
        "; ",
        "position: absolute",
        "top: 0",
        "bottom: 0",
        $"left: {Percent(fraction)}",
        "width: 2px",
        "background-color: var(--destructive)",
        "pointer-events: none");

    private string TimelineRowStyle(GanttRow row)
    {
        var background = row.IsGroup
            ? "background-color: color-mix(in oklab, var(--muted) 35%, transparent)"
            : "background-color: transparent";
        return string.Join(
            "; ",
            "position: relative",
            $"height: {Rem(row.Height)}",
            "border-bottom: 1px solid var(--border)",
            background);
    }

    private string DependencyMarkerId => $"{ElementId}-arrow";

    private string ViewButtonClasses(bool active) => Cx(
        "cn-gantt-view rounded-md border border-border px-2 py-1 text-xs transition-colors",
        active ? "bg-primary text-primary-foreground" : "bg-background text-foreground")!;

    private string TaskButtonClasses() => Cx(
        "cn-gantt-task flex w-full flex-col justify-center gap-0.5 border-0 bg-transparent text-left text-sm text-foreground transition-colors",
        "hover:bg-accent focus-visible:bg-accent focus-visible:outline-none")!;

    private sealed record GanttRow(
        GanttTask? Task,
        string? GroupId,
        bool IsGroup,
        double Top,
        double Height,
        double? Left,
        double? Width,
        bool Milestone)
    {
        public string? Meta { get; init; }

        public string? Aria { get; init; }

        public string? BarStyleValue { get; init; }

        public string? BarClassesValue { get; init; }
    }

    private sealed record GanttHeaderUnit(
        DateOnly Date,
        int Index,
        string Caption,
        string Label,
        bool Weekend,
        bool Today,
        bool IsHour);

    private sealed record GanttHeaderGroup(string Label, int Span);

    private sealed record GanttDependency(
        string Key,
        string FromId,
        string ToId,
        double FromX,
        double FromY,
        double ToX,
        double ToY,
        string Path);
}
