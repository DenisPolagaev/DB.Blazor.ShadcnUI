using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Empty : ShadcnPart
{
    private string? Classes => MergeClass("cn-empty flex w-full min-w-0 flex-1 flex-col items-center justify-center text-center text-balance");
}
