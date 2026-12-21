using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AttachmentGroup : ShadcnPart
{
    /// <summary>The rendered <c>data-slot</c>, <c>attachment-group</c> by default (FileUpload reuses the group as its queue).</summary>
    [Parameter] public string DataSlot { get; set; } = "attachment-group";

    private string? Classes => MergeClass(
        "cn-attachment-group flex min-w-0 scroll-fade-x snap-x snap-mandatory scrollbar-none overflow-x-auto " +
        "overscroll-x-contain *:data-[slot=attachment]:flex-none *:data-[slot=attachment]:snap-start");
}
