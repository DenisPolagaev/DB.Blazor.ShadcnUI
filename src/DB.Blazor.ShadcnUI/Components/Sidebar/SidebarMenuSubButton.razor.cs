using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarMenuSubButton : ShadcnComponent
{
    /// <summary>Link target (shadcn's <c>asChild</c> use case).</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary><c>md</c> (default) or <c>sm</c>.</summary>
    [Parameter] public SidebarMenuSubButtonSize Size { get; set; } = SidebarMenuSubButtonSize.Md;

    /// <summary>Marks the active sub-item.</summary>
    [Parameter] public bool IsActive { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(
        "cn-sidebar-menu-sub-button flex min-w-0 -translate-x-px items-center overflow-hidden outline-hidden " +
        "group-data-[collapsible=icon]:hidden disabled:pointer-events-none disabled:opacity-50 aria-disabled:pointer-events-none aria-disabled:opacity-50 " +
        "[&>span:last-child]:truncate [&>svg]:shrink-0");
}
