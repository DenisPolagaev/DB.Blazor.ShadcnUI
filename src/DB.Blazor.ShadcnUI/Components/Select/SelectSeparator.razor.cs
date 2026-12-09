using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SelectSeparator : ShadcnComponent
{
    private string? Classes => MergeClass("cn-select-separator pointer-events-none");
}
