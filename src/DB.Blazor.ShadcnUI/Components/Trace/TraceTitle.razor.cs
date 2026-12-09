using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TraceTitle : ShadcnComponent
{
    /// <summary>The title of the line.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-trace-title min-w-0 truncate motion-reduce:shimmer-none");
}
