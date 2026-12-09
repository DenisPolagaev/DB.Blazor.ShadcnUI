using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CardTitle : ShadcnPart
{
    private string? Classes => MergeClass("cn-card-title cn-font-heading");
}
