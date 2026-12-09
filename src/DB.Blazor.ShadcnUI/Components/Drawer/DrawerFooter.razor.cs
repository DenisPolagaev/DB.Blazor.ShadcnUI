using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DrawerFooter : ShadcnPart
{
    private string? Classes => MergeClass("cn-drawer-footer mt-auto flex flex-col");
}
