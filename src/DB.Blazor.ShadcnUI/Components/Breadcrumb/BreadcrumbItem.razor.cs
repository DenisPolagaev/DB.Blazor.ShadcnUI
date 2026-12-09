using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BreadcrumbItem : ShadcnPart
{
    private string? Classes => MergeClass("cn-breadcrumb-item inline-flex items-center");
}
