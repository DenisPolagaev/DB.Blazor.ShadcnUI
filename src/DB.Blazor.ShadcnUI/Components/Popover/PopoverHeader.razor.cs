using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PopoverHeader : ShadcnPart
{
    private string? Classes => MergeClass("cn-popover-header");
}
