using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphTrack : GraphComponentBase
{
    /// <summary>The cells, usually <see cref="GraphTick"/> elements.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("flex w-full min-w-0 select-none");
}
