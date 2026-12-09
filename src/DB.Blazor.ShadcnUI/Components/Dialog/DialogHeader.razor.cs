using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DialogHeader : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-dialog-header flex flex-col");
}
