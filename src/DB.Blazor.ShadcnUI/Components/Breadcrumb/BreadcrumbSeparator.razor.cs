using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BreadcrumbSeparator : ShadcnPart
{
    private string? Classes => MergeClass("cn-breadcrumb-separator");
}
