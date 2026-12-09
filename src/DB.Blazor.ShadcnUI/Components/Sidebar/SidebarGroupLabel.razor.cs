using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarGroupLabel : ShadcnComponent
{
    /// <summary>When set the label renders as a link (shadcn's <c>asChild</c>).</summary>
    [Parameter] public string? Href { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-sidebar-group-label flex shrink-0 items-center outline-hidden [&>svg]:shrink-0");
}
