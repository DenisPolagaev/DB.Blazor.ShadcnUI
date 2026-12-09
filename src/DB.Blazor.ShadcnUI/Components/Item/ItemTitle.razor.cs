using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ItemTitle : ShadcnPart
{
    private string? Classes => MergeClass("cn-item-title line-clamp-1 flex w-fit items-center");
}
