using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ButtonGroup : ShadcnComponent
{
    /// <summary><c>horizontal</c> (default) or <c>vertical</c>.</summary>
    [Parameter] public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(ButtonGroupVariants.Get(Orientation));
}
