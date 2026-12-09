using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DrawerDescription : ShadcnPart
{
    [CascadingParameter] private Drawer? Root { get; set; }

    private string? Classes => MergeClass("cn-drawer-description");
}
