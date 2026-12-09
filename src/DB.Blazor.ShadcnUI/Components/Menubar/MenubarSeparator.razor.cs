using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MenubarSeparator : ShadcnComponent
{
    private string? Classes => MergeClass("cn-menubar-separator -mx-1 my-1 h-px");
}
