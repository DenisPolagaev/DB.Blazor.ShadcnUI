using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AttachmentTitle : ShadcnPart
{
    private string? Classes => MergeClass(
        "cn-attachment-title block max-w-full min-w-0 truncate group-data-[state=processing]/attachment:shimmer " +
        "group-data-[state=uploading]/attachment:shimmer");
}
