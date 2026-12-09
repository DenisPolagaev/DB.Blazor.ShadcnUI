using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageHeader : ShadcnComponent
{
    /// <summary>The header of the message.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-message-header flex max-w-full min-w-0 items-center");
}
