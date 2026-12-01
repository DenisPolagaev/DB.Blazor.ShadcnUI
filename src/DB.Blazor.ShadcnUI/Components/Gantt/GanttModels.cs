namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The timeline granularity a <see cref="Gantt"/> renders.</summary>
public enum GanttView
{
    /// <summary>One day as twenty-four hour columns.</summary>
    Day,

    /// <summary>The seven days of the week that contains the anchor date.</summary>
    Week,

    /// <summary>Every day of the month that contains the anchor date.</summary>
    Month,
}

/// <summary>Maps <see cref="GanttView"/> onto the <c>data-view</c> attribute and its button label.</summary>
public static class GanttViewNames
{
    /// <summary><c>day</c>, <c>week</c> or <c>month</c>.</summary>
    /// <param name="view">The view to encode.</param>
    public static string ToDataValue(this GanttView view) => view switch
    {
        GanttView.Day => "day",
        GanttView.Week => "week",
        _ => "month",
    };

    /// <summary>The human-readable view name used by the toolbar.</summary>
    /// <param name="view">The view to label.</param>
    public static string ToLabel(this GanttView view) => view switch
    {
        GanttView.Day => "Day",
        GanttView.Week => "Week",
        _ => "Month",
    };
}

/// <summary>
/// One bar of a <see cref="Gantt"/>.
/// </summary>
/// <remarks>
/// <para><see cref="Start"/> is inclusive and <see cref="End"/> is exclusive, matching the
/// <see cref="EventCalendar"/> model: a task from 1 December to 3 December occupies two days.</para>
/// <para>A task is a milestone when <see cref="Milestone"/> is <c>true</c> or when
/// <see cref="End"/> is not after <see cref="Start"/>; the timeline then draws a diamond on
/// <see cref="Start"/> instead of a bar.</para>
/// </remarks>
public sealed class GanttTask
{
    /// <summary>A stable identifier, unique across the chart and rendered as <c>data-task-id</c>.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The task title shown on the bar, in the task list and in the accessible label.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>The inclusive first day of the task.</summary>
    public DateOnly Start { get; init; }

    /// <summary>The exclusive last day of the task; equal to <see cref="Start"/> for a milestone.</summary>
    public DateOnly End { get; init; }

    /// <summary>Completion percentage in the range 0–100; rendered as the bar fill.</summary>
    public double Progress { get; init; }

    /// <summary>An optional CSS colour used for the bar tint, progress fill and diamond.</summary>
    public string? Color { get; init; }

    /// <summary>
    /// An optional group identifier. Tasks that share a group and are adjacent in the list are
    /// rendered under one group row in the left task list; sort the tasks by group (a stable sort
    /// keeps the dates inside a group) to merge the whole group. Non-adjacent runs of the same id
    /// get one header each.
    /// </summary>
    public string? GroupId { get; init; }

    /// <summary>
    /// Identifiers of predecessor tasks. When <see cref="Gantt.ShowDependencies"/> is enabled a
    /// finish-to-start arrow is drawn from every predecessor's end to this task's start.
    /// </summary>
    public IReadOnlyList<string> Dependencies { get; init; } = [];

    /// <summary>Renders the task as a milestone diamond even when <see cref="End"/> is after <see cref="Start"/>.</summary>
    public bool Milestone { get; init; }

    /// <summary>Makes this task read-only even when the chart is editable.</summary>
    public bool ReadOnly { get; init; }

    /// <summary>Arbitrary host data carried through the click, move and resize callbacks.</summary>
    public object? Data { get; init; }

    /// <summary>True when the task renders as a diamond rather than a bar.</summary>
    public bool IsMilestone => Milestone || End <= Start;

    /// <summary>
    /// The exclusive end used for layout: <see cref="End"/>, or the day after <see cref="Start"/>
    /// when the task is a milestone or carries an empty range.
    /// </summary>
    public DateOnly EffectiveEnd => End > Start ? End : Start.AddDays(1);
}

/// <summary>The visible range a <see cref="Gantt"/> asks the server to load.</summary>
/// <param name="RangeStart">The first visible day (inclusive).</param>
/// <param name="RangeEnd">The day after the last visible day (exclusive).</param>
/// <param name="View">The view the range belongs to.</param>
/// <param name="Anchor">The anchor date of that view.</param>
public sealed record GanttLoadArgs(DateOnly RangeStart, DateOnly RangeEnd, GanttView View, DateOnly Anchor);

/// <summary>Reported after a pointer or keyboard move of a task.</summary>
/// <param name="Task">The task as it was before the move.</param>
/// <param name="OldStart">The inclusive start before the move.</param>
/// <param name="OldEnd">The exclusive end before the move.</param>
/// <param name="Start">The proposed inclusive start.</param>
/// <param name="End">The proposed exclusive end.</param>
public sealed record GanttTaskMove(
    GanttTask Task,
    DateOnly OldStart,
    DateOnly OldEnd,
    DateOnly Start,
    DateOnly End);

/// <summary>The edge of a task a resize gesture dragged.</summary>
public enum GanttResizeEdge
{
    /// <summary>The start edge.</summary>
    Start,

    /// <summary>The end edge.</summary>
    End,
}

/// <summary>Reported after a pointer or keyboard resize of a task.</summary>
/// <param name="Task">The task as it was before the resize.</param>
/// <param name="Edge">The edge that was dragged.</param>
/// <param name="OldStart">The inclusive start before the resize.</param>
/// <param name="OldEnd">The exclusive end before the resize.</param>
/// <param name="Start">The proposed inclusive start.</param>
/// <param name="End">The proposed exclusive end.</param>
public sealed record GanttTaskResize(
    GanttTask Task,
    GanttResizeEdge Edge,
    DateOnly OldStart,
    DateOnly OldEnd,
    DateOnly Start,
    DateOnly End);
