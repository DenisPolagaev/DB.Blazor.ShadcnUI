using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AttachmentAction : ShadcnComponent
{
    /// <summary>Button variant, <c>ghost</c> by default like shadcn.</summary>
    [Parameter] public ButtonVariant Variant { get; set; } = ButtonVariant.Ghost;

    /// <summary>Button size, <c>icon-xs</c> by default like shadcn.</summary>
    [Parameter] public ButtonSize Size { get; set; } = ButtonSize.IconXs;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-attachment-action");
}
