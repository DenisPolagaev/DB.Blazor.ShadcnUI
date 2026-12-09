using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PaginationContent : ShadcnPart
{
    private string? Classes => MergeClass("cn-pagination-content flex items-center");
}
