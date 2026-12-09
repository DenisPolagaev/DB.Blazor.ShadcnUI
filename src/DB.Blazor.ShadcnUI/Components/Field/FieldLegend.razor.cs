using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class FieldLegend : ShadcnComponent
{
    /// <summary><c>legend</c> (default) or <c>label</c>.</summary>
    [Parameter] public FieldLegendVariant Variant { get; set; } = FieldLegendVariant.Legend;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-field-legend");
}
