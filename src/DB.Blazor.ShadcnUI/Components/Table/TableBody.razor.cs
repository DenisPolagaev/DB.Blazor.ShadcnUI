using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TableBody : ShadcnPart
{
    private string? Classes => MergeClass("cn-table-body");
}
