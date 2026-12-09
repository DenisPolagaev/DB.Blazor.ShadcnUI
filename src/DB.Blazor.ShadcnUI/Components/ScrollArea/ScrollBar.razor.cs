using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ScrollBar : ShadcnComponent
{
    /// <summary>Scrollbar orientation.</summary>
    [Parameter] public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Vertical;

    private string? Classes => MergeClass("cn-scroll-area-scrollbar flex touch-none p-px transition-colors select-none");
}
