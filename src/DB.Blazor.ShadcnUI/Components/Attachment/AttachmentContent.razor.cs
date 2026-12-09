using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AttachmentContent : ShadcnPart
{
    private string? Classes => MergeClass("cn-attachment-content max-w-full min-w-0 flex-1");
}
