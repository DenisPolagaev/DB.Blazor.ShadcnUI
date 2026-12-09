using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ItemFooter : ShadcnPart
{
    private string? Classes => MergeClass("cn-item-footer flex basis-full items-center justify-between");
}
