using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BreadcrumbEllipsis : ShadcnComponent
{
    private string? Classes => MergeClass("cn-breadcrumb-ellipsis flex items-center justify-center");
}
