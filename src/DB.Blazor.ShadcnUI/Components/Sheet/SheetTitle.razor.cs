using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SheetTitle : ShadcnComponent
{
    [CascadingParameter] private Sheet? Root { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-sheet-title cn-font-heading");
}
