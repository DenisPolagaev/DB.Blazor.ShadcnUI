using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Table : ShadcnPart
{
    private string? Classes => MergeClass("cn-table");
}
