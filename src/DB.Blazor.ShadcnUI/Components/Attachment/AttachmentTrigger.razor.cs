using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AttachmentTrigger : ShadcnComponent
{
    /// <summary>When set the trigger renders as a link (shadcn's <c>asChild</c>); <c>type</c> is then omitted.</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>Native <c>type</c> of the button branch; <c>button</c> by default.</summary>
    [Parameter] public string Type { get; set; } = "button";

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-attachment-trigger absolute inset-0 z-10 outline-none");
}
