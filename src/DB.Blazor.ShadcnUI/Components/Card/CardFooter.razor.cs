using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CardFooter : ShadcnPart
{
    private string? Classes => MergeClass("cn-card-footer flex items-center");
}
