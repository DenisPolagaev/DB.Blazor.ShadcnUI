using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DropdownMenuLabel : ShadcnPart
{
    /// <summary>Indents the label to line up with items that have an indicator.</summary>
    [Parameter] public bool Inset { get; set; }

    private string? Classes => MergeClass("cn-dropdown-menu-label");
}
