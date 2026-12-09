using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MenubarShortcut : ShadcnPart
{
    private string? Classes => MergeClass("cn-menubar-shortcut ml-auto");
}
