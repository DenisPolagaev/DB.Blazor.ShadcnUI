using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class EmptyHeader : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-empty-header flex max-w-sm flex-col items-center");
}
