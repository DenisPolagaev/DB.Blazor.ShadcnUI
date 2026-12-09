using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AttachmentDescription : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(
        "cn-attachment-description block min-w-0 truncate text-muted-foreground " +
        "group-data-[state=error]/attachment:text-destructive/80 max-w-full");
}
