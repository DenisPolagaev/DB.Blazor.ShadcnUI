using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class EmptyTitle : ShadcnPart
{
    private string? Classes => MergeClass("cn-empty-title cn-font-heading");
}
