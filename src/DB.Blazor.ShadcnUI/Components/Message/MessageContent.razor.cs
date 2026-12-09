using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageContent : ShadcnComponent
{
    /// <summary>Header, body and footer of the message.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-message-content flex w-full min-w-0 flex-col wrap-break-word");
}
