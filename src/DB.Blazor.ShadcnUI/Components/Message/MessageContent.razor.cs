using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageContent : ShadcnPart
{
    private string? Classes => MergeClass("cn-message-content flex w-full min-w-0 flex-col wrap-break-word");
}
