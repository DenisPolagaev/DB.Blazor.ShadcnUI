using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class KbdGroup : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-kbd-group inline-flex items-center");
}
