using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class EmptyHeader : ShadcnPart
{
    private string? Classes => MergeClass("cn-empty-header flex max-w-sm flex-col items-center");
}
