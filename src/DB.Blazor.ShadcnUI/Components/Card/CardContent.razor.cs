using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CardContent : ShadcnPart
{
    private string? Classes => MergeClass("cn-card-content");
}
