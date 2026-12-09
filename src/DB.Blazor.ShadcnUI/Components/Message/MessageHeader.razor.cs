using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageHeader : ShadcnPart
{
    private string? Classes => MergeClass("cn-message-header flex max-w-full min-w-0 items-center");
}
