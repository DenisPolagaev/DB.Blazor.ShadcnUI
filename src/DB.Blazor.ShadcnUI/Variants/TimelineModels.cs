using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The visual state of one <see cref="TimelineItem"/>.</summary>
public enum TimelineItemState
{
    /// <summary>An ordinary event.</summary>
    Default,

    /// <summary>The event currently in progress.</summary>
    Active,

    /// <summary>A finished event; the marker shows a check.</summary>
    Completed,

    /// <summary>A failed event; the marker shows an alert.</summary>
    Error,

    /// <summary>A de-emphasized event.</summary>
    Muted,
}

/// <summary>One event of a <see cref="Timeline"/>.</summary>
/// <param name="Id">A stable identifier, rendered as <c>data-id</c> on the item.</param>
/// <param name="Title">The event title.</param>
/// <param name="Description">An optional one-line description.</param>
/// <param name="Time">The instant shown next to the title in a semantic <c>&lt;time&gt;</c>.</param>
/// <param name="Icon">An optional marker glyph; when omitted the state supplies a default.</param>
/// <param name="State">The visual state of the marker and connector.</param>
/// <param name="Meta">Optional trailing metadata (an author, a badge-like note, a duration).</param>
/// <param name="Content">Optional free-form body rendered under the description.</param>
public sealed record TimelineItem(
    string Id,
    string Title,
    string? Description = null,
    DateTimeOffset? Time = null,
    RenderFragment? Icon = null,
    TimelineItemState State = TimelineItemState.Default,
    string? Meta = null,
    RenderFragment? Content = null);

/// <summary>Maps <see cref="TimelineItemState"/> onto the <c>data-state</c> attribute.</summary>
public static class TimelineNames
{
    /// <summary><c>default</c>, <c>active</c>, <c>completed</c>, <c>error</c> or <c>muted</c>.</summary>
    public static string ToDataValue(this TimelineItemState state) => state switch
    {
        TimelineItemState.Active => "active",
        TimelineItemState.Completed => "completed",
        TimelineItemState.Error => "error",
        TimelineItemState.Muted => "muted",
        _ => "default",
    };
}
