using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AttachmentMedia : ShadcnPart
{
    /// <summary><c>icon</c> or <c>image</c>.</summary>
    [Parameter] public AttachmentMediaVariant Variant { get; set; } = AttachmentMediaVariant.Icon;

    private string VariantName => Variant == AttachmentMediaVariant.Image ? "image" : "icon";

    private string? Classes => MergeClass(AttachmentMediaVariants.Get(Variant));
}
