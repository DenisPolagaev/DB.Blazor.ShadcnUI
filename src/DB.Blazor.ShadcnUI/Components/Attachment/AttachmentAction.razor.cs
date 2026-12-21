using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AttachmentAction : ShadcnPart
{
    /// <summary>Button variant, <c>ghost</c> by default like shadcn.</summary>
    [Parameter] public ButtonVariant Variant { get; set; } = ButtonVariant.Ghost;

    /// <summary>Button size, <c>icon-xs</c> by default like shadcn.</summary>
    [Parameter] public ButtonSize Size { get; set; } = ButtonSize.IconXs;

    /// <summary>The rendered <c>data-slot</c>, <c>attachment-action</c> by default.</summary>
    [Parameter] public string DataSlot { get; set; } = "attachment-action";

    /// <summary>Disables the action button.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Click handler forwarded to the underlying button.</summary>
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }

    private string? Classes => MergeClass("cn-attachment-action");
}
