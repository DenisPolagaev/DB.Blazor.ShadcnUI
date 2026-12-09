using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Field : ShadcnPart
{
    /// <summary>Layout direction, <c>vertical</c> by default.</summary>
    [Parameter] public FieldOrientation Orientation { get; set; } = FieldOrientation.Vertical;

    private string? Classes => MergeClass(FieldVariants.Get(Orientation));
}
