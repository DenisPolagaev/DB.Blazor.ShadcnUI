using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ItemActions : ShadcnPart
{
    private string? Classes => MergeClass("cn-item-actions flex items-center");
}
