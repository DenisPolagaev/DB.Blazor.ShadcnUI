using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MarkerIcon : ShadcnComponent
{
    /// <summary>The icon (an SVG or an icon component).</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-marker-icon shrink-0");
}
