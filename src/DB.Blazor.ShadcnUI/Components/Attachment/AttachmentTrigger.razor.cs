using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AttachmentTrigger : ShadcnPart
{
    /// <summary>When set the trigger renders as a link (shadcn's <c>asChild</c>); <c>type</c> is then omitted.</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>Native <c>type</c> of the button branch; <c>button</c> by default.</summary>
    [Parameter] public string Type { get; set; } = "button";

    /// <summary>Replaces the default element with an arbitrary element or component.</summary>
    [Parameter] public RenderFragment<ShadcnSlotContext>? SlotTemplate { get; set; }

    private ShadcnSlotContext Slot => new(Classes, Style, "attachment-trigger", href: Href,
        disabled: false, active: false);

    private string? Classes => MergeClass("cn-attachment-trigger absolute inset-0 z-10 outline-none");
}
