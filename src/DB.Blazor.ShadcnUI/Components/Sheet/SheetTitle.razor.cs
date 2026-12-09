using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SheetTitle : ShadcnPart
{
    [CascadingParameter] private Sheet? Root { get; set; }

    private string? Classes => MergeClass("cn-sheet-title cn-font-heading");
}
