using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ItemHeader : ShadcnPart
{
    private string? Classes => MergeClass("cn-item-header flex basis-full items-center justify-between");
}
