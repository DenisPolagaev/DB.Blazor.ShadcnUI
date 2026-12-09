using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Skeleton : ShadcnComponent
{
    private string? Classes => MergeClass("cn-skeleton animate-pulse");
}
