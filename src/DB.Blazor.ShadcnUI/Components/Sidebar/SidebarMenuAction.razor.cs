using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarMenuAction : ShadcnComponent
{
    /// <summary>When set the action renders as a link (shadcn's <c>asChild</c>).</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>Shows the action only on hover/focus.</summary>
    [Parameter] public bool ShowOnHover { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => Cn.Merge(
        "cn-sidebar-menu-action flex items-center justify-center outline-hidden transition-transform group-data-[collapsible=icon]:hidden after:absolute after:-inset-2 md:after:hidden [&>svg]:shrink-0",
        ShowOnHover
            ? "group-focus-within/menu-item:opacity-100 group-hover/menu-item:opacity-100 peer-data-active/menu-button:text-sidebar-accent-foreground aria-expanded:opacity-100 md:opacity-0"
            : null,
        Class);
}
