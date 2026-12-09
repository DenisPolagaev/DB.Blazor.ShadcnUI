using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ItemContent : ShadcnPart
{
    private string? Classes => MergeClass("cn-item-content flex flex-1 flex-col [&+[data-slot=item-content]]:flex-none");
}
