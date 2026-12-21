using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Item : ShadcnPart
{
    /// <summary><c>default</c>, <c>outline</c> or <c>muted</c>.</summary>
    [Parameter] public ItemVariant Variant { get; set; } = ItemVariant.Default;

    /// <summary><c>default</c> or <c>sm</c>.</summary>
    [Parameter] public ItemSize Size { get; set; } = ItemSize.Default;

    /// <summary>Replaces the default <c>div</c> with an arbitrary element or component.</summary>
    [Parameter] public RenderFragment<ShadcnSlotContext>? SlotTemplate { get; set; }

    private ShadcnSlotContext Slot => new(Classes, Style, "item",
        new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["data-variant"] = VariantName,
            ["data-size"] = SizeName,
        });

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
