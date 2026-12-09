using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PaginationEllipsis : ShadcnComponent
{
    private string? Classes => MergeClass("cn-pagination-ellipsis flex items-center justify-center");
}
