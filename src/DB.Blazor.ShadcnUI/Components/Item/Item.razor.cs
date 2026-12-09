using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Item : ShadcnComponent
{
    /// <summary><c>default</c>, <c>outline</c> or <c>muted</c>.</summary>
    [Parameter] public ItemVariant Variant { get; set; } = ItemVariant.Default;

    /// <summary><c>default</c> or <c>sm</c>.</summary>
    [Parameter] public ItemSize Size { get; set; } = ItemSize.Default;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string VariantName => Variant switch
    {
        ItemVariant.Outline => "outline",
        ItemVariant.Muted => "muted",
        _ => "default",
    };

    private string SizeName => Size switch
    {
        ItemSize.Sm => "sm",
        ItemSize.Xs => "xs",
        _ => "default",
    };

    private string? Classes => MergeClass(ItemVariants.Get(Variant, Size));
}
