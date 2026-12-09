using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AvatarGroupCount : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-avatar-group-count relative flex shrink-0 items-center justify-center ring-2 ring-background");
}
