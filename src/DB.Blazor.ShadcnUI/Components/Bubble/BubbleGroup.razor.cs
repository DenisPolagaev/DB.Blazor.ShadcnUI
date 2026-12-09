using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BubbleGroup : ShadcnComponent
{
    /// <summary>The bubbles of the group.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-bubble-group flex min-w-0 flex-col");
}
