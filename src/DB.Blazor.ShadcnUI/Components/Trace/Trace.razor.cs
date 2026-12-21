using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Trace : ShadcnPart
{
    /// <summary>
    /// Lifecycle of the whole trace: renders <c>data-status</c> and <c>aria-busy="true"</c> while
    /// <see cref="AiPartStatus.Running"/>. <see langword="null"/> (the default) renders neither.
    /// </summary>
    [Parameter] public AiPartStatus? Status { get; set; }

    /// <summary>
    /// Data-driven trace lines built from <see cref="TimelineItem"/> entries: each item becomes a
    /// <see cref="TraceLine"/> whose status follows <see cref="TimelineItem.State"/>, with an
    /// optional <see cref="TraceCollapsible"/> for the description/content. When omitted, the
    /// manual <see cref="ShadcnPart.ChildContent"/> is rendered instead.
    /// </summary>
    [Parameter] public IReadOnlyList<TimelineItem>? Items { get; set; }

    /// <summary>Replaces the default title/meta of every generated <see cref="TraceLine"/>.</summary>
    [Parameter] public RenderFragment<TimelineItem>? ItemTemplate { get; set; }

    /// <summary>Raised when a generated trace line is clicked.</summary>
    [Parameter] public EventCallback<TimelineItem> ItemClicked { get; set; }

    private static TraceStatus? StatusOf(TimelineItemState state) => state switch
    {
        TimelineItemState.Active => TraceStatus.Running,
        TimelineItemState.Error => TraceStatus.Error,
        TimelineItemState.Muted => TraceStatus.Pending,
        _ => null,
    };

    private string? Classes => MergeClass(
        "cn-trace flex w-full min-w-0 flex-col " +
        "*:has-[>[data-slot=trace-line]]:flex *:has-[>[data-slot=trace-line]]:w-fit " +
        "*:has-[>[data-slot=trace-line]]:max-w-full *:has-[>[data-slot=trace-line]]:min-w-0 " +
        "*:has-[>[data-slot=trace-line]]:text-left *:has-[>[data-slot=trace-line]]:outline-none");
}
