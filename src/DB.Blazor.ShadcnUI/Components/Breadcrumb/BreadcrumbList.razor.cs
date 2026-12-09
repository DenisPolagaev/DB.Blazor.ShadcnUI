using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BreadcrumbList : ShadcnPart
{
    private string? Classes => MergeClass("cn-breadcrumb-list flex flex-wrap items-center wrap-break-word");
}
