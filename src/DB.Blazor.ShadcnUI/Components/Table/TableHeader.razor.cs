using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TableHeader : ShadcnPart
{
    private string? Classes => MergeClass("cn-table-header");
}
