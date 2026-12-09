using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Separator : ShadcnComponent
{
    /// <summary>The orientation of the divider, <see cref="ShadcnOrientation.Horizontal"/> by default.</summary>
    [Parameter] public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>The rendered <c>data-slot</c>, <c>separator</c> by default (compositions override it).</summary>
    [Parameter] public string DataSlot { get; set; } = "separator";

    /// <summary>Radix's <c>decorative</c>: a decorative separator is hidden from assistive technology.</summary>
    [Parameter] public bool Decorative { get; set; } = true;

    private string? Classes => MergeClass(
        "shrink-0 bg-border data-horizontal:h-px data-horizontal:w-full data-vertical:w-px data-vertical:self-stretch");
}
