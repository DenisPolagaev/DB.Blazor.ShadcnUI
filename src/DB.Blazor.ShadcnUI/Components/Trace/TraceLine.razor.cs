using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TraceLine : ShadcnComponent
{
    /// <summary><c>running</c>, <c>error</c> or <c>pending</c>; when unset no <c>data-status</c> is rendered.</summary>
    [Parameter] public TraceStatus? Status { get; set; }

    /// <summary>The icon, title and description of the line.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? StatusName => Status?.ToDataValue();

    private string? Classes => MergeClass(
        "cn-trace-line flex w-fit max-w-full min-w-0 items-center text-muted-foreground transition-colors " +
        "in-[a,button]:cursor-pointer in-[a:hover,button:hover]:text-foreground " +
        "data-[status=error]:text-destructive data-[status=error]:in-[a:hover,button:hover]:text-destructive " +
        "data-[status=pending]:opacity-60 data-[status=running]:*:data-[slot=trace-title]:shimmer");
}
