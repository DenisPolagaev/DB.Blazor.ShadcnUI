using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DrawerTitle : ShadcnPart
{
    [CascadingParameter] private Drawer? Root { get; set; }

    private string? Classes => MergeClass("cn-drawer-title cn-font-heading");
}
