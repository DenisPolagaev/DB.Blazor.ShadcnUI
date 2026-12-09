using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Timeline : ShadcnComponent
{
    /// <summary>The events, in display order.</summary>
    [Parameter] public IReadOnlyList<TimelineItem> Items { get; set; } = [];

    /// <summary>Vertical <c>ol</c> (default) or a horizontal strip of columns.</summary>
    [Parameter] public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Vertical;

    /// <summary>Place the content on alternating sides of a vertical marker rail.</summary>
    [Parameter] public bool Alternating { get; set; }

    /// <summary>Replaces the built-in title/description/time body for every item.</summary>
    [Parameter] public RenderFragment<TimelineItem>? ItemTemplate { get; set; }

    /// <summary>The accessible name of the list.</summary>
    [Parameter] public string? AriaLabel { get; set; }

    private string? Classes => MergeClass(Cx(
        "cn-timeline flex w-full",
        Orientation == ShadcnOrientation.Vertical ? "flex-col" : "flex-row",
        Alternating && Orientation == ShadcnOrientation.Vertical ? "cn-timeline-alternating" : null));

    private string? Side(int index) =>
        Alternating && Orientation == ShadcnOrientation.Vertical
            ? index % 2 == 0 ? "start" : "end"
            : null;

    private string? ItemClasses() => Cx(
        "cn-timeline-item relative",
        Orientation == ShadcnOrientation.Vertical
            ? Alternating
                ? "grid grid-cols-[minmax(0,1fr)_1.5rem_minmax(0,1fr)] gap-4 pb-6 last:pb-0"
                : "flex gap-4 pb-6 last:pb-0"
            : "flex min-w-0 flex-1 flex-col gap-2 pe-8 last:pe-0");

    private string? ContentClasses(int index) => Cx(
        "cn-timeline-content flex min-w-0 flex-col gap-1",
        Orientation == ShadcnOrientation.Vertical
            ? Alternating
                ? index % 2 == 0
                    ? "col-start-1 row-start-1 items-end text-right"
                    : "col-start-3 row-start-1 items-start"
                : "flex-1 pt-0.5"
            : "min-w-0");

    private string? MarkerClasses(TimelineItem item) => Cx(
        "cn-timeline-marker relative z-10 flex size-5 shrink-0 items-center justify-center rounded-full border-2",
        Orientation == ShadcnOrientation.Vertical && Alternating ? "col-start-2 row-start-1 justify-self-center" : null,
        MarkerTone(item.State));

    private string? ConnectorClasses(TimelineItem item) => Cx(
        "cn-timeline-connector absolute z-0",
        Orientation == ShadcnOrientation.Vertical
            ? Alternating
                ? "left-1/2 top-5 bottom-0 w-px -translate-x-1/2"
                : "left-2.5 top-5 bottom-0 w-px"
            : "left-5 right-0 top-2.5 h-px",
        item.State is TimelineItemState.Completed or TimelineItemState.Active ? "bg-primary" : "bg-border");

    private static string MarkerTone(TimelineItemState state) => state switch
    {
        TimelineItemState.Active => "border-primary bg-primary text-primary-foreground",
        TimelineItemState.Completed => "border-primary bg-primary text-primary-foreground",
        TimelineItemState.Error => "border-destructive bg-destructive text-white",
        TimelineItemState.Muted => "border-muted bg-muted text-muted-foreground",
        _ => "border-border bg-background text-muted-foreground",
    };

    private static string FormatTime(DateTimeOffset time) =>
        time.ToString("g", ShadcnLocalizer.CurrentCulture);

    private static string Iso(DateTimeOffset time) =>
        time.ToString("O", CultureInfo.InvariantCulture);
}
