using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AttachmentActions : ShadcnPart
{
    private string? Classes => MergeClass("cn-attachment-actions flex shrink-0 items-center");
}
