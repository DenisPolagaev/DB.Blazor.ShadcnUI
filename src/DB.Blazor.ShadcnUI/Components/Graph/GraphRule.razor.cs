using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphRule : GraphComponentBase
{
    private string? Classes => MergeClass("graph-rule w-full");
}
