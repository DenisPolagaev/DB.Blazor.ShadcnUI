using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphTick : GraphComponentBase
{
    /// <summary>The glyph.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("min-w-0 flex-1 overflow-hidden text-center");
}
