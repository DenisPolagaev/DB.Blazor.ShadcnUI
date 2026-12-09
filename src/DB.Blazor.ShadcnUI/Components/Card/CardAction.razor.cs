using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CardAction : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-card-action col-start-2 row-span-2 row-start-1 self-start justify-self-end");
}
