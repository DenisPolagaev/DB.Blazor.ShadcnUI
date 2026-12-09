using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MarkerContent : ShadcnComponent
{
    /// <summary>The marker text.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-marker-content min-w-0 wrap-break-word");
}
