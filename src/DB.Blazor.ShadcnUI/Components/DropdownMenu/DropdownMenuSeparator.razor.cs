using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DropdownMenuSeparator : ShadcnComponent
{
    private string? Classes => MergeClass("cn-dropdown-menu-separator");
}
