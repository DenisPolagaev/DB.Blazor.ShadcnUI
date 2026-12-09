using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class EmptyContent : ShadcnPart
{
    private string? Classes => MergeClass("cn-empty-content flex w-full max-w-sm min-w-0 flex-col items-center text-balance");
}
