using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BreadcrumbLink : ShadcnPart
{
    /// <summary>Link target.</summary>
    [Parameter] public string? Href { get; set; }

    private string? Classes => MergeClass("cn-breadcrumb-link");
}
