using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ItemGroup : ShadcnPart
{
    private string? Classes => MergeClass("cn-item-group group/item-group flex w-full flex-col");
}
