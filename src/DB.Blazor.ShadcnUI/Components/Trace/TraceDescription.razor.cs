using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TraceDescription : ShadcnComponent
{
    /// <summary>The trailing description of the line.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(
        "cn-trace-description shrink-0 text-muted-foreground/70 tabular-nums");
}
