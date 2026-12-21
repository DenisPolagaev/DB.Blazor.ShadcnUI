using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TraceLine : ShadcnPart
{
    /// <summary>
    /// <c>running</c>, <c>error</c> or <c>pending</c>; when unset no <c>data-status</c> is rendered.
    /// A running line also gets <c>aria-busy="true"</c>.
    /// </summary>
    [Parameter] public TraceStatus? Status { get; set; }

    /// <summary>Marks the line as <see cref="TraceStatus.Running"/> without setting <see cref="Status"/>.</summary>
    [Parameter] public bool Streaming { get; set; }

    /// <summary>Optional click handler for a clickable trace line.</summary>
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }

    private TraceStatus? EffectiveStatus => Status ?? (Streaming ? TraceStatus.Running : null);

    private string? StatusName => EffectiveStatus?.ToDataValue();

    private string? Classes => MergeClass(
        "cn-trace-line flex w-fit max-w-full min-w-0 items-center text-muted-foreground transition-colors " +
        "in-[a,button]:cursor-pointer in-[a:hover,button:hover]:text-foreground " +
        "data-[status=error]:text-destructive data-[status=error]:in-[a:hover,button:hover]:text-destructive " +
        "data-[status=pending]:opacity-60 data-[status=running]:*:data-[slot=trace-title]:shimmer");
}
