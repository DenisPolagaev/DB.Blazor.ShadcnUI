using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ContextMenuSeparator : ShadcnComponent
{
    private string? Classes => MergeClass("cn-context-menu-separator");
}
