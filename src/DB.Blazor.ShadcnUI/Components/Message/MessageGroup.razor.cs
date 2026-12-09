using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageGroup : ShadcnPart
{
    private string? Classes => MergeClass("cn-message-group flex min-w-0 flex-col");
}
