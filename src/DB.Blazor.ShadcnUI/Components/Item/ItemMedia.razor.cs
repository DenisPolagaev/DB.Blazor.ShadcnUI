using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ItemMedia : ShadcnComponent
{
    /// <summary><c>default</c>, <c>icon</c> or <c>image</c>.</summary>
    [Parameter] public ItemMediaVariant Variant { get; set; } = ItemMediaVariant.Default;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string VariantName => Variant switch
    {
        ItemMediaVariant.Icon => "icon",
        ItemMediaVariant.Image => "image",
        _ => "default",
    };

    private string? Classes => MergeClass(ItemMediaVariants.Get(Variant));
}
