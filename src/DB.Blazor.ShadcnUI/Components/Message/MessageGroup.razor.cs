using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageGroup : ShadcnComponent
{
    /// <summary>The messages of the group.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-message-group flex min-w-0 flex-col");
}
