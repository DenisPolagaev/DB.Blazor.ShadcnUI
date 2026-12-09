using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TableRow : ShadcnPart
{
    private string? Classes => MergeClass("cn-table-row has-aria-expanded:bg-muted/50");
}
