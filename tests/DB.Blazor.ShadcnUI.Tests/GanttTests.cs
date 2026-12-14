using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="Gantt"/> contract: the task list, the day/week/month headers, bars,
/// milestones, progress, weekend shading, the today marker, dependency arrows, click/move/resize
/// callbacks, the asynchronous data adapter and the JS module lifecycle.
/// </summary>
public class GanttTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-gantt.js";

    private static readonly DateOnly Anchor = new(2026, 12, 14);

    public GanttTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static GanttTask TaskItem(
        string id,
        int startDay,
        int endDay = 0,
        double progress = 0,
        string? group = null,
        bool milestone = false,
        bool readOnly = false,
        params string[] dependencies) => new()
    {
        Id = id,
        Title = id,
        Start = new DateOnly(2026, 12, startDay),
        End = endDay == 0 ? default : new DateOnly(2026, 12, endDay),
        Progress = progress,
        GroupId = group,
        Milestone = milestone,
        ReadOnly = readOnly,
        Dependencies = dependencies,
        Color = "var(--primary)",
    };

    private static readonly GanttTask[] Sample =
    [
        TaskItem("research", 1, 6, 100, "Discovery"),
        TaskItem("design", 5, 12, 70, "Discovery", dependencies: ["research"]),
        TaskItem("build", 10, 20, 45, "Delivery", dependencies: ["design"]),
        TaskItem("review", 15, 17, 10, "Delivery", dependencies: ["build"]),
        TaskItem("test", 18, 24, 0, "Delivery", dependencies: ["build"]),
        TaskItem("launch", 24, milestone: true, group: "Delivery", dependencies: ["test"]),
    ];

    private IRenderedComponent<Gantt> RenderGantt(
        Action<ComponentParameterCollectionBuilder<Gantt>>? configure = null,
        DateOnly? anchor = null)
    {
        return Render<Gantt>(parameters =>
        {
            parameters.Add(gantt => gantt.Tasks, Sample);
            parameters.Add(gantt => gantt.Anchor, anchor ?? Anchor);
            parameters.Add(gantt => gantt.Culture, CultureInfo.InvariantCulture);
            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public void Gantt_MonthRendersTheTaskListAndTimelineHeader()
    {
        var cut = RenderGantt();

        var root = cut.Find("[data-slot='gantt']");
        Assert.Equal("month", root.GetAttribute("data-view"));
        Assert.Equal("Gantt chart", root.GetAttribute("aria-label"));
        Assert.Equal("group", root.GetAttribute("role"));

        Assert.Contains("December 2026", cut.Find("[data-slot='gantt-title']").TextContent);
        Assert.Equal(2, cut.FindAll("[data-slot='gantt-group-row']").Count);
        Assert.Equal(6, cut.FindAll("[data-slot='gantt-task']").Count);
        Assert.Equal(31, cut.FindAll("[data-slot='gantt-header-unit']").Count);
        Assert.Equal(5, cut.FindAll("[data-slot='gantt-header-group']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='gantt-header']").Count);
    }

    [Fact]
    public void Gantt_BarsCarryTheirDatesProgressAndTitle()
    {
        var cut = RenderGantt();

        var bars = cut.FindAll("[data-slot='gantt-bar']");
        Assert.Equal(6, bars.Count);

        var research = cut.Find("[data-slot='gantt-bar'][data-task-id='research']");
        Assert.Equal("2026-12-01", research.GetAttribute("data-start"));
        Assert.Equal("2026-12-06", research.GetAttribute("data-end"));
        Assert.Equal("100", research.GetAttribute("data-progress"));
        Assert.Contains("research", research.TextContent);

        var fill = research.QuerySelector("[data-slot='gantt-bar-progress']");
        Assert.NotNull(fill);
        Assert.Contains("width: 100%", fill!.GetAttribute("style"));
    }

    [Fact]
    public void Gantt_MilestoneRendersADiamondInsteadOfABarBody()
    {
        var cut = RenderGantt();

        var milestone = cut.Find("[data-slot='gantt-bar'][data-task-id='launch']");
        Assert.Equal("true", milestone.GetAttribute("data-milestone"));
        Assert.NotNull(milestone.QuerySelector("[data-slot='gantt-bar-milestone']"));
        Assert.Null(milestone.QuerySelector("[data-slot='gantt-bar-progress']"));
        Assert.Null(milestone.QuerySelector("[data-slot='gantt-resize']"));
    }

    [Fact]
    public void Gantt_WeekShowsSevenDayUnitsAndOnlyTheVisibleBars()
    {
        var cut = RenderGantt(parameters => parameters.Add(gantt => gantt.View, GanttView.Week));

        Assert.Equal("week", cut.Find("[data-slot='gantt']").GetAttribute("data-view"));
        Assert.Equal(7, cut.FindAll("[data-slot='gantt-header-unit']").Count);
        Assert.Equal(3, cut.FindAll("[data-slot='gantt-bar']").Count);
        Assert.Single(cut.FindAll("[data-slot='gantt-header-group']"));
        Assert.Contains("14", cut.Find("[data-slot='gantt-header-unit']").GetAttribute("data-date"));
    }

    [Fact]
    public void Gantt_DayShowsTwentyFourHourUnits()
    {
        var cut = RenderGantt(parameters => parameters
            .Add(gantt => gantt.View, GanttView.Day),
            new DateOnly(2026, 12, 16));

        Assert.Equal("day", cut.Find("[data-slot='gantt']").GetAttribute("data-view"));
        Assert.Equal(24, cut.FindAll("[data-slot='gantt-header-unit']").Count);
        Assert.Equal("00", cut.Find("[data-slot='gantt-header-unit'][data-hour='00']").GetAttribute("data-hour"));
        Assert.Equal("23", cut.Find("[data-slot='gantt-header-unit'][data-hour='23']").GetAttribute("data-hour"));
        Assert.Contains("Wednesday", cut.Find("[data-slot='gantt-title']").TextContent);
        Assert.Equal(2, cut.FindAll("[data-slot='gantt-bar']").Count);
    }

    [Fact]
    public void Gantt_ViewButtonsSwitchTheViewAndRaiseTheCallback()
    {
        GanttView? changed = null;
        var cut = RenderGantt(parameters => parameters.Add(gantt => gantt.ViewChanged, view => changed = view));

        cut.Find("[data-slot='gantt-view-option'][data-view='week']").Click();

        Assert.Equal(GanttView.Week, changed);
        Assert.Equal("week", cut.Find("[data-slot='gantt']").GetAttribute("data-view"));
        Assert.Equal("true", cut.Find("[data-slot='gantt-view-option'][data-view='week']").GetAttribute("aria-pressed"));
        Assert.Equal(7, cut.FindAll("[data-slot='gantt-header-unit']").Count);
    }

    [Fact]
    public void Gantt_NavigationStepsByTheViewPeriodAndRaisesTheCallback()
    {
        DateOnly? changed = null;
        var cut = RenderGantt(parameters => parameters
            .Add(gantt => gantt.View, GanttView.Week)
            .Add(gantt => gantt.AnchorChanged, anchor => changed = anchor));

        cut.Find("button[aria-label='Next period']").Click();
        Assert.Equal(new DateOnly(2026, 12, 21), changed);
        Assert.Contains("21", cut.Find("[data-slot='gantt-title']").TextContent);

        cut.Find("button[aria-label='Previous period']").Click();
        Assert.Equal(Anchor, cut.Instance.CurrentAnchor);
    }

    [Fact]
    public void Gantt_TodayButtonJumpsToToday()
    {
        DateOnly? changed = null;

        // Pin the starting anchor away from today: "Today" is a no-op (and raises no event) when the
        // chart already sits on it, so the default fixed anchor makes this test fail on that date.
        var cut = RenderGantt(
            parameters => parameters
                .Add(gantt => gantt.AnchorChanged, anchor => changed = anchor),
            anchor: DateOnly.FromDateTime(DateTime.Today).AddDays(-10));

        cut.Find("button.cn-gantt-today").Click();

        var today = DateOnly.FromDateTime(DateTime.Today);
        Assert.Equal(today, changed);
        Assert.Equal(today, cut.Instance.CurrentAnchor);
    }

    [Fact]
    public void Gantt_WeekendsAreShadedInTheHeaderAndTheTrack()
    {
        var cut = RenderGantt();

        var weekend = cut.Find("[data-slot='gantt-header-unit'][data-weekend='true']");
        Assert.Equal("2026-12-05", weekend.GetAttribute("data-date"));
        Assert.NotEmpty(cut.FindAll("[data-slot='gantt-weekend']"));
    }

    [Fact]
    public void Gantt_TodayMarkerIsConditional()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var visible = Render<Gantt>(parameters => parameters
            .Add(gantt => gantt.Tasks, Sample)
            .Add(gantt => gantt.Anchor, new DateOnly(today.Year, today.Month, 1))
            .Add(gantt => gantt.Culture, CultureInfo.InvariantCulture));

        var marker = visible.Find("[data-slot='gantt-today']");
        Assert.Equal(today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), marker.GetAttribute("data-date"));

        var hidden = Render<Gantt>(parameters => parameters
            .Add(gantt => gantt.Tasks, Sample)
            .Add(gantt => gantt.Anchor, new DateOnly(today.Year, today.Month, 1))
            .Add(gantt => gantt.ShowToday, false));

        Assert.Empty(hidden.FindAll("[data-slot='gantt-today']"));
    }

    [Fact]
    public void Gantt_DependencyArrowsConnectVisibleTasks()
    {
        var cut = RenderGantt();

        Assert.Equal(5, cut.FindAll("[data-slot='gantt-dependency']").Count);
        var edge = cut.Find("[data-slot='gantt-dependency'][data-from='research'][data-to='design']");
        Assert.Contains("M ", edge.QuerySelector("path")!.GetAttribute("d"));

        var without = RenderGantt(parameters => parameters.Add(gantt => gantt.ShowDependencies, false));
        Assert.Empty(without.FindAll("[data-slot='gantt-dependency']"));
    }

    [Fact]
    public void Gantt_ClickRaisesTaskClickedFromBarsAndRows()
    {
        var clicked = new List<string>();
        var cut = RenderGantt(parameters => parameters
            .Add(gantt => gantt.TaskClicked, task => clicked.Add(task.Id)));

        cut.Find("[data-slot='gantt-bar'][data-task-id='design']").Click();
        cut.Find("[data-slot='gantt-task'][data-task-id='build']").Click();

        Assert.Equal(["design", "build"], clicked);
    }

    [Fact]
    public async Task Gantt_MoveUpdatesTheTaskAndRaisesTheCallback()
    {
        GanttTaskMove? moved = null;
        var cut = RenderGantt(parameters => parameters
            .Add(gantt => gantt.Editable, true)
            .Add(gantt => gantt.TaskMoved, value => moved = value));

        await cut.InvokeAsync(() => cut.Instance.MoveAsync(
            "review",
            new DateOnly(2026, 12, 16),
            new DateOnly(2026, 12, 18)));

        Assert.NotNull(moved);
        Assert.Equal("review", moved!.Task.Id);
        Assert.Equal(new DateOnly(2026, 12, 15), moved.OldStart);
        Assert.Equal(new DateOnly(2026, 12, 17), moved.OldEnd);
        Assert.Equal(new DateOnly(2026, 12, 16), moved.Start);
        Assert.Equal(new DateOnly(2026, 12, 18), moved.End);

        var bar = cut.Find("[data-slot='gantt-bar'][data-task-id='review']");
        Assert.Equal("2026-12-16", bar.GetAttribute("data-start"));
        Assert.Equal("2026-12-18", bar.GetAttribute("data-end"));
    }

    [Fact]
    public async Task Gantt_MoveKeepsTheDurationWhenTheEndIsNotAfterTheStart()
    {
        GanttTaskMove? moved = null;
        var cut = RenderGantt(parameters => parameters
            .Add(gantt => gantt.Editable, true)
            .Add(gantt => gantt.TaskMoved, value => moved = value));

        await cut.InvokeAsync(() => cut.Instance.MoveAsync(
            "review",
            new DateOnly(2026, 12, 16),
            new DateOnly(2026, 12, 16)));

        Assert.NotNull(moved);
        Assert.Equal(new DateOnly(2026, 12, 16), moved!.Start);
        Assert.Equal(new DateOnly(2026, 12, 18), moved.End);
    }

    [Fact]
    public async Task Gantt_MoveIsIgnoredWhenTheChartOrTheTaskIsReadOnly()
    {
        var moves = 0;
        var cut = RenderGantt(parameters => parameters
            .Add(gantt => gantt.TaskMoved, _ => moves++));

        await cut.InvokeAsync(() => cut.Instance.MoveAsync(
            "review",
            new DateOnly(2026, 12, 16),
            new DateOnly(2026, 12, 18)));
        Assert.Equal(0, moves);
        Assert.Equal("2026-12-15", cut.Find("[data-slot='gantt-bar'][data-task-id='review']").GetAttribute("data-start"));

        var locked = Render<Gantt>(parameters => parameters
            .Add(gantt => gantt.Tasks, new[] { TaskItem("locked", 15, 17, readOnly: true) })
            .Add(gantt => gantt.Anchor, Anchor)
            .Add(gantt => gantt.Editable, true)
            .Add(gantt => gantt.TaskMoved, _ => moves++));

        await locked.InvokeAsync(() => locked.Instance.MoveAsync(
            "locked",
            new DateOnly(2026, 12, 16),
            new DateOnly(2026, 12, 18)));
        Assert.Equal(0, moves);
    }

    [Fact]
    public async Task Gantt_ResizeUpdatesTheEdgeAndRaisesTheCallback()
    {
        GanttTaskResize? resized = null;
        var cut = RenderGantt(parameters => parameters
            .Add(gantt => gantt.Editable, true)
            .Add(gantt => gantt.Resizable, true)
            .Add(gantt => gantt.TaskResized, value => resized = value));

        await cut.InvokeAsync(() => cut.Instance.ResizeAsync(
            "review",
            new DateOnly(2026, 12, 15),
            new DateOnly(2026, 12, 19),
            GanttResizeEdge.End));

        Assert.NotNull(resized);
        Assert.Equal(GanttResizeEdge.End, resized!.Edge);
        Assert.Equal(new DateOnly(2026, 12, 15), resized.Start);
        Assert.Equal(new DateOnly(2026, 12, 19), resized.End);
        Assert.Equal("2026-12-19", cut.Find("[data-slot='gantt-bar'][data-task-id='review']").GetAttribute("data-end"));

        await cut.InvokeAsync(() => cut.Instance.ResizeAsync(
            "review",
            new DateOnly(2026, 12, 13),
            new DateOnly(2026, 12, 19),
            GanttResizeEdge.Start));

        Assert.Equal(new DateOnly(2026, 12, 13), resized!.Start);
        Assert.Equal(new DateOnly(2026, 12, 19), resized.End);
        Assert.Equal("2026-12-13", cut.Find("[data-slot='gantt-bar'][data-task-id='review']").GetAttribute("data-start"));
    }

    [Fact]
    public async Task Gantt_ResizeIsIgnoredWithoutTheResizableFlagAndRejectsInvertedRanges()
    {
        var resizes = 0;
        var cut = RenderGantt(parameters => parameters
            .Add(gantt => gantt.Editable, true)
            .Add(gantt => gantt.TaskResized, _ => resizes++));

        await cut.InvokeAsync(() => cut.Instance.ResizeAsync(
            "review",
            new DateOnly(2026, 12, 15),
            new DateOnly(2026, 12, 19),
            GanttResizeEdge.End));
        Assert.Equal(0, resizes);

        var enabled = RenderGantt(parameters => parameters
            .Add(gantt => gantt.Editable, true)
            .Add(gantt => gantt.Resizable, true)
            .Add(gantt => gantt.TaskResized, _ => resizes++));

        await enabled.InvokeAsync(() => enabled.Instance.ResizeAsync(
            "review",
            new DateOnly(2026, 12, 15),
            new DateOnly(2026, 12, 15),
            GanttResizeEdge.End));
        Assert.Equal(0, resizes);
    }

    [Fact]
    public async Task Gantt_JsInvokablesParseDaysAndRouteTheGesture()
    {
        GanttTaskMove? moved = null;
        GanttTaskResize? resized = null;
        var cut = RenderGantt(parameters => parameters
            .Add(gantt => gantt.Editable, true)
            .Add(gantt => gantt.Resizable, true)
            .Add(gantt => gantt.TaskMoved, value => moved = value)
            .Add(gantt => gantt.TaskResized, value => resized = value));

        await cut.InvokeAsync(() => cut.Instance.OnMoveAsync("review", "2026-12-16", "2026-12-18"));
        Assert.Equal(new DateOnly(2026, 12, 16), moved!.Start);

        await cut.InvokeAsync(() => cut.Instance.OnResizeAsync("review", "2026-12-16", "2026-12-20", "end"));
        Assert.NotNull(resized);
        Assert.Equal(GanttResizeEdge.End, resized!.Edge);
        Assert.Equal(new DateOnly(2026, 12, 20), resized.End);
    }

    [Fact]
    public void Gantt_LoadDataRequestsTheVisibleRangeAndRendersTheResult()
    {
        GanttLoadArgs? requested = null;
        var cut = Render<Gantt>(parameters => parameters
            .Add(gantt => gantt.Anchor, Anchor)
            .Add(gantt => gantt.View, GanttView.Month)
            .Add(gantt => gantt.Culture, CultureInfo.InvariantCulture)
            .Add(gantt => gantt.LoadData, args =>
            {
                requested = args;
                return Task.FromResult<IReadOnlyList<GanttTask>>(Sample);
            }));

        cut.WaitForAssertion(() => Assert.NotNull(requested));
        Assert.Equal(new DateOnly(2026, 12, 1), requested!.RangeStart);
        Assert.Equal(new DateOnly(2027, 1, 1), requested.RangeEnd);
        Assert.Equal(GanttView.Month, requested.View);
        Assert.Equal(Anchor, requested.Anchor);
        Assert.Equal(6, cut.Instance.CurrentTasks.Count);
        Assert.Equal(6, cut.FindAll("[data-slot='gantt-bar']").Count);
    }

    [Fact]
    public void Gantt_LoadDataIsNotRepeatedForTheSameRange()
    {
        var calls = 0;
        var cut = Render<Gantt>(parameters => parameters
            .Add(gantt => gantt.Anchor, Anchor)
            .Add(gantt => gantt.LoadData, _ =>
            {
                calls++;
                return Task.FromResult<IReadOnlyList<GanttTask>>(Sample);
            }));

        cut.WaitForAssertion(() => Assert.Equal(1, calls));

        cut.Render(parameters => parameters
            .Add(gantt => gantt.Anchor, Anchor)
            .Add(gantt => gantt.LoadData, _ =>
            {
                calls++;
                return Task.FromResult<IReadOnlyList<GanttTask>>(Sample);
            }));

        Assert.Equal(1, calls);
    }

    [Fact]
    public void Gantt_EmptyChartRendersTheEmptyState()
    {
        var cut = Render<Gantt>(parameters => parameters
            .Add(gantt => gantt.Tasks, Array.Empty<GanttTask>())
            .Add(gantt => gantt.Anchor, Anchor));

        Assert.Contains("No tasks.", cut.Find("[data-slot='gantt-empty']").TextContent);
        Assert.Empty(cut.FindAll("[data-slot='gantt-bar']"));
        Assert.Equal(31, cut.FindAll("[data-slot='gantt-header-unit']").Count);
    }

    [Fact]
    public void Gantt_MergesTheClassStyleAndAdditionalAttributes()
    {
        var cut = Render<Gantt>(parameters => parameters
            .Add(gantt => gantt.Tasks, Sample)
            .Add(gantt => gantt.Anchor, Anchor)
            .Add(gantt => gantt.Class, "custom-gantt")
            .Add(gantt => gantt.Style, "opacity: 0.5")
            .AddUnmatched("data-testid", "plan"));

        var root = cut.Find("[data-slot='gantt']");
        Assert.Contains("custom-gantt", root.GetAttribute("class"));
        Assert.Contains("opacity: 0.5", root.GetAttribute("style"));
        Assert.Equal("plan", root.GetAttribute("data-testid"));
    }

    [Fact]
    public async Task Gantt_BindsTheModuleAndUnbindsOnDispose()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindGantt");
        module.SetupVoid("unbindGantt");

        var cut = RenderGantt(parameters => parameters
            .Add(gantt => gantt.Editable, true)
            .Add(gantt => gantt.Resizable, true));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindGantt"]));

        var bind = Assert.Single(module.Invocations["bindGantt"]);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<Gantt>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        Assert.Equal(31, options.GetType().GetProperty("days")!.GetValue(options));
        Assert.Equal(true, options.GetType().GetProperty("editable")!.GetValue(options));
        Assert.Equal(true, options.GetType().GetProperty("resizable")!.GetValue(options));

        await cut.Instance.DisposeAsync();
        Assert.Single(module.Invocations["unbindGantt"]);
    }

    [Fact]
    public void GanttTask_ComputesTheMilestoneAndEffectiveEnd()
    {
        var milestone = TaskItem("m", 10, milestone: true);
        Assert.True(milestone.IsMilestone);
        Assert.Equal(new DateOnly(2026, 12, 11), milestone.EffectiveEnd);

        var open = TaskItem("open", 10);
        Assert.True(open.IsMilestone);
        Assert.Equal(new DateOnly(2026, 12, 11), open.EffectiveEnd);

        var range = TaskItem("range", 10, 13);
        Assert.False(range.IsMilestone);
        Assert.Equal(new DateOnly(2026, 12, 13), range.EffectiveEnd);
    }
}
